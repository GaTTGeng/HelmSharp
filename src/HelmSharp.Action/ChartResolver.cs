using HelmSharp.Chart;
using HelmSharp.Registry;
using HelmSharp.Repo;

namespace HelmSharp.Action;

/// <summary>Resolves chart inputs without rendering or formatting command output.</summary>
internal sealed class ChartResolver(
    OperationContextFactory contexts,
    Func<HelmRepositoryOptions?, HelmChartRepository> createRepository)
{
    // Only install/upgrade, template and show manifest resolve remote references before loading.
    // Loading deliberately reads options again, after the repository has been disposed.
    public async Task<HelmChart> ResolveAndLoadAsync(
        string chartRef,
        string? version,
        HelmExecutionOptions options,
        CancellationToken cancellationToken,
        RenderAttempt? attempt = null)
    {
        attempt?.Enter(RenderStep.Resolve);
        var path = await ResolvePathAsync(chartRef, version, options, cancellationToken);
        return await LoadAsync(path, cancellationToken, attempt);
    }

    /// <summary>
    /// Loads a chart with the decompression budgets configured on
    /// <see cref="HelmExecutionOptions.ArchiveLimits"/>, falling back to
    /// <see cref="HelmChartArchiveLimits.Default"/> so untrusted archives are always bounded.
    /// </summary>
    public async Task<HelmChart> LoadAsync(
        string chartPath, CancellationToken cancellationToken, RenderAttempt? attempt = null,
        DistributionAttempt? distribution = null)
    {
        attempt?.Enter(RenderStep.Options);
        var options = await contexts.GetOptionsAsync(cancellationToken);
        attempt?.Enter(RenderStep.Load);
        distribution?.Enter(DistributionStep.Chart);
        return await HelmChartLoader.LoadAsync(chartPath, options.ArchiveLimits, cancellationToken);
    }

    /// <summary>
    /// Resolves a chart reference to a local path: existing paths pass through, http(s)/oci
    /// references are pulled first. Plain repo/chart shorthand stays unchanged here.
    /// </summary>
    public async Task<string> ResolvePathAsync(
        string chartRef,
        string? version,
        HelmExecutionOptions options,
        CancellationToken cancellationToken)
    {
        // Pass existing paths through, even when their names start with "http".
        if (Directory.Exists(chartRef) || File.Exists(chartRef))
            return chartRef;

        // Preserve the broad prefix check. The repository decides which URLs it supports.
        if (chartRef.StartsWith("http", StringComparison.OrdinalIgnoreCase) ||
            chartRef.StartsWith("oci://", StringComparison.OrdinalIgnoreCase))
        {
            using var repo = createRepository(CreateRepositoryOptions(options));
            return await repo.PullChartAsync(chartRef, version, cancellationToken);
        }

        return chartRef;
    }

    public static HelmRepositoryOptions CreateRepositoryOptions(HelmExecutionOptions options)
        => new()
        {
            ArchiveLimits = options.ArchiveLimits,
            OciTransportOptions = options.OciRegistryTransportOptions,
            RegistryCredentialProvider = options.RegistryCredentialStore
                ?? (IRegistryCredentialProvider)new DefaultRegistryCredentialProvider()
        };
}
