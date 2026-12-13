using HelmSharp.Repo;

namespace HelmSharp.Action;

/// <summary>
/// Explicitly binds individual chart capabilities to a legacy <see cref="IHelmClient"/>.
/// These factories do not discover support. Use one only when the provider is known to
/// implement every operation in that contract. For unknown clients, test the interface directly.
/// </summary>
/// <remarks>
/// Adapters borrow the client and forward each call to the matching overload without
/// inspecting inputs, retrying or changing the returned task.
/// </remarks>
public static class HelmChartAdapters
{
    /// <summary>Adapts a known implementation of every <see cref="IHelmChartClient"/> operation.</summary>
    /// <param name="client">The existing client. The caller retains ownership.</param>
    /// <returns>A view exposing only this capability.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> is null.</exception>
    public static IHelmChartClient ForInspection(IHelmClient client)
        => new Inspection(client ?? throw new ArgumentNullException(nameof(client)));

    /// <summary>Adapts a known implementation of every <see cref="IHelmChartCreator"/> operation.</summary>
    /// <param name="client">The existing client. The caller retains ownership.</param>
    /// <returns>A view exposing only this capability.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> is null.</exception>
    public static IHelmChartCreator ForCreation(IHelmClient client)
        => new Creation(client ?? throw new ArgumentNullException(nameof(client)));

    /// <summary>Adapts a known implementation of every <see cref="IHelmChartDistributionClient"/> operation.</summary>
    /// <param name="client">The existing client. The caller retains ownership.</param>
    /// <returns>A view exposing only this capability.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> is null.</exception>
    public static IHelmChartDistributionClient ForDistribution(IHelmClient client)
        => new Distribution(client ?? throw new ArgumentNullException(nameof(client)));

    /// <summary>Adapts a known implementation of every <see cref="IHelmChartPublisher"/> operation.</summary>
    /// <param name="client">The existing client. The caller retains ownership.</param>
    /// <returns>A view exposing only this capability.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> is null.</exception>
    public static IHelmChartPublisher ForPublication(IHelmClient client)
        => new Publication(client ?? throw new ArgumentNullException(nameof(client)));

    /// <summary>Adapts a known implementation of every <see cref="IHelmDependencyClient"/> operation.</summary>
    /// <param name="client">The existing client. The caller retains ownership.</param>
    /// <returns>A view exposing only this capability.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> is null.</exception>
    public static IHelmDependencyClient ForDependencies(IHelmClient client)
        => new Dependencies(client ?? throw new ArgumentNullException(nameof(client)));

    private sealed class Inspection(IHelmClient client) : IHelmChartClient
    {
        public Task<CommandResult> LintAsync(
            string chartPath, string? valuesContent, Dictionary<string, string>? setValues,
            CancellationToken cancellationToken)
            => client.LintAsync(chartPath, valuesContent, setValues, cancellationToken);

        public Task<CommandResult> ShowManifestAsync(
            string chartPath, string? version, string? valuesContent, Dictionary<string, string>? setValues,
            CancellationToken cancellationToken)
            => client.ShowManifestAsync(chartPath, version, valuesContent, setValues, cancellationToken);

        public Task<CommandResult> ShowChartAsync(
            string chartPath, CancellationToken cancellationToken)
            => client.ShowChartAsync(chartPath, cancellationToken);

        public Task<CommandResult> ShowValuesAsync(
            string chartPath, CancellationToken cancellationToken)
            => client.ShowValuesAsync(chartPath, cancellationToken);

        public Task<CommandResult> ShowReadmeAsync(
            string chartPath, CancellationToken cancellationToken)
            => client.ShowReadmeAsync(chartPath, cancellationToken);

        public Task<CommandResult> ShowCrdsAsync(
            string chartPath, CancellationToken cancellationToken)
            => client.ShowCrdsAsync(chartPath, cancellationToken);

        public Task<CommandResult> ShowAllAsync(
            string chartPath, CancellationToken cancellationToken)
            => client.ShowAllAsync(chartPath, cancellationToken);
    }

    private sealed class Creation(IHelmClient client) : IHelmChartCreator
    {
        public Task<CommandResult> CreateAsync(
            string chartName, string? destination, string? starter, CancellationToken cancellationToken)
            => client.CreateAsync(chartName, destination, starter, cancellationToken);
    }

    private sealed class Distribution(IHelmClient client) : IHelmChartDistributionClient
    {
        public Task<CommandResult> PackageAsync(
            HelmPackageRequest request, CancellationToken cancellationToken)
            => client.PackageAsync(request, cancellationToken);

        public Task<CommandResult> PackageAsync(
            string chartPath, string? destination, string? version, string? appVersion,
            CancellationToken cancellationToken)
            => client.PackageAsync(chartPath, destination, version, appVersion, cancellationToken);

        public Task<CommandResult> PullAsync(
            HelmPullRequest request, CancellationToken cancellationToken)
            => client.PullAsync(request, cancellationToken);

        public Task<CommandResult> PullAsync(
            string chartRef, string? version, string? destination, CancellationToken cancellationToken)
            => client.PullAsync(chartRef, version, destination, cancellationToken);
    }

    private sealed class Publication(IHelmClient client) : IHelmChartPublisher
    {
        public Task<CommandResult> PushAsync(
            string chartRef, string remote, CancellationToken cancellationToken)
            => client.PushAsync(chartRef, remote, cancellationToken);
    }

    private sealed class Dependencies(IHelmClient client) : IHelmDependencyClient
    {
        public Task<CommandResult> DependencyBuildAsync(
            HelmDependencyBuildRequest request, CancellationToken cancellationToken)
            => client.DependencyBuildAsync(request, cancellationToken);

        public Task<CommandResult> DependencyBuildAsync(
            string chartPath, CancellationToken cancellationToken)
            => client.DependencyBuildAsync(chartPath, cancellationToken);

        public Task<CommandResult> DependencyListAsync(
            HelmDependencyListRequest request, CancellationToken cancellationToken)
            => client.DependencyListAsync(request, cancellationToken);

        public Task<CommandResult> DependencyListAsync(
            string chartPath, CancellationToken cancellationToken)
            => client.DependencyListAsync(chartPath, cancellationToken);

        public Task<CommandResult> DependencyUpdateAsync(
            HelmDependencyUpdateRequest request, CancellationToken cancellationToken)
            => client.DependencyUpdateAsync(request, cancellationToken);

        public Task<CommandResult> DependencyUpdateAsync(
            string chartPath, CancellationToken cancellationToken)
            => client.DependencyUpdateAsync(chartPath, cancellationToken);
    }
}
