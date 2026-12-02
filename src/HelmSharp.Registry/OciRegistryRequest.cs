namespace HelmSharp.Registry;

/// <summary>Describes a single OCI Distribution Spec HTTP request scoped to a normalized registry authority.</summary>
public sealed class OciRegistryRequest
{
    /// <summary>Creates a request targeting a normalized registry authority and relative path/query.</summary>
    /// <param name="method">HTTP method for the request.</param>
    /// <param name="registry">Registry hostname or bracketed IPv6 address, optionally with an explicit port.</param>
    /// <param name="pathAndQuery">Absolute-path request target starting with <c>/</c> (for example, <c>/v2/org/chart/manifests/1.0.0</c>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="method"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="registry"/> or <paramref name="pathAndQuery"/> is invalid.</exception>
    public OciRegistryRequest(HttpMethod method, string registry, string pathAndQuery)
    {
        Method = method ?? throw new ArgumentNullException(nameof(method));
        Registry = RegistryCredentialResolver.NormalizeAuthority(registry)
            ?? throw new ArgumentException("Invalid registry authority.", nameof(registry));

        if (string.IsNullOrEmpty(pathAndQuery) ||
            !pathAndQuery.StartsWith('/') ||
            pathAndQuery.StartsWith("//", StringComparison.Ordinal) ||
            pathAndQuery.IndexOfAny(['#', '\\']) >= 0 ||
            pathAndQuery.Any(char.IsControl))
        {
            throw new ArgumentException("OCI request path must be a relative path starting with '/'.", nameof(pathAndQuery));
        }

        PathAndQuery = pathAndQuery;
    }

    /// <summary>HTTP method for the request.</summary>
    public HttpMethod Method { get; }

    /// <summary>Normalized registry authority (host and optional explicit port).</summary>
    public string Registry { get; }

    /// <summary>Validated relative path and optional query string.</summary>
    public string PathAndQuery { get; }

    /// <summary>Optional <c>Accept</c> media types sent on the request.</summary>
    public IReadOnlyList<string>? AcceptMediaTypes { get; init; }

    /// <summary>Optional factory that creates the request content for initial and retried requests.</summary>
    public Func<HttpContent>? ContentFactory { get; init; }

    /// <summary>Optional explicit credential that overrides environment, Helm config, and provider sources for this request.</summary>
    public RegistryCredential? ExplicitCredential { get; init; }

    /// <summary>Optional per-request response byte limit overriding <see cref="OciRegistryTransportOptions.MaxResponseBytes"/>.</summary>
    public long? MaxResponseBytes { get; init; }

    /// <summary>
    /// Optional additional non-authentication request headers.
    /// Supplying <c>Authorization</c> is rejected so credential scoping remains enforced by the transport.
    /// </summary>
    public IReadOnlyDictionary<string, string>? AdditionalHeaders { get; init; }
}
