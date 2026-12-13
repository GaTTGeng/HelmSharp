using HelmSharp.Action;

namespace HelmSharp.DocsSnippets;

public static class ClientCapabilities
{
    // #region render-only
    public static Task<CommandResult> RenderAsync(
        IHelmRenderer renderer, string chartPath, CancellationToken cancellationToken = default)
        => renderer.TemplateAsync(new HelmTemplateRequest
        {
            ReleaseName = "preview",
            Chart = chartPath
        }, cancellationToken);
    // #endregion render-only

    // #region release-only
    public static Task<CommandResult> PreviewReleaseAsync(
        IHelmReleaseClient releases, string chartPath, CancellationToken cancellationToken = default)
        => releases.UpgradeInstallAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "preview",
            Chart = chartPath,
            DryRun = true
        }, cancellationToken);
    // #endregion release-only

    // #region optional-status
    public static async Task<CommandResult?> TryReadStatusAsync(
        IHelmClient client, string name, int revision, CancellationToken cancellationToken = default)
    {
        if (client is not IHelmRevisionStatusReader reader)
            return null;

        return await reader.StatusRevisionAsync(name, revision, cancellationToken: cancellationToken);
    }
    // #endregion optional-status

    // #region chart-dependencies
    public static Task<CommandResult> ListDependenciesAsync(
        IHelmDependencyClient dependencies, string chartPath, CancellationToken cancellationToken = default)
        => dependencies.DependencyListAsync(
            new HelmDependencyListRequest { ChartPath = chartPath }, cancellationToken);

    public static async Task<CommandResult?> TryInspectChartAsync(
        IHelmClient client, string chartPath, CancellationToken cancellationToken = default)
    {
        if (client is not IHelmChartClient charts)
            return null;

        return await charts.ShowChartAsync(chartPath, cancellationToken);
    }
    // #endregion chart-dependencies

    // #region repository-hub
    public static Task<CommandResult> BuildIndexAsync(
        IHelmRepositoryClient repositories, string directory, CancellationToken cancellationToken = default)
        => repositories.RepoIndexAsync(directory, cancellationToken: cancellationToken);

    public static async Task<CommandResult?> TrySearchHubAsync(
        IHelmClient client, string keyword, CancellationToken cancellationToken = default)
    {
        if (client is not IHelmHubSearch hub)
            return null;

        return await hub.SearchHubAsync(keyword, cancellationToken);
    }
    // #endregion repository-hub
}
