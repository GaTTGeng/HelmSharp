using System.Runtime.CompilerServices;
using HelmSharp.Chart;
using HelmSharp.Engine;
using HelmSharp.Kube;
using HelmSharp.Release;
using static HelmSharp.Action.HookExecutionWriter;
using static HelmSharp.Action.ReleaseLifecycleCoordinator;

namespace HelmSharp.Action;

/// <summary>
/// One live deployment, after history selection. Borrow the dispatcher's session and
/// deadline through enumeration. The two workflows supply apply and compensation;
/// all three public entry points observe the same ordered stream of effects.
/// </summary>
internal sealed class DeploymentExecution(
    HelmUpgradeInstallRequest request,
    HelmExecutionOptions options,
    HelmChart chart,
    ReleaseSession session,
    IReadOnlyCollection<HelmReleaseRecord> existingHistory,
    int revision,
    string ns,
    int timeout,
    DeploymentAttempt? attempt)
{
    internal IReadOnlyCollection<HelmReleaseRecord> History => existingHistory;
    internal bool Atomic => request.Atomic;
    internal bool ReuseValues => request.ReuseValues;
    internal DeploymentAttempt? Attempt => attempt;
    internal HelmReleaseStore Store => session.Store;

    internal async IAsyncEnumerable<string> RunAsync(
        Dictionary<string, object?> overrides,
        bool isUpgrade,
        Func<KubernetesManifestApplier, string, string, CancellationToken, IAsyncEnumerable<string>> apply,
        Func<KubernetesManifestApplier, HelmReleaseRecord, List<string>, Task> recover,
        [EnumeratorCancellation] CancellationToken operationToken)
    {
        var client = session.Client;
        var store = session.Store;
        var values = HelmValues.BuildFromOverrides(chart, overrides);
        var renderer = new HelmTemplateRenderer(
            chart,
            request.ReleaseName,
            ns,
            values,
            options.KubeVersion,
            options.ApiVersions,
            isUpgrade,
            revision);
        var manifest = renderer.Render();
        if (request.PostRenderer is not null)
            manifest = await request.PostRenderer.RunAsync(manifest, operationToken);

        // --- 6. Namespace and CRDs, before any release resources are applied ---
        if (request.CreateNamespace)
        {
            attempt?.Enter(DeploymentStage.Namespace);
            await KubernetesManifestApplier.EnsureNamespaceAsync(client, ns, operationToken);
            yield return $"Namespace {ns} is ready";
        }

        // Pre-install CRDs from the chart's crds/ directory
        if (!request.SkipCRDs && chart.Crds.Count > 0)
        {
            yield return $"Installing {chart.Crds.Count} CRDs...";
            attempt?.Enter(DeploymentStage.Crd);
            var crdApplier = new KubernetesManifestApplier(client, options.FieldManager);
            foreach (var crd in chart.Crds)
            {
                var crdYaml = HelmYaml.Serialize(crd);
                var crdResults = new List<string>();
                var crdError = (string?)null;
                try
                {
                    await foreach (var resource in crdApplier.ApplyAsync(crdYaml, ns, operationToken))
                    {
                        attempt?.Applied();
                        crdResults.Add($"  CRD applied: {resource}");
                    }
                }
                catch (Exception ex)
                {
                    // CRD failures are downgraded to warnings: a partially-managed CRD set
                    // must not abort the release. The main apply below is the hard failure point.
                    if (attempt is not null && ex is OperationCanceledException)
                    {
                        attempt.FailedStep(ex);
                        throw;
                    }
                    attempt?.CrdFailure(ex);
                    crdError = ex.Message;
                }
                foreach (var line in crdResults) yield return line;
                if (crdError is not null) yield return $"  CRD warning: {crdError}";
            }
        }

        // --- 7. Build the release record for this attempt ---
        // Status is optimistically "deployed"; any later failure rewrites it via
        // PersistFailureAsync before the original error is rethrown.
        // Extract hooks from manifest
        attempt?.Enter(DeploymentStage.Render);
        var (mainManifest, hooks) = HelmHookExecutor.ExtractHooks(manifest, ns);
        var attemptedAt = DateTimeOffset.UtcNow;
        var firstDeployedAt = existingHistory.Count == 0
            ? attemptedAt
            : existingHistory.Min(record => record.FirstDeployedAt ?? record.UpdatedAt);
        var releaseRecord = new HelmReleaseRecord
        {
            Name = request.ReleaseName,
            Namespace = ns,
            Revision = revision,
            Status = "deployed",
            ChartName = chart.Name,
            ChartVersion = chart.Version,
            AppVersion = chart.AppVersion,
            ChartApiVersion = chart.ApiVersion,
            ChartDescription = chart.Description,
            ChartType = chart.Type,
            ChartKubeVersion = chart.KubeVersion,
            ChartValuesYaml = chart.ValuesYaml,
            RawChartJson = HelmV3ReleaseCodec.CreateChartSnapshot(chart),
            Manifest = mainManifest,
            ValuesYaml = HelmValues.ToYaml(overrides),
            ComputedValuesYaml = HelmValues.ToYaml(values),
            FirstDeployedAt = firstDeployedAt,
            UpdatedAt = attemptedAt,
            Description = request.Description ?? (isUpgrade ? "Upgrade complete" : "Install complete"),
            Notes = renderer.RenderNotes(),
            Hooks = hooks.Select(ToReleaseHook).ToList(),
            Labels = ReleaseHistoryPolicy.ResolveReleaseLabels(existingHistory, isUpgrade, request.Labels)
        };

        // --- 8. Pre-hooks: run before any resource is applied ---
        if (!request.DisableHooks && hooks.Count > 0)
        {
            attempt?.Enter(DeploymentStage.Hook);
            var hookExecutor = new HelmHookExecutor(client, options.FieldManager, timeout);
            var preEvent = isUpgrade ? HelmHookEvent.PreUpgrade : HelmHookEvent.PreInstall;
            await foreach (var hookLine in StreamWithFailureHandlingAsync(
                               hookExecutor.ExecuteHooksWithFailureHandlingAsync(hooks, preEvent, ns, operationToken),
                               error => PersistFailureAsync(error, null))
                               .WithCancellation(operationToken))
            {
                yield return hookLine;
            }
        }

        // --- 9. Apply the main manifest ---
        attempt?.Enter(DeploymentStage.Apply);
        var applier = new KubernetesManifestApplier(client, options.FieldManager);
        var applyOperation = apply(applier, mainManifest, ns, operationToken);
        var applied = 0;
        var appliedResources = new List<string>();
        Exception? applyError = null;
        try
        {
            await foreach (var resource in applyOperation.WithCancellation(operationToken))
            {
                attempt?.Applied();
                applied++;
                appliedResources.Add($"Applied {resource}");
            }
        }
        catch (Exception ex)
        {
            applyError = ex;
        }

        // Emit progress lines before recovery output so the failure reads chronologically.
        foreach (var line in appliedResources)
            yield return line;

        if (applyError is not null)
        {
            // Failure-recovery branch: persist the failed record, run atomic/cleanup-on-fail
            // recovery, stream its lines, then rethrow the original apply error.
            var recovery = await PersistFailureAsync(
                applyError, applier, ManifestRecovery.GetSuccessfullyAppliedManifest(mainManifest, appliedResources, ns));
            foreach (var line in recovery)
                yield return line;
            throw applyError;
        }

        attempt?.AppliedManifest();
        // --- 10. Post-hooks: run only after a successful apply ---
        if (!request.DisableHooks && hooks.Count > 0)
        {
            attempt?.Enter(DeploymentStage.Hook);
            var hookExecutor = new HelmHookExecutor(client, options.FieldManager, timeout);
            var postEvent = isUpgrade ? HelmHookEvent.PostUpgrade : HelmHookEvent.PostInstall;
            await foreach (var hookLine in StreamWithFailureHandlingAsync(
                               hookExecutor.ExecuteHooksWithFailureHandlingAsync(hooks, postEvent, ns, operationToken),
                               error => PersistFailureAsync(error, applier, mainManifest))
                               .WithCancellation(operationToken))
            {
                yield return hookLine;
            }
        }

        // --- 11. Wait for resources to become ready ---
        // The wait is driven by a hand-rolled enumerator (not await foreach) so a wait
        // failure can run recovery and stream its lines before the error is rethrown.
        if ((request.Wait || request.Atomic) && !request.DryRun)
        {
            yield return $"Waiting for resources to be ready (timeout: {timeout}s)...";
            attempt?.Enter(DeploymentStage.Wait);
            var waiter = new KubernetesResourceWaiter(client, timeout);
            await using var waitEnumerator = waiter
                .WaitForReadyAsync(mainManifest, ns, waitForJobs: request.WaitForJobs, cancellationToken: operationToken)
                .GetAsyncEnumerator(operationToken);
            while (true)
            {
                string? waitLine = null;
                Exception? waitError = null;
                var hasNext = false;
                try
                {
                    hasNext = await waitEnumerator.MoveNextAsync();
                    if (hasNext)
                        waitLine = waitEnumerator.Current;
                }
                catch (Exception ex)
                {
                    waitError = ex;
                }

                if (waitLine is not null)
                    yield return waitLine;
                if (waitError is not null)
                {
                    // Failure-recovery branch, same as apply: atomic restores the previous
                    // revision, cleanup-on-fail deletes what this attempt introduced.
                    var recovery = await PersistFailureAsync(waitError, applier, mainManifest);
                    foreach (var line in recovery)
                        yield return line;
                    throw waitError;
                }
                if (!hasNext)
                    break;
            }
        }

        // --- 12. Persist the completed revision ---
        attempt?.Enter(DeploymentStage.Save);
        List<string>? saveRecovery = null;
        Exception? saveError = null;
        try
        {
            var completedAt = DateTimeOffset.UtcNow;
            releaseRecord = releaseRecord with
            {
                UpdatedAt = completedAt,
                FirstDeployedAt = existingHistory.Count == 0 ? completedAt : firstDeployedAt,
                Hooks = hooks.Select(ToReleaseHook).ToList()
            };
            await SaveDeployedAsync(store, releaseRecord, attempt, operationToken);
        }
        catch (Exception ex)
        {
            // Resources are already live even though the record could not be stored.
            // Recovery still runs so atomic/cleanup-on-fail semantics hold here too.
            saveRecovery = await PersistFailureAsync(ex, applier, mainManifest);
            saveError = ex;
        }
        if (saveRecovery is not null)
            foreach (var line in saveRecovery)
                yield return line;
        if (saveError is not null)
            throw saveError;

        // --- 13. Supersede prior revisions and prune history ---
        // Final-save vs operation-timeout: everything below runs under CancellationToken.None.
        // Once the new revision is durable, preserve the single-active-revision invariant
        // even if the caller's operation timeout expires during finalization.
        attempt?.Enter(DeploymentStage.Finalize);
        await SupersedeDeployedReleasesAsync(store, existingHistory, CancellationToken.None);

        // Enforce max history
        var maxHistory = request.MaxHistory ?? options.MaxHistory;
        if (maxHistory > 0)
        {
            await PruneOldReleasesAsync(store, request.ReleaseName, ns, maxHistory, CancellationToken.None);
        }

        yield return $"Release {request.ReleaseName} revision {revision} deployed ({applied} resources)";

        async Task<List<string>> PersistFailureAsync(
            Exception error, KubernetesManifestApplier? appliedBy, string? appliedManifest = null)
        {
            var failed = await RecordFailureAsync(
                store, WithHookExecution(releaseRecord, hooks), attempt, error, isUpgrade, appliedManifest);
            var output = new List<string>();
            // A pre-hook failure has no main resources to compensate.
            if (appliedBy is not null && (request.Atomic || request.CleanupOnFail))
                await recover(appliedBy, failed, output);
            return output;
        }
    }

    // Relays a streamed operation while intercepting failures so the recover callback can
    // persist lifecycle evidence (failed record, cleanup, restore) before rethrowing.
    private static async IAsyncEnumerable<string> StreamWithFailureHandlingAsync(
        IAsyncEnumerable<string> lines,
        Func<Exception, Task<List<string>>> recover)
    {
        await using var enumerator = lines.GetAsyncEnumerator();
        while (true)
        {
            string? line = null;
            Exception? error = null;
            var hasNext = false;
            try
            {
                hasNext = await enumerator.MoveNextAsync();
                if (hasNext)
                    line = enumerator.Current;
            }
            catch (Exception ex)
            {
                error = ex;
            }

            if (line is not null)
                yield return line;
            if (error is not null)
            {
                var recovery = await recover(error);
                foreach (var recoveryLine in recovery)
                    yield return recoveryLine;
                throw error;
            }
            if (!hasNext)
                yield break;
        }
    }
}
