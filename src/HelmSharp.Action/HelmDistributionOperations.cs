using HelmSharp.Registry;
using HelmSharp.Repo;

namespace HelmSharp.Action;

/// <summary>
/// Typed chart distribution and dependency operations. None writes to Kubernetes.
/// Authorize paths, chart inputs and destinations before use. Files and registry changes are not transactional.
/// Caller cancellation throws; a missing receipt does not guarantee that a write did not happen.
/// </summary>
public sealed class HelmDistributionOperations
{
    private readonly OperationContextFactory _contexts;
    private readonly ChartDistributionOperation _distribution;
    private readonly DependencyOperation _dependencies;

    /// <summary>Uses the same repository and OCI defaults as the command client.</summary>
    public HelmDistributionOperations(IHelmOptionsProvider optionsProvider)
        : this(optionsProvider, static options => new HelmChartRepository(options!),
            static options => new OciRegistryClient(options.OciRegistryTransportOptions,
                options.RegistryCredentialStore, downloadDirectory: null))
    {
    }

    internal HelmDistributionOperations(IHelmOptionsProvider optionsProvider,
        Func<HelmRepositoryOptions?, HelmChartRepository> createRepository,
        Func<HelmExecutionOptions, OciRegistryClient> createRegistry)
    {
        ArgumentNullException.ThrowIfNull(optionsProvider);
        _contexts = new OperationContextFactory(optionsProvider);
        _dependencies = new DependencyOperation(_contexts, new ChartResolver(_contexts, createRepository), createRepository);
        _distribution = new ChartDistributionOperation(_contexts, createRepository, _dependencies.UpdateAsync, createRegistry);
    }

    /// <summary>Packages a local chart and returns the effective name, version and archive path.</summary>
    public Task<HelmOperationResult<HelmChartPackage>> PackageResultAsync(
        string chartPath, string? destination = null, string? version = null, string? appVersion = null,
        CancellationToken cancellationToken = default)
        => PackageResultAsync(new HelmPackageRequest
        {
            ChartPath = chartPath, Destination = destination, Version = version, AppVersion = appVersion
        }, cancellationToken);

    /// <summary>Optionally updates dependencies first. SkipSchemaValidation is unsupported.</summary>
    public Task<HelmOperationResult<HelmChartPackage>> PackageResultAsync(
        HelmPackageRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var attempt = new DistributionAttempt(nameof(IHelmClient.PackageAsync), cancellationToken);
        return attempt.RunAsync(request.ChartPath, nameof(request.ChartPath), async () =>
        {
            if (request.DependencyUpdate)
            {
                var update = new HelmDependencyUpdateRequest { ChartPath = request.ChartPath };
                attempt.Check(await _dependencies.UpdateCoreAsync(update, cancellationToken, attempt));
            }
            attempt.Enter(DistributionStep.Package);
            return await HelmChartPackager.PackageChartAsync(
                request.ChartPath, request.Destination, request.Version, request.AppVersion, cancellationToken);
        }, request.SkipSchemaValidation ? nameof(request.SkipSchemaValidation) : null);
    }

    /// <summary>Returns the local path and the chart selector when resolved by the transport.</summary>
    public Task<HelmOperationResult<HelmChartDownload>> PullResultAsync(
        string chartRef, string? version = null, string? destination = null, CancellationToken cancellationToken = default)
        => PullResultAsync(new HelmPullRequest
        {
            ChartReference = chartRef, Version = version, Destination = destination
        }, cancellationToken);

    /// <summary>Returns the extracted directory when requested, otherwise the archive or unchanged local path.</summary>
    public Task<HelmOperationResult<HelmChartDownload>> PullResultAsync(
        HelmPullRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var attempt = new DistributionAttempt(nameof(IHelmClient.PullAsync), cancellationToken);
        var reference = request.ChartReference;
        var unsupported = reference?.Contains("://", StringComparison.Ordinal) == true &&
            !reference.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !reference.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            !reference.StartsWith("oci://", StringComparison.OrdinalIgnoreCase);
        return attempt.RunAsync(reference!, nameof(request.ChartReference),
            () => _distribution.DownloadAsync(request, cancellationToken, attempt),
            unsupported ? nameof(request.ChartReference) : null);
    }

