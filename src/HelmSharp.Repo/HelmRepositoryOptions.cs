using HelmSharp.Chart;
using HelmSharp.Registry;

namespace HelmSharp.Repo;

/// <summary>
/// Configures the durable repository configuration and cache locations.
/// </summary>
public sealed class HelmRepositoryOptions
{
    /// <summary>
    /// Gets or sets the directory that contains <c>repositories.yaml</c>.
    /// </summary>
    public string? ConfigDirectory { get; init; }

    /// <summary>
    /// Gets or sets the directory used for downloaded charts and repository indexes.
    /// </summary>
    public string? CacheDirectory { get; init; }

    /// <summary>
    /// Gets or sets the full path of the Helm-compatible repository configuration file.
    /// This takes precedence over <see cref="ConfigDirectory"/> and
    /// <c>HELM_REPOSITORY_CONFIG</c>.
    /// </summary>
    public string? RepositoryConfigPath { get; init; }

    /// <summary>
    /// Gets or sets the decompression budgets enforced when downloading and extracting
    /// chart archives. Null applies <see cref="HelmChartArchiveLimits.Default"/>; raise
    /// them only for trusted chart sources.
    /// </summary>
    public HelmChartArchiveLimits? ArchiveLimits { get; init; }

    /// <summary>
    /// Gets or sets optional OCI registry transport options (TLS, custom CA, client certificates,
    /// proxy, plain HTTP, redirects, and timeouts) used for <c>oci://</c> chart pulls.
    /// </summary>
    public OciRegistryTransportOptions? OciTransportOptions { get; init; }

    /// <summary>
    /// Gets or sets an optional credential provider used when authenticating to <c>oci://</c> registries.
    /// </summary>
    public IRegistryCredentialProvider? RegistryCredentialProvider { get; init; }
}
