using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HelmSharp.Registry;

/// <summary>
/// Cancellable OCI Distribution Spec HTTP transport with scoped credential resolution,
/// Bearer/Basic challenge authentication, cross-host redirect credential isolation,
/// TLS/custom CA/mTLS/proxy policy, response byte limits, and redacted error translation.
/// </summary>
public sealed class OciRegistryTransport : IDisposable
{
    private const string ServerAuthenticationOid = "1.3.6.1.5.5.7.3.1";
    private static readonly Regex SafeErrorCodePattern = new(@"\A[A-Za-z0-9_.-]{1,64}\z", RegexOptions.CultureInvariant);

    private readonly HttpClient _httpClient;
    private readonly RegistryCredentialResolver _credentialResolver;
    private readonly OciRegistryTransportOptions _options;
    private bool _disposed;

    /// <summary>Creates a transport using an internally configured <see cref="SocketsHttpHandler"/>.</summary>
    public OciRegistryTransport(
        RegistryCredentialResolver? credentialResolver = null,
        OciRegistryTransportOptions? options = null)
        : this(
            CreateDefaultHandler(ValidateOptions(options ?? new OciRegistryTransportOptions())),
            credentialResolver,
            options,
            disposeHandler: true)
    {
    }

    /// <summary>Creates a transport using a caller-supplied <see cref="HttpMessageHandler"/>.</summary>
    /// <param name="httpMessageHandler">Injected HTTP message handler (for example, from <c>IHttpClientFactory</c> or a fake test handler). Standard handlers must disable automatic redirects (<c>AllowAutoRedirect = false</c>).</param>
    /// <param name="credentialResolver">Optional credential resolver. Defaults to a resolver without an external provider.</param>
    /// <param name="options">Optional transport policy options.</param>
    /// <param name="disposeHandler">Whether disposing this transport also disposes <paramref name="httpMessageHandler"/>.</param>
    public OciRegistryTransport(
        HttpMessageHandler httpMessageHandler,
        RegistryCredentialResolver? credentialResolver = null,
        OciRegistryTransportOptions? options = null,
        bool disposeHandler = false)
    {
        ArgumentNullException.ThrowIfNull(httpMessageHandler);
        ValidateInjectedHandler(httpMessageHandler);
        _options = ValidateOptions(options ?? new OciRegistryTransportOptions());
        _credentialResolver = credentialResolver ?? new RegistryCredentialResolver();
        _httpClient = new HttpClient(httpMessageHandler, disposeHandler)
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    internal bool AllowPlainHttp => _options.AllowPlainHttp;

    internal long MaxResponseBytes => _options.MaxResponseBytes;

    /// <summary>
    /// Sends an OCI registry request, handling supported authentication challenges, safe redirects,
    /// response byte limits, cancellation, and redacted error translation.
    /// </summary>
    public async Task<OciRegistryResponse> SendAsync(
        OciRegistryRequest request,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var maxResponseBytes = request.MaxResponseBytes ?? _options.MaxResponseBytes;
        if (maxResponseBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(request), "Maximum response size must be positive.");

        ValidateAdditionalHeaders(request.AdditionalHeaders);

        var scheme = _options.AllowPlainHttp ? "http" : "https";
        var originUri = new Uri($"{scheme}://{request.Registry}{request.PathAndQuery}", UriKind.Absolute);

        var timeoutCts = CreateRequestTimeoutCts(cancellationToken);
        var effectiveToken = timeoutCts?.Token ?? cancellationToken;
        var transferredTimeoutOwnership = false;

        try
        {
            var (response, finalUri) = await SendWithRedirectsAsync(
                originUri,
                request.Method,
                request.AcceptMediaTypes,
                request.AdditionalHeaders,
                request.ContentFactory,
                authorization: null,
                effectiveToken).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.Unauthorized && IsSameOrigin(finalUri, originUri))
            {
                var challengeHeaderValues = GetWwwAuthenticateValues(response);
                if (challengeHeaderValues.Count > 0)
                {
                    var challengeErrorCode = await TryReadRegistryErrorCodeAsync(response, effectiveToken).ConfigureAwait(false);
                    response.Dispose();

                    var retryAuth = await ResolveChallengeAuthorizationAsync(
                        originUri,
                        request,
                        challengeHeaderValues,
                        effectiveToken).ConfigureAwait(false);

                    if (retryAuth is null)
                    {
                        var message = challengeErrorCode is null
                            ? "OCI registry request failed with HTTP 401."
                            : $"OCI registry request failed with HTTP 401 ({challengeErrorCode}).";
                        throw new OciRegistryException(
                            OciRegistryErrorKind.Unauthorized,
                            message,
                            HttpStatusCode.Unauthorized,
                            challengeErrorCode);
                    }

                    (response, _) = await SendWithRedirectsAsync(
                        originUri,
                        request.Method,
                        request.AcceptMediaTypes,
                        request.AdditionalHeaders,
                        request.ContentFactory,
                        retryAuth,
                        effectiveToken).ConfigureAwait(false);
                }
            }

            if (!response.IsSuccessStatusCode)
            {
                await ThrowTranslatedErrorAsync(response, effectiveToken).ConfigureAwait(false);
            }

            if (request.Method != HttpMethod.Head &&
                response.Content.Headers.ContentLength is { } contentLength &&
                contentLength > maxResponseBytes)
            {
                response.Dispose();
                throw new OciRegistryException(
                    OciRegistryErrorKind.ResponseLimitExceeded,
                    $"OCI registry response exceeded the configured limit of {maxResponseBytes} bytes.",
                    response.StatusCode);
            }

            var rawStream = await response.Content.ReadAsStreamAsync(effectiveToken).ConfigureAwait(false);
            var boundedStream = new BoundedReadStream(
                rawStream,
                maxResponseBytes,
                response.StatusCode,
                effectiveToken,
                cancellationToken,
                hasRequestTimeout: timeoutCts is not null);
            var ociResponse = new OciRegistryResponse(response, boundedStream, timeoutCts);
            transferredTimeoutOwnership = true;
            return ociResponse;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeoutCts is { IsCancellationRequested: true })
        {
            throw new TimeoutException("OCI registry request timed out.");
        }
        finally
        {
            if (!transferredTimeoutOwnership)
                timeoutCts?.Dispose();
        }
    }