    /// <summary>Returns the OCI client's publication receipt only after manifest acknowledgement.</summary>
    public Task<HelmOperationResult<OciChartPushResult>> PushResultAsync(
        string chartRef, string remote, CancellationToken cancellationToken = default)
    {
        var attempt = new DistributionAttempt(nameof(IHelmClient.PushAsync), cancellationToken);
        return attempt.RunAsync(chartRef, nameof(HelmPullRequest.ChartReference), async () =>
        {
            attempt.Enter(DistributionStep.Chart);
            var archive = ChartDistributionOperation.IsArchive(chartRef);
            if (!archive && !Directory.Exists(chartRef))
                throw new FileNotFoundException();
            attempt.Enter(DistributionStep.Options);
            var options = await _contexts.GetOptionsAsync(cancellationToken);
            attempt.Enter(DistributionStep.Chart);
            return await _distribution.PublishAsync(chartRef, remote, archive, options, cancellationToken, attempt);
        }, RequestValidator.IsValidPushDestination(remote) ? null : "Remote");
    }

    /// <summary>Returns observed dependency statuses in declaration order.</summary>
    public Task<HelmOperationResult<IReadOnlyList<HelmDependencyStatus>>> DependencyListResultAsync(
        string chartPath, CancellationToken cancellationToken = default)
        => DependencyListResultAsync(new HelmDependencyListRequest { ChartPath = chartPath }, cancellationToken);

    /// <summary>Reports missing or inconsistent entries as statuses, not failed list operations.</summary>
    public Task<HelmOperationResult<IReadOnlyList<HelmDependencyStatus>>> DependencyListResultAsync(
        HelmDependencyListRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var attempt = new DistributionAttempt(nameof(IHelmClient.DependencyListAsync), cancellationToken);
        return attempt.RunAsync<IReadOnlyList<HelmDependencyStatus>>(request.ChartPath, nameof(request.ChartPath), async () =>
        {
            var rows = await _dependencies.InspectAsync(request, cancellationToken, attempt);
            if (rows.Count == 0)
                attempt.Warn("dependency.none");
            else if (request.IncludeDiagnostics && rows.Any(row => row.Status is not ("ok" or "unpacked")))
                attempt.Warn("dependency.attention");
            return Array.AsReadOnly(rows.Select(row => new HelmDependencyStatus(row.Dependency.Name, row.Dependency.Version,
                DependencyRun.Identity(row.Dependency.Repository), row.Status)).ToArray());
        });
    }

    /// <summary>Resolves dependencies, installs staged archives and writes a changed lock.</summary>
    public Task<HelmOperationResult<HelmDependencyUpdate>> DependencyUpdateResultAsync(
        string chartPath, CancellationToken cancellationToken = default)
        => DependencyUpdateResultAsync(new HelmDependencyUpdateRequest { ChartPath = chartPath }, cancellationToken);

    /// <summary>Returns resolved versions and the observed archive and lock outcomes.</summary>
    public Task<HelmOperationResult<HelmDependencyUpdate>> DependencyUpdateResultAsync(
        HelmDependencyUpdateRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var attempt = new DistributionAttempt(nameof(IHelmClient.DependencyUpdateAsync), cancellationToken);
        return attempt.RunAsync(request.ChartPath, nameof(request.ChartPath), async () =>
        {
            var run = await _dependencies.UpdateCoreAsync(request, cancellationToken, attempt);
            attempt.Check(run);
            return new HelmDependencyUpdate(run);
        });
    }

    /// <summary>Rebuilds dependencies from Chart.lock without rewriting the lock.</summary>
    public Task<HelmOperationResult<HelmDependencyBuild>> DependencyBuildResultAsync(
        string chartPath, CancellationToken cancellationToken = default)
        => DependencyBuildResultAsync(new HelmDependencyBuildRequest { ChartPath = chartPath }, cancellationToken);

    /// <summary>Returns the validated lock digest, observed versions and committed archive outcomes.</summary>
    public Task<HelmOperationResult<HelmDependencyBuild>> DependencyBuildResultAsync(
        HelmDependencyBuildRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var attempt = new DistributionAttempt(nameof(IHelmClient.DependencyBuildAsync), cancellationToken);
        return attempt.RunAsync(request.ChartPath, nameof(request.ChartPath), async () =>
        {
            var run = await _dependencies.BuildCoreAsync(request, cancellationToken, attempt);
            attempt.Check(run);
            return new HelmDependencyBuild(run);
        });
    }
}
