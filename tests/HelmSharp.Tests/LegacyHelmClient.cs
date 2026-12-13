using HelmSharp.Action;
using HelmSharp.Repo;

namespace HelmSharp.Tests;

// Compile an implementation of only the 48 required legacy members. Deliberately
// omit revision status, revision values and request-based rollback to keep their defaults.
internal class LegacyHelmClient : IHelmClient
{
    private static InvalidOperationException UnexpectedCall() => new("Discovery must not call the legacy client.");

    Task<CommandResult> IHelmClient.CreateAsync(
        string chartName, string? destination, string? starter, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.DependencyBuildAsync(
        HelmDependencyBuildRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.DependencyBuildAsync(string chartPath, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.DependencyListAsync(
        HelmDependencyListRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.DependencyListAsync(string chartPath, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.DependencyUpdateAsync(
        HelmDependencyUpdateRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.DependencyUpdateAsync(string chartPath, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.DiffAsync(
        string releaseName, HelmUpgradeInstallRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.EnvAsync(CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.GetAllAsync(
        string releaseName, string? @namespace, int revision, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.GetHooksAsync(
        string releaseName, string? @namespace, int revision, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.GetManifestAsync(
        string releaseName, string? @namespace, int revision, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.GetNotesAsync(
        string releaseName, string? @namespace, int revision, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.GetValuesAsync(
        string releaseName, string? @namespace, bool allValues, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.HistoryAsync(
        string releaseName, string? @namespace, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.LintAsync(
        string chartPath, string? valuesContent, Dictionary<string, string>? setValues,
        CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.ListReleasesAsync(
        string? @namespace, bool allNamespaces, string? selector, int? limit,
        CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.PackageAsync(HelmPackageRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.PackageAsync(
        string chartPath, string? destination, string? version, string? appVersion,
        CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.PullAsync(HelmPullRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.PullAsync(
        string chartRef, string? version, string? destination, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.PushAsync(string chartRef, string remote, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.RegistryLoginAsync(
        string host, string username, string password, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.RegistryLogoutAsync(string host, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.RepoAddAsync(
        string name, string url, string? username, string? password, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.RepoIndexAsync(
        HelmRepoIndexRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.RepoIndexAsync(
        string dirPath, string? url, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.RepoListAsync(CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.RepoRemoveAsync(string name, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.RepoUpdateAsync(CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.RollbackAsync(
        string releaseName, int revision, string? @namespace, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.SearchHubAsync(string keyword, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.SearchRepoAsync(
        string keyword, string? repoUrl, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.ShowAllAsync(string chartPath, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.ShowChartAsync(string chartPath, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.ShowCrdsAsync(string chartPath, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.ShowManifestAsync(
        string chartPath, string? version, string? valuesContent, Dictionary<string, string>? setValues,
        CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.ShowReadmeAsync(string chartPath, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.ShowValuesAsync(string chartPath, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.StatusAsync(
        string releaseName, string? @namespace, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.TemplateAsync(HelmTemplateRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.TemplateWithNotesAsync(
        HelmTemplateRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.TestAsync(
        string releaseName, string? @namespace, int? timeoutSeconds, bool showLogs,
        CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.UninstallAsync(
        HelmUninstallRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.UninstallAsync(
        string releaseName, string? @namespace, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.UpgradeInstallAsync(
        HelmUpgradeInstallRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    IAsyncEnumerable<string> IHelmClient.UpgradeInstallStreamAsync(
        HelmUpgradeInstallRequest request, CancellationToken cancellationToken)
        => throw UnexpectedCall();

    Task<CommandResult> IHelmClient.VersionAsync(CancellationToken cancellationToken)
        => throw UnexpectedCall();
}
