namespace HelmSharp.Registry;

/// <summary>Classifies translated OCI registry HTTP and authentication transport failures.</summary>
public enum OciRegistryErrorKind
{
    /// <summary>An unclassified HTTP failure returned by the registry.</summary>
    Unknown = 0,

    /// <summary>The registry rejected the request as unauthenticated (HTTP 401).</summary>
    Unauthorized,

    /// <summary>The registry rejected the caller as lacking permission (HTTP 403).</summary>
    Forbidden,

    /// <summary>The requested repository, manifest, tag, or blob was not found (HTTP 404).</summary>
    NotFound,

    /// <summary>The registry rate-limited the request (HTTP 429).</summary>
    RateLimited,

    /// <summary>The registry authentication challenge or token exchange failed or is unsupported.</summary>
    AuthenticationChallengeFailed,

    /// <summary>The registry or token endpoint response exceeded the configured byte limit.</summary>
    ResponseLimitExceeded,

    /// <summary>A redirect response was invalid, downgraded TLS, or exceeded the redirect limit.</summary>
    RedirectFailed,

    /// <summary>The registry returned a server error (HTTP 5xx).</summary>
    ServerError,

    /// <summary>The registry rejected the request due to a conflict, such as an immutable or existing tag (HTTP 409).</summary>
    Conflict,

    /// <summary>The registry rejected the manifest or artifact media type as unsupported (HTTP 415).</summary>
    UnsupportedMediaType
}
