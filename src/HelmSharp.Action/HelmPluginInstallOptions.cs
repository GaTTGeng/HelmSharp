namespace HelmSharp.Action;

/// <summary>
/// Chooses trusted plugin sources for a <see cref="HelmPluginManager"/>. These checks do not
/// verify the publisher, validate the downloaded content, or sandbox execution.
/// </summary>
public sealed class HelmPluginInstallOptions
{
    /// <summary>
    /// Exact, case-insensitive host names compared to <see cref="Uri.IdnHost"/> at every hop.
    /// Use ASCII names without ports or wildcards. The manager snapshots this collection.
    /// Null allows all hosts; an empty collection denies all remote installs.
    /// </summary>
    public IReadOnlyCollection<string>? AllowedHosts { get; init; }

    /// <summary>
    /// Optional additional check of the initial absolute URI and each resolved redirect.
    /// Return false to deny a port, path or other source. Cannot override the built-in checks.
    /// </summary>
    public Func<Uri, bool>? IsRemoteSourceAllowed { get; init; }

    /// <summary>
    /// Permit an initial HTTP URL on a trusted network. HTTP provides no confidentiality or
    /// integrity. Defaults to false. Redirects from HTTPS to HTTP are always rejected.
    /// </summary>
    public bool AllowInsecureHttp { get; init; }

    /// <summary>
    /// Permit trusted local directory paths, independently of the remote checks. Defaults
    /// to false for explicit options. The original manager constructor permits local paths.
    /// </summary>
    public bool AllowLocalDirectories { get; init; }

    /// <summary>
    /// Optional trusted, caller-owned, single-hop HTTP transport. It must preserve TLS
    /// validation and must not follow redirects, rewrite destinations, or supply credentials
    /// or cookies. Custom handlers are responsible for honoring this contract.
    /// </summary>
    public HttpMessageHandler? HttpMessageHandler { get; init; }
}
