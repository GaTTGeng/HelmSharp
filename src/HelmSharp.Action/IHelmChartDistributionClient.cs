using HelmSharp.Repo;

namespace HelmSharp.Action;

/// <summary>Packages and pulls charts. This contract does not imply publication support.</summary>
public interface IHelmChartDistributionClient
{
    /// <summary>Packages a chart with the requested options, including any requested dependency update.</summary>
    /// <param name="request">Chart directory, destination and packaging options.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The archive path on success, or failure diagnostics.</returns>
    Task<CommandResult> PackageAsync(
        HelmPackageRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Packages a chart directory as a versioned <c>.tgz</c> archive.</summary>
    /// <param name="chartPath">Path to the local chart.</param>
    /// <param name="destination">Output directory, or null for the current directory.</param>
    /// <param name="version">Optional chart version override.</param>
    /// <param name="appVersion">Optional application version override.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The archive path on success, or failure diagnostics.</returns>
    Task<CommandResult> PackageAsync(
        string chartPath,
        string? destination = null,
        string? version = null,
        string? appVersion = null,
        CancellationToken cancellationToken = default);

    /// <summary>Pulls a chart with the requested source, verification and extraction options.</summary>
    /// <param name="request">Chart reference and pull options.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Confirmation with the resulting path.</returns>
    Task<CommandResult> PullAsync(
        HelmPullRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Downloads a chart archive without extracting it.</summary>
    /// <param name="chartRef">Chart reference to download.</param>
    /// <param name="version">Optional version or version constraint to resolve.</param>
    /// <param name="destination">Output directory, or null for the current directory.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Confirmation with the downloaded archive path.</returns>
    Task<CommandResult> PullAsync(
        string chartRef,
        string? version = null,
        string? destination = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Publishes charts to OCI registries. Discover this capability separately from packaging or credential management.</summary>
public interface IHelmChartPublisher
{
    /// <summary>Pushes an archive or packages and pushes a chart directory to an OCI destination.</summary>
    /// <param name="chartRef">Path to a local chart directory or packaged archive.</param>
    /// <param name="remote">OCI destination, such as <c>oci://registry.example.com/team</c>.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The published reference and digest on success, or failure diagnostics.</returns>
    Task<CommandResult> PushAsync(
        string chartRef,
        string remote,
        CancellationToken cancellationToken = default);
}
