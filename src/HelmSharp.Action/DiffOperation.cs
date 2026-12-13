using System.Text;
using HelmSharp.Chart;
using HelmSharp.Engine;
using HelmSharp.Release;
using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Print the deployed and prospective manifests without applying or saving either.</summary>
internal sealed class DiffOperation(
    OperationContextFactory contexts,
    ChartResolver charts,
    Func<HelmExecutionOptions, string?, string?, CancellationToken, Task<IReleaseReader>> openReader)
{
    public async Task<CommandResult> DiffAsync(
        string releaseName,
        HelmUpgradeInstallRequest request,
        CancellationToken cancellationToken = default)
    {
        var comparison = await CompareAsync(releaseName, request, cancellationToken);
        var output = new StringBuilder();
        output.AppendLine("=== Current Manifest ===");
        output.AppendLine(comparison.CurrentManifest);
        output.AppendLine("=== New Manifest ===");
        output.AppendLine(comparison.ProposedManifest);
        return Ok(output.ToString());
    }

    internal async Task<HelmManifestComparison> CompareAsync(string releaseName, HelmUpgradeInstallRequest request,
        CancellationToken cancellationToken, RenderAttempt? attempt = null)
    {
        var context = await contexts.CreateAsync(cancellationToken);
        var options = context.Options;
        var ns = context.ResolveNamespace(request.Namespace);
        attempt?.BeforeReader(ns);
        using var reader = await openReader(
            options, request.KubeConfigPath, request.KubeConfigContent, cancellationToken);

        // --- 1. Current side: the latest deployed revision's stored manifest ---
        // Only "deployed" records count; a failed/pending latest must not be shown as current.
        attempt?.Enter(RenderStep.History);
        var history = await reader.HistoryAsync(releaseName, ns, cancellationToken);
        var currentManifest = history
            .Where(record => string.Equals(record.Status, "deployed", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(record => record.Revision)
            .Select(record => record.Manifest)
            .FirstOrDefault();

        // --- 2. New side: render with the same install/upgrade render-state rules ---
        var chart = await charts.LoadAsync(request.Chart, cancellationToken, attempt);
        attempt?.Enter(RenderStep.Values);
        var valuesFiles = ValuesFileOrder.Combine(request.ValuesFile, request.ValuesFiles);
        var values = await HelmValues.BuildAsync(
            chart, valuesFiles, request.ValuesContent, request.SetValues, request.SetFileValues,
            request.SetStringValues, request.SetJsonValues, cancellationToken);
        attempt?.Enter(RenderStep.Render);
        var newManifest = RenderDiffManifest(chart, releaseName, ns, values, options, history);

        return new HelmManifestComparison(currentManifest, newManifest);
    }

    /// <summary>
    /// Renders the prospective manifest for a diff using the same upgrade/install render state
    /// rules (<c>.Release.IsUpgrade</c> and next revision number) as a real lifecycle operation.
    /// </summary>
    internal static string RenderDiffManifest(
        HelmChart chart,
        string releaseName,
        string releaseNamespace,
        Dictionary<string, object?> values,
        HelmExecutionOptions options,
        IReadOnlyCollection<HelmReleaseRecord> history)
    {
        var (isUpgrade, revision) = ReleaseHistoryPolicy.ResolveReleaseRenderState(history);
        var renderer = new HelmTemplateRenderer(
            chart,
            releaseName,
            releaseNamespace,
            values,
            options.KubeVersion,
            options.ApiVersions,
            isUpgrade,
            revision);
        return renderer.Render();
    }
}
