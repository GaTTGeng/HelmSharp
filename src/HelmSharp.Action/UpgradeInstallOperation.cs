using System.Runtime.CompilerServices;
using System.Text;
using HelmSharp.Chart;
using HelmSharp.Engine;
using HelmSharp.Release;
using k8s.Autorest;
using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>
/// One producer for preview, fresh installation and upgrade. The enumerator owns the
/// timeout and live session; neither is opened by constructing a stream.
/// </summary>
internal sealed class UpgradeInstallOperation(
    OperationContextFactory contexts,
    ChartResolver charts,
    ReleaseSessionFactory sessions)
{
    internal async Task<CommandResult> ExecuteAsync(
        HelmUpgradeInstallRequest request, CancellationToken cancellationToken)
    {
        var output = new StringBuilder();
        await foreach (var line in ExecuteStreamAsync(request, cancellationToken))
        {
            output.AppendLine(line);
        }

        return Ok(output.ToString());
    }

    internal async Task<HelmOperationResult<HelmDeployment>> ExecuteResultAsync(
        HelmUpgradeInstallRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(request);
        var attempt = new DeploymentAttempt();
        try
        {
            // Observe domain transitions, not the text yielded to legacy callers.
            await foreach (var _ in ExecuteCoreAsync(request, attempt, cancellationToken))
            {
            }
        }
        catch (Exception error) when (cancellationToken.IsCancellationRequested && error is not OperationCanceledException)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        catch (Exception error) when (attempt.Classify(error) is { } diagnostic)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return attempt.Failed(diagnostic);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return attempt.Completed();
    }

    internal IAsyncEnumerable<string> ExecuteStreamAsync(
        HelmUpgradeInstallRequest request, CancellationToken cancellationToken)
        => ExecuteCoreAsync(request, null, cancellationToken);

    private async IAsyncEnumerable<string> ExecuteCoreAsync(
        HelmUpgradeInstallRequest request, DeploymentAttempt? attempt,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // --- 1. Validate request and pin down the operation scope ---
        // A single timeout covers hooks, apply, and readiness wait, matching Helm's
        // --timeout semantics for the whole lifecycle operation.
        RequestValidator.ValidateUpgradeRequest(request, attempt is null ? null : attempt.InvalidField);
        attempt?.ValidateTarget(request);
        attempt?.Enter(DeploymentStage.Options);
        var context = await contexts.CreateAsync(cancellationToken);
        var options = context.Options;
        attempt?.Enter(DeploymentStage.Validation);
        if (options.ServerSideApply)
            attempt?.InvalidField(nameof(options.ServerSideApply));
        RequestValidator.ValidateServerSideApplyOption(options);
        var timeout = context.ResolveTimeout(request.TimeoutSeconds);
        attempt?.ValidateTimeout(timeout);
        using var operation = OperationTimeout.Start(cancellationToken, timeout);
        var operationToken = operation.Token;
        var ns = context.ResolveNamespace(request.Namespace);
        attempt?.Start(ns, operationToken);

        // --- 2. Load chart and collect the user-supplied values overrides ---
        yield return $"Loading chart {request.Chart}";
        var chart = await charts.ResolveAndLoadAsync(request.Chart, request.Version, options, operationToken);

        // Validate kubeVersion compatibility
        if (!string.IsNullOrWhiteSpace(chart.KubeVersion) && !string.IsNullOrWhiteSpace(options.KubeVersion))
        {
            var (compatible, message) = KubeVersionValidator.ValidateForInstall(chart.KubeVersion, options.KubeVersion);
            if (!compatible)
            {
                yield return $"[WARNING] {message}";
                throw new InvalidOperationException(message);
            }
        }

        attempt?.Enter(DeploymentStage.Values);
        var valuesFiles = ValuesFileOrder.Combine(request.ValuesFile, request.ValuesFiles);
        var providedOverrides = await HelmValues.BuildOverridesAsync(valuesFiles, request.ValuesContent, request.SetValues, request.SetFileValues, request.SetStringValues, request.SetJsonValues, operationToken);

        // --- 3. Dry-run early exit ---
        // Renders the manifest and returns before any cluster access or release-store
        // writes; DryRunIsUpgrade/DryRunRevision let callers preview an upgrade render.
        if (request.DryRun)
        {
            attempt?.Target(request.ReleaseName, ns, request.DryRunRevision, request.DryRunIsUpgrade, preview: true);
            var dryRunValues = HelmValues.BuildFromOverrides(chart, providedOverrides);
            var dryRunRenderer = new HelmTemplateRenderer(
                chart,
                request.ReleaseName,
                ns,
                dryRunValues,
                options.KubeVersion,
                options.ApiVersions,
                request.DryRunIsUpgrade,
                request.DryRunRevision);
            var dryRunManifest = dryRunRenderer.Render();
            if (request.PostRenderer is not null)
                dryRunManifest = await request.PostRenderer.RunAsync(dryRunManifest, operationToken);
            if (!string.IsNullOrWhiteSpace(dryRunManifest))
                yield return dryRunManifest.TrimEnd();
            yield return $"Release {request.ReleaseName} dry run complete";
            yield break;
        }

        // --- 4. Load release history and guard against concurrent operations ---
        attempt?.Enter(DeploymentStage.OpenSession);
        using var session = await sessions.OpenAsync(options, request.KubeConfigPath, request.KubeConfigContent, operationToken);
        var store = session.Store;
        attempt?.Enter(DeploymentStage.History);
        var existingHistory = await LoadReleaseHistoryForUpgradeInstallAsync(
            store,
            request.ReleaseName,
            ns,
            request.CreateNamespace || !request.Install,
            operationToken);
        if (ReleaseHistoryPolicy.HasActivePendingOperation(existingHistory))
        {
            attempt?.Conflict(existingHistory.Max(r => r.Revision));
            throw new InvalidOperationException(OperationInProgress(request.ReleaseName));
        }

        // --- 5. Resolve install-vs-upgrade state and render the manifest ---
        // isUpgrade drives .Release.IsUpgrade and which pre/post hook events fire;
        // revision is the number this operation will store if it succeeds.
        var (isUpgrade, revision) = ReleaseHistoryPolicy.ResolveReleaseRenderState(existingHistory);
        if (!isUpgrade && !request.Install)
        {
            attempt?.Missing();
            throw new InvalidOperationException(ReleaseNotFound(request.ReleaseName));
        }

        attempt?.Target(request.ReleaseName, ns, revision, isUpgrade, preview: false);
        var deployment = new DeploymentExecution(
            request, options, chart, session, existingHistory, revision, ns, timeout, attempt);
        var lines = isUpgrade
            ? UpgradeOperation.ExecuteAsync(deployment, providedOverrides, operationToken)
            : InstallOperation.ExecuteAsync(deployment, providedOverrides, operationToken);
        await foreach (var line in lines)
            yield return line;
    }

    // Treats a missing namespace as empty history so a first install into a not-yet-created
    // namespace does not fail before CreateNamespace can create it.
    private static async Task<List<HelmReleaseRecord>> LoadReleaseHistoryForUpgradeInstallAsync(
        HelmReleaseStore store,
        string releaseName,
        string ns,
        bool treatMissingNamespaceAsEmptyHistory,
        CancellationToken cancellationToken)
    {
        try
        {
            return await store.HistoryAsync(releaseName, ns, cancellationToken);
        }
        catch (HttpOperationException ex) when (treatMissingNamespaceAsEmptyHistory && (int)ex.Response.StatusCode == 404)
        {
            return [];
        }
    }
}
