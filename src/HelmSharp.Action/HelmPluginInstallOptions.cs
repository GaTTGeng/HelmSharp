namespace HelmSharp.Action;

/// <summary>
/// Chooses trusted plugin sources for a <see cref="HelmPluginManager"/>. An optional digest
/// pins downloaded bytes. It does not authenticate a publisher or sandbox execution.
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
    /// Expected SHA-256 of the final download before extraction or text conversion.
    /// Use 64 hexadecimal digits with an optional <c>sha256:</c> prefix. A configured
    /// pin always applies, even if <see cref="RequireSha256"/> is false. Obtain this
    /// value independently from a trusted source and use one manager per pinned artifact.
    /// </summary>
    public string? ExpectedSha256 { get; init; }

    /// <summary>
    /// Require a non-null <see cref="ExpectedSha256"/> when constructing the manager.
    /// Defaults to false for compatibility. A custom verifier cannot replace a required pin.
    /// </summary>
    public bool RequireSha256 { get; init; }

    /// <summary>
    /// Optional additional check (for example, a host-provided signature check) on a private
    /// copy of the response bytes, after any configured digest passes. Return true to accept.
    /// Rejection, cancellation or an exception stops installation before writing any files.
    /// </summary>
    public Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask<bool>>? VerifyContentAsync { get; init; }

    /// <summary>
    /// Permit trusted local directory paths. Defaults to false for explicit options.
    /// The original constructor permits local paths. A configured digest or content
    /// verifier always disables local sources because a directory is not a single download.
    /// </summary>
    public bool AllowLocalDirectories { get; init; }

    /// <summary>
    /// Optional trusted, caller-owned, single-hop HTTP transport. It must preserve TLS
    /// validation and must not follow redirects, rewrite destinations, or supply credentials
    /// or cookies. Custom handlers are responsible for honoring this contract.
    /// </summary>
    public HttpMessageHandler? HttpMessageHandler { get; init; }
}