    /// <summary>Disposes the underlying HTTP client.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _httpClient.Dispose();
    }

    internal static SocketsHttpHandler CreateDefaultHandler(OciRegistryTransportOptions options)
    {
        options.Validate();

        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = options.UseProxy
        };

        if (options.UseProxy && options.Proxy is not null)
            handler.Proxy = options.Proxy;

        if (options.InsecureSkipTlsVerify)
        {
            handler.SslOptions.RemoteCertificateValidationCallback = static (_, _, _, _) => true;
        }
        else if (!string.IsNullOrWhiteSpace(options.CaFilePath) || options.CustomTrustedRoots is { Count: > 0 })
        {
            var trustedRoots = LoadTrustedRoots(options);
            handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, serverChain, sslPolicyErrors) =>
                ValidateCustomCertificate(certificate, serverChain, sslPolicyErrors, trustedRoots);
        }

        var clientCertificate = LoadClientCertificate(options);
        if (clientCertificate is not null)
        {
            handler.SslOptions.ClientCertificates ??= new X509CertificateCollection();
            handler.SslOptions.ClientCertificates.Add(clientCertificate);
        }

        return handler;
    }

    internal static bool ValidateCustomCertificate(
        X509Certificate? certificate,
        X509Chain? serverChain,
        SslPolicyErrors sslPolicyErrors,
        X509Certificate2Collection trustedRoots)
    {
        if (certificate is null || trustedRoots.Count == 0)
            return false;
        if ((sslPolicyErrors & SslPolicyErrors.RemoteCertificateNameMismatch) != 0)
            return false;
        if ((sslPolicyErrors & SslPolicyErrors.RemoteCertificateNotAvailable) != 0)
            return false;

        using var validationChain = new X509Chain();
        validationChain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        validationChain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        validationChain.ChainPolicy.ApplicationPolicy.Add(new Oid(ServerAuthenticationOid));
        foreach (var trustedRoot in trustedRoots)
            validationChain.ChainPolicy.CustomTrustStore.Add(trustedRoot);

        if (serverChain is not null)
        {
            // Preserve server-provided intermediate certificates without re-adding the leaf at index 0.
            for (var index = 1; index < serverChain.ChainElements.Count; index++)
                validationChain.ChainPolicy.ExtraStore.Add(serverChain.ChainElements[index].Certificate);
        }

        using var serverCertificate = new X509Certificate2(certificate);
        return validationChain.Build(serverCertificate);
    }

    private async Task<AuthenticationHeaderValue?> ResolveChallengeAuthorizationAsync(
        Uri originUri,
        OciRegistryRequest request,
        IReadOnlyList<string> challengeHeaderValues,
        CancellationToken cancellationToken)
    {
        if (!OciAuthenticateChallenge.TryParseAll(challengeHeaderValues, out var challenges))
        {
            throw new OciRegistryException(
                OciRegistryErrorKind.AuthenticationChallengeFailed,
                "OCI registry returned a malformed WWW-Authenticate challenge.",
                HttpStatusCode.Unauthorized);
        }

        var bearer = challenges.FirstOrDefault(c => string.Equals(c.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase));
        if (bearer is not null)
        {
            var realm = bearer.GetParameter("realm");
            if (!TryValidateRealmUri(realm, originUri, out var realmUri))
            {
                throw new OciRegistryException(
                    OciRegistryErrorKind.AuthenticationChallengeFailed,
                    "OCI registry Bearer challenge specified a missing or disallowed realm.",
                    HttpStatusCode.Unauthorized);
            }

            var credential = await _credentialResolver.ResolveAsync(
                request.Registry,
                request.ExplicitCredential,
                _options.HelmRegistryConfigPath,
                cancellationToken).ConfigureAwait(false);

            var token = await AcquireBearerTokenAsync(
                realmUri,
                bearer.GetParameter("service"),
                bearer.GetParameter("scope"),
                credential,
                cancellationToken).ConfigureAwait(false);

            return new AuthenticationHeaderValue("Bearer", token);
        }

        var basic = challenges.FirstOrDefault(c => string.Equals(c.Scheme, "Basic", StringComparison.OrdinalIgnoreCase));
        if (basic is not null)
        {
            var credential = await _credentialResolver.ResolveAsync(
                request.Registry,
                request.ExplicitCredential,
                _options.HelmRegistryConfigPath,
                cancellationToken).ConfigureAwait(false);

            return credential is null ? null : CreateBasicAuthHeader(credential);
        }

        throw new OciRegistryException(
            OciRegistryErrorKind.AuthenticationChallengeFailed,
            "OCI registry requested an unsupported authentication scheme.",
            HttpStatusCode.Unauthorized);
    }

    private async Task<string> AcquireBearerTokenAsync(
        Uri realmUri,
        string? service,
        string? scope,
        RegistryCredential? credential,
        CancellationToken cancellationToken)
    {
        var tokenUri = BuildTokenRequestUri(realmUri, service, scope);
        var tokenAuth = credential is null ? null : CreateBasicAuthHeader(credential);

        var (response, _) = await SendWithRedirectsAsync(
            tokenUri,
            HttpMethod.Get,
            acceptMediaTypes: ["application/json"],
            additionalHeaders: null,
            contentFactory: null,
            authorization: tokenAuth,
            cancellationToken).ConfigureAwait(false);

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                    await ThrowTranslatedErrorAsync(response, cancellationToken).ConfigureAwait(false);

                var errorCode = await TryReadRegistryErrorCodeAsync(response, cancellationToken).ConfigureAwait(false);
                var message = errorCode is null
                    ? $"OCI token endpoint failed with HTTP {(int)response.StatusCode}."
                    : $"OCI token endpoint failed with HTTP {(int)response.StatusCode} ({errorCode}).";
                throw new OciRegistryException(
                    OciRegistryErrorKind.AuthenticationChallengeFailed,
                    message,
                    response.StatusCode,
                    errorCode);
            }

            if (response.Content.Headers.ContentLength is { } contentLength && contentLength > _options.MaxMetadataResponseBytes)
            {
                throw new OciRegistryException(
                    OciRegistryErrorKind.ResponseLimitExceeded,
                    $"OCI token response exceeded the configured limit of {_options.MaxMetadataResponseBytes} bytes.",
                    response.StatusCode);
            }

            byte[] payload;
            await using (var rawStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            using (var boundedStream = new BoundedReadStream(rawStream, _options.MaxMetadataResponseBytes, response.StatusCode))
            using (var buffer = new MemoryStream())
            {
                await boundedStream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
                payload = buffer.ToArray();
            }

            return ParseBearerToken(payload);
        }
    }

    private async Task<(HttpResponseMessage Response, Uri FinalUri)> SendWithRedirectsAsync(
        Uri approvedOriginUri,
        HttpMethod initialMethod,
        IReadOnlyList<string>? acceptMediaTypes,
        IReadOnlyDictionary<string, string>? additionalHeaders,
        Func<HttpContent>? contentFactory,
        AuthenticationHeaderValue? authorization,
        CancellationToken cancellationToken)
    {
        var currentUri = approvedOriginUri;
        var currentMethod = initialMethod;
        var includeContent = contentFactory is not null;

        for (var redirectCount = 0; ; redirectCount++)
        {
            var sameOrigin = IsSameOrigin(currentUri, approvedOriginUri);
            using var httpRequest = new HttpRequestMessage(currentMethod, currentUri);
            httpRequest.Headers.TryAddWithoutValidation("User-Agent", _options.UserAgent);

            if (acceptMediaTypes is not null)
            {
                foreach (var mediaType in acceptMediaTypes)
                    httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(mediaType));
            }

            if (sameOrigin && additionalHeaders is not null)
            {
                foreach (var (name, value) in additionalHeaders)
                    httpRequest.Headers.TryAddWithoutValidation(name, value);
            }

            if (authorization is not null && sameOrigin && currentUri.UserInfo.Length == 0)
            {
                httpRequest.Headers.Authorization = authorization;
            }

            if (includeContent && contentFactory is not null)
            {
                httpRequest.Content = contentFactory();
            }

            var response = await _httpClient.SendAsync(
                httpRequest,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);

            if (!IsRedirectStatus(response.StatusCode))
                return (response, response.RequestMessage?.RequestUri ?? currentUri);

            var statusCode = response.StatusCode;
            var location = response.Headers.Location;
            response.Dispose();

            if (redirectCount >= _options.MaxRedirects)
            {
                throw new OciRegistryException(
                    OciRegistryErrorKind.RedirectFailed,
                    $"OCI registry request exceeded the maximum of {_options.MaxRedirects} redirects.",
                    statusCode);
            }

            if (location is null)
            {
                throw new OciRegistryException(
                    OciRegistryErrorKind.RedirectFailed,
                    "OCI registry redirect response did not include a Location header.",
                    statusCode);
            }

            var nextUri = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
            if (!string.Equals(nextUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(nextUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            {
                throw new OciRegistryException(
                    OciRegistryErrorKind.RedirectFailed,
                    "OCI registry redirect targeted an unsupported URI scheme.",
                    statusCode);
            }

            if (string.Equals(currentUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(nextUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                throw new OciRegistryException(
                    OciRegistryErrorKind.RedirectFailed,
                    "OCI registry redirect attempted to downgrade from HTTPS to plain HTTP.",
                    statusCode);
            }

            if (statusCode == HttpStatusCode.SeeOther ||
                (statusCode is HttpStatusCode.Moved or HttpStatusCode.Found && currentMethod == HttpMethod.Post))
            {
                currentMethod = HttpMethod.Get;
                includeContent = false;
            }

            currentUri = nextUri;
        }
    }

    private async Task ThrowTranslatedErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using (response)
        {
            var statusCode = response.StatusCode;
            var errorCode = await TryReadRegistryErrorCodeAsync(response, cancellationToken).ConfigureAwait(false);
            var retryAfter = statusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable
                ? ParseRetryAfter(response.Headers.RetryAfter)
                : null;

            var kind = statusCode switch
            {
                HttpStatusCode.Unauthorized => OciRegistryErrorKind.Unauthorized,
                HttpStatusCode.Forbidden => OciRegistryErrorKind.Forbidden,
                HttpStatusCode.NotFound => OciRegistryErrorKind.NotFound,
                HttpStatusCode.Conflict => OciRegistryErrorKind.Conflict,
                HttpStatusCode.UnsupportedMediaType => OciRegistryErrorKind.UnsupportedMediaType,
                HttpStatusCode.TooManyRequests => OciRegistryErrorKind.RateLimited,
                >= HttpStatusCode.InternalServerError => OciRegistryErrorKind.ServerError,
                _ => OciRegistryErrorKind.Unknown
            };

            var message = errorCode is null
                ? $"OCI registry request failed with HTTP {(int)statusCode}."
                : $"OCI registry request failed with HTTP {(int)statusCode} ({errorCode}).";

            throw new OciRegistryException(kind, message, statusCode, errorCode, retryAfter);
        }
    }

    private async Task<string?> TryReadRegistryErrorCodeAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            if (response.Content.Headers.ContentLength is { } contentLength && contentLength > _options.MaxErrorBodyBytes)
                return null;

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var chunk = new byte[Math.Min(4096, _options.MaxErrorBodyBytes)];
            var totalRead = 0;

            while (totalRead <= _options.MaxErrorBodyBytes)
            {
                var remaining = _options.MaxErrorBodyBytes - totalRead;
                var toRead = Math.Min(chunk.Length, remaining + 1);
                var read = await stream.ReadAsync(chunk.AsMemory(0, toRead), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                    break;

                totalRead += read;
                if (totalRead > _options.MaxErrorBodyBytes)
                    return null;

                buffer.Write(chunk, 0, read);
            }

            if (buffer.Length == 0)
                return null;

            using var document = JsonDocument.Parse(buffer.ToArray());
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("errors", out var errors) ||
                errors.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            foreach (var entry in errors.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.Object &&
                    entry.TryGetProperty("code", out var codeElement) &&
                    codeElement.ValueKind == JsonValueKind.String)
                {
                    var code = codeElement.GetString();
                    if (!string.IsNullOrEmpty(code) && SafeErrorCodePattern.IsMatch(code))
                        return code;
                }
            }

            return null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static string ParseBearerToken(byte[] payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw InvalidTokenResponse();

            string? token = null;
            if (document.RootElement.TryGetProperty("token", out var tokenElement) &&
                tokenElement.ValueKind == JsonValueKind.String)
            {
                token = tokenElement.GetString();
            }

            if (string.IsNullOrEmpty(token) &&
                document.RootElement.TryGetProperty("access_token", out var accessTokenElement) &&
                accessTokenElement.ValueKind == JsonValueKind.String)
            {
                token = accessTokenElement.GetString();
            }

            if (string.IsNullOrEmpty(token) ||
                token.Any(ch => char.IsControl(ch) || char.IsWhiteSpace(ch)))
            {
                throw InvalidTokenResponse();
            }

            return token;
        }
        catch (OciRegistryException)
        {
            throw;
        }
        catch
        {
            throw InvalidTokenResponse();
        }
    }

    private static OciRegistryException InvalidTokenResponse()
        => new(
            OciRegistryErrorKind.AuthenticationChallengeFailed,
            "OCI token endpoint returned an invalid token response.");

    private bool TryValidateRealmUri(string? realm, Uri originUri, out Uri realmUri)
    {
        realmUri = null!;
        if (string.IsNullOrWhiteSpace(realm) ||
            !Uri.TryCreate(realm, UriKind.Absolute, out var parsed) ||
            parsed.UserInfo.Length != 0 ||
            parsed.Fragment.Length != 0)
        {
            return false;
        }

        if (string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            realmUri = parsed;
            return true;
        }

        if (_options.AllowPlainHttp &&
            string.Equals(originUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            realmUri = parsed;
            return true;
        }

        return false;
    }

    private static Uri BuildTokenRequestUri(Uri realmUri, string? service, string? scope)
    {
        var queryParts = new List<string>();
        var existingQuery = realmUri.Query.TrimStart('?');
        if (!string.IsNullOrEmpty(existingQuery))
            queryParts.Add(existingQuery);
        if (!string.IsNullOrEmpty(service))
            queryParts.Add($"service={Uri.EscapeDataString(service)}");
        if (!string.IsNullOrEmpty(scope))
            queryParts.Add($"scope={Uri.EscapeDataString(scope)}");

        if (queryParts.Count == 0)
            return realmUri;

        var builder = new UriBuilder(realmUri)
        {
            Query = string.Join('&', queryParts)
        };
        return builder.Uri;
    }

    private static AuthenticationHeaderValue CreateBasicAuthHeader(RegistryCredential credential)
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{credential.Username}:{credential.Password}"));
        return new AuthenticationHeaderValue("Basic", encoded);
    }

    private static List<string> GetWwwAuthenticateValues(HttpResponseMessage response)
        => response.Headers.TryGetValues("WWW-Authenticate", out var values) ? [.. values] : [];

    private static TimeSpan? ParseRetryAfter(RetryConditionHeaderValue? retryAfter)
    {
        if (retryAfter is null)
            return null;
        if (retryAfter.Delta is { } delta)
            return delta < TimeSpan.Zero ? TimeSpan.Zero : delta;
        if (retryAfter.Date is { } date)
        {
            var remaining = date - DateTimeOffset.UtcNow;
            return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
        }

        return null;
    }

    private static bool IsRedirectStatus(HttpStatusCode statusCode)
        => statusCode is HttpStatusCode.Moved
            or HttpStatusCode.Found
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;

    private static bool IsSameOrigin(Uri left, Uri right)
        => string.Equals(left.Scheme, right.Scheme, StringComparison.OrdinalIgnoreCase) &&
           string.Equals(left.IdnHost, right.IdnHost, StringComparison.OrdinalIgnoreCase) &&
           left.Port == right.Port;

    private static void ValidateAdditionalHeaders(IReadOnlyDictionary<string, string>? additionalHeaders)
    {
        if (additionalHeaders is null)
            return;

        foreach (var (name, value) in additionalHeaders)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Any(char.IsControl))
                throw new ArgumentException("Additional header name is invalid.", nameof(additionalHeaders));
            if (string.Equals(name, "Authorization", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Authorization headers must be supplied through RegistryCredentialResolver or ExplicitCredential.", nameof(additionalHeaders));
            if (value is null || value.Any(char.IsControl))
                throw new ArgumentException("Additional header value is invalid.", nameof(additionalHeaders));
        }
    }

    private CancellationTokenSource? CreateRequestTimeoutCts(CancellationToken cancellationToken)
    {
        if (_options.RequestTimeout == Timeout.InfiniteTimeSpan)
            return null;

        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_options.RequestTimeout);
        return cts;
    }

    private static OciRegistryTransportOptions ValidateOptions(OciRegistryTransportOptions options)
    {
        options.Validate();
        return options;
    }

    private static X509Certificate2Collection LoadTrustedRoots(OciRegistryTransportOptions options)
    {
        var roots = new X509Certificate2Collection();
        if (options.CustomTrustedRoots is not null)
        {
            foreach (var cert in options.CustomTrustedRoots)
                roots.Add(cert);
        }

        if (!string.IsNullOrWhiteSpace(options.CaFilePath))
        {
            if (IsPemFile(options.CaFilePath))
            {
                roots.ImportFromPemFile(options.CaFilePath);
            }
            else
            {
#pragma warning disable SYSLIB0057 // X509CertificateLoader is not available on all target frameworks.
                roots.Add(new X509Certificate2(options.CaFilePath));
#pragma warning restore SYSLIB0057
            }
        }

        return roots;
    }

    private static X509Certificate2? LoadClientCertificate(OciRegistryTransportOptions options)
    {
        if (options.ClientCertificate is not null)
            return options.ClientCertificate;

        if (string.IsNullOrWhiteSpace(options.ClientCertificateFilePath))
            return null;

        if (!string.IsNullOrWhiteSpace(options.ClientKeyFilePath))
            return X509Certificate2.CreateFromPemFile(options.ClientCertificateFilePath, options.ClientKeyFilePath);

#pragma warning disable SYSLIB0057 // X509CertificateLoader is not available on all target frameworks.
        return IsPemFile(options.ClientCertificateFilePath)
            ? X509Certificate2.CreateFromPemFile(options.ClientCertificateFilePath)
            : new X509Certificate2(options.ClientCertificateFilePath);
#pragma warning restore SYSLIB0057
    }

    private static bool IsPemFile(string path)
    {
        var content = File.ReadAllText(path);
        return content.Contains("-----BEGIN ", StringComparison.Ordinal);
    }

    private static void ValidateInjectedHandler(HttpMessageHandler httpMessageHandler)
    {
        var visited = new HashSet<HttpMessageHandler>(ReferenceEqualityComparer.Instance);
        HttpMessageHandler? current = httpMessageHandler;
        while (current is not null && visited.Add(current))
        {
            if (current is SocketsHttpHandler { AllowAutoRedirect: true } or HttpClientHandler { AllowAutoRedirect: true })
            {
                throw new ArgumentException(
                    "Injected HTTP handlers must disable automatic redirects (AllowAutoRedirect = false) so cross-host redirect credential isolation is enforced.",
                    nameof(httpMessageHandler));
            }

            current = current is DelegatingHandler delegating ? delegating.InnerHandler : null;
        }
    }

    private sealed class BoundedReadStream : Stream
    {
        private readonly Stream _inner;
        private readonly long _maxBytes;
        private readonly HttpStatusCode _statusCode;
        private readonly CancellationToken _requestToken;
        private readonly CancellationToken _callerToken;
        private readonly bool _hasRequestTimeout;
        private long _totalRead;

        internal BoundedReadStream(
            Stream inner,
            long maxBytes,
            HttpStatusCode statusCode,
            CancellationToken requestToken = default,
            CancellationToken callerToken = default,
            bool hasRequestTimeout = false)
        {
            _inner = inner;
            _maxBytes = maxBytes;
            _statusCode = statusCode;
            _requestToken = requestToken;
            _callerToken = callerToken;
            _hasRequestTimeout = hasRequestTimeout;
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => _totalRead;
            set => throw new NotSupportedException();
        }

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_requestToken.CanBeCanceled)
                return ReadAsync(buffer.AsMemory(offset, count), CancellationToken.None).AsTask().GetAwaiter().GetResult();

            var read = _inner.Read(buffer, offset, count);
            AccountRead(read);
            return read;
        }

        public override int Read(Span<byte> buffer)
        {
            if (!_requestToken.CanBeCanceled)
            {
                var read = _inner.Read(buffer);
                AccountRead(read);
                return read;
            }

            if (buffer.IsEmpty)
            {
                ThrowIfTimedOutOrCanceled(default);
                return 0;
            }

            var rented = System.Buffers.ArrayPool<byte>.Shared.Rent(buffer.Length);
            try
            {
                var read = ReadAsync(rented.AsMemory(0, buffer.Length), CancellationToken.None).AsTask().GetAwaiter().GetResult();
                rented.AsSpan(0, read).CopyTo(buffer);
                return read;
            }
            finally
            {
                System.Buffers.ArrayPool<byte>.Shared.Return(rented);
            }
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            ThrowIfTimedOutOrCanceled(cancellationToken);

            if (!_requestToken.CanBeCanceled)
            {
                var readWithoutRequestToken = await _inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                AccountRead(readWithoutRequestToken);
                return readWithoutRequestToken;
            }

            using var linkedCts = cancellationToken.CanBeCanceled
                ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _requestToken)
                : null;
            var effectiveToken = linkedCts?.Token ?? _requestToken;

            try
            {
                var read = await _inner.ReadAsync(buffer, effectiveToken).ConfigureAwait(false);
                AccountRead(read);
                return read;
            }
            catch (OperationCanceledException) when (IsRequestTimeout(cancellationToken))
            {
                throw new TimeoutException("OCI registry request timed out.");
            }
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _inner.Dispose();
            base.Dispose(disposing);
        }

        public override ValueTask DisposeAsync() => _inner.DisposeAsync();

        private void ThrowIfTimedOutOrCanceled(CancellationToken readToken)
        {
            readToken.ThrowIfCancellationRequested();
            _callerToken.ThrowIfCancellationRequested();
            if (IsRequestTimeout(readToken))
                throw new TimeoutException("OCI registry request timed out.");
        }

        private bool IsRequestTimeout(CancellationToken readToken)
            => _hasRequestTimeout &&
               _requestToken.IsCancellationRequested &&
               !readToken.IsCancellationRequested &&
               !_callerToken.IsCancellationRequested;

        private void AccountRead(int read)
        {
            _totalRead += read;
            if (_totalRead > _maxBytes)
            {
                throw new OciRegistryException(
                    OciRegistryErrorKind.ResponseLimitExceeded,
                    $"OCI registry response exceeded the configured limit of {_maxBytes} bytes.",
                    _statusCode);
            }
        }
    }
}
