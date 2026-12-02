using System.Net;

namespace HelmSharp.Registry;

/// <summary>
/// Thrown when an OCI registry request fails due to authentication, authorization, rate limiting,
/// redirect policy, response size limits, or registry HTTP errors.
/// Diagnostic messages intentionally omit credentials, tokens, and authorization headers.
/// </summary>
public sealed class OciRegistryException : Exception
{
    /// <summary>Creates a redacted OCI registry transport exception.</summary>
    public OciRegistryException(
        OciRegistryErrorKind kind,
        string message,
        HttpStatusCode? statusCode = null,
        string? registryErrorCode = null,
        TimeSpan? retryAfter = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
        StatusCode = statusCode;
        RegistryErrorCode = registryErrorCode;
        RetryAfter = retryAfter;
    }

    /// <summary>Structured classification of the registry failure.</summary>
    public OciRegistryErrorKind Kind { get; }

    /// <summary>HTTP status code returned by the registry or token endpoint, when available.</summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>Sanitized OCI distribution error code (for example, <c>UNAUTHORIZED</c> or <c>TOOMANYREQUESTS</c>), when reported.</summary>
    public string? RegistryErrorCode { get; }

    /// <summary>Suggested retry delay parsed from a <c>Retry-After</c> header, when provided.</summary>
    public TimeSpan? RetryAfter { get; }
}
