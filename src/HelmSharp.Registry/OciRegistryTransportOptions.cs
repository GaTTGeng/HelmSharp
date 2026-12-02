using System.Net;
using System.Security.Cryptography.X509Certificates;

namespace HelmSharp.Registry;

/// <summary>Configures TLS, custom CA, client certificates, proxy, redirect, and size-limit policies for <see cref="OciRegistryTransport"/>.</summary>
public sealed class OciRegistryTransportOptions
{
    /// <summary>Default maximum number of HTTP redirects followed per request.</summary>
    public const int DefaultMaxRedirects = 10;

    /// <summary>Default maximum response body size in bytes (100 MiB).</summary>
    public const long DefaultMaxResponseBytes = 100L * 1024 * 1024;

    /// <summary>Default maximum metadata and token response size in bytes (1 MiB).</summary>
    public const int DefaultMaxMetadataResponseBytes = 1024 * 1024;

    /// <summary>Default maximum error response body size in bytes inspected for OCI error codes (64 KiB).</summary>
    public const int DefaultMaxErrorBodyBytes = 64 * 1024;

    /// <summary>Default <c>User-Agent</c> header sent on OCI registry requests.</summary>
    public const string DefaultUserAgent = "HelmSharp";

    /// <summary>Default per-request timeout.</summary>
    public static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(100);

    /// <summary>
    /// Allows plain HTTP (<c>http://</c>) requests instead of HTTPS.
    /// Defaults to <see langword="false"/> so registry traffic requires TLS unless explicitly opted in for local or development registries.
    /// </summary>
    public bool AllowPlainHttp { get; set; }

    /// <summary>
    /// Explicitly disables TLS server certificate validation.
    /// Defaults to <see langword="false"/> and cannot be combined with custom CA settings.
    /// </summary>
    public bool InsecureSkipTlsVerify { get; set; }

    /// <summary>Optional path to a PEM or DER file containing custom trusted root CA certificates.</summary>
    public string? CaFilePath { get; set; }

    /// <summary>Optional in-memory collection of custom trusted root CA certificates.</summary>
    public X509Certificate2Collection? CustomTrustedRoots { get; set; }

    /// <summary>Optional path to a PEM or PKCS#12 client certificate file for mutual TLS.</summary>
    public string? ClientCertificateFilePath { get; set; }

    /// <summary>Optional path to a PEM private key file paired with <see cref="ClientCertificateFilePath"/>.</summary>
    public string? ClientKeyFilePath { get; set; }

    /// <summary>Optional in-memory client certificate for mutual TLS.</summary>
    public X509Certificate2? ClientCertificate { get; set; }

    /// <summary>
    /// Controls whether the internally created HTTP handler uses a proxy (either <see cref="Proxy"/> or system/environment proxy settings).
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool UseProxy { get; set; } = true;

    /// <summary>Optional explicit proxy used when <see cref="UseProxy"/> is <see langword="true"/>.</summary>
    public IWebProxy? Proxy { get; set; }

    /// <summary>Maximum number of HTTP redirects followed per request. Defaults to <see cref="DefaultMaxRedirects"/>.</summary>
    public int MaxRedirects { get; set; } = DefaultMaxRedirects;

    /// <summary>Default maximum response payload size in bytes. Defaults to <see cref="DefaultMaxResponseBytes"/>.</summary>
    public long MaxResponseBytes { get; set; } = DefaultMaxResponseBytes;

    /// <summary>Maximum byte size accepted for authentication token responses. Defaults to <see cref="DefaultMaxMetadataResponseBytes"/>.</summary>
    public int MaxMetadataResponseBytes { get; set; } = DefaultMaxMetadataResponseBytes;

    /// <summary>Maximum byte size read from non-success responses when extracting OCI error codes. Defaults to <see cref="DefaultMaxErrorBodyBytes"/>.</summary>
    public int MaxErrorBodyBytes { get; set; } = DefaultMaxErrorBodyBytes;

    /// <summary>Optional Helm registry config file path passed to <see cref="RegistryCredentialResolver"/>.</summary>
    public string? HelmRegistryConfigPath { get; set; }

    /// <summary>Value sent in the <c>User-Agent</c> request header. Defaults to <see cref="DefaultUserAgent"/>.</summary>
    public string UserAgent { get; set; } = DefaultUserAgent;

    /// <summary>Per-request timeout when not canceled earlier by the caller. Defaults to <see cref="DefaultRequestTimeout"/>.</summary>
    public TimeSpan RequestTimeout { get; set; } = DefaultRequestTimeout;

    internal void Validate()
    {
        if (MaxRedirects < 0)
            throw new ArgumentOutOfRangeException(nameof(MaxRedirects), "Maximum redirects cannot be negative.");
        if (MaxResponseBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(MaxResponseBytes), "Maximum response size must be positive.");
        if (MaxMetadataResponseBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(MaxMetadataResponseBytes), "Maximum metadata response size must be positive.");
        if (MaxErrorBodyBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(MaxErrorBodyBytes), "Maximum error body size must be positive.");
        if (RequestTimeout != Timeout.InfiniteTimeSpan && RequestTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(RequestTimeout), "Request timeout must be positive or infinite.");
        if (string.IsNullOrWhiteSpace(UserAgent) || UserAgent.Any(char.IsControl))
            throw new ArgumentException("User-Agent must be a non-empty value without control characters.", nameof(UserAgent));
        if (Proxy is not null && !UseProxy)
            throw new ArgumentException("Cannot specify a custom Proxy when UseProxy is false.", nameof(Proxy));

        var hasCustomCa = !string.IsNullOrWhiteSpace(CaFilePath) || (CustomTrustedRoots is { Count: > 0 });
        if (InsecureSkipTlsVerify && hasCustomCa)
            throw new ArgumentException("InsecureSkipTlsVerify cannot be combined with custom CA certificates.", nameof(InsecureSkipTlsVerify));

        if (ClientCertificate is not null && !string.IsNullOrWhiteSpace(ClientCertificateFilePath))
            throw new ArgumentException("Cannot specify both ClientCertificate and ClientCertificateFilePath.", nameof(ClientCertificate));
        if (!string.IsNullOrWhiteSpace(ClientKeyFilePath) && string.IsNullOrWhiteSpace(ClientCertificateFilePath))
            throw new ArgumentException("ClientKeyFilePath requires ClientCertificateFilePath.", nameof(ClientKeyFilePath));
    }
}
