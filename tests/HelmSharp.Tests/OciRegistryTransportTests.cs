using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using HelmSharp.Registry;

namespace HelmSharp.Tests;

/// <summary>Verifies OCI registry HTTP transport authentication, redirect scoping, error translation, limits, cancellation, and TLS/proxy policy.</summary>
public sealed class OciRegistryTransportTests
{
    private const string SentinelSecret = "super-secret-registry-password-987654";
    private const string SentinelToken = "secret-bearer-token-abcdef123456";

    [Fact]
    public async Task SendAsync_BearerChallenge_AcquiresTokenWithScopedCredentialsAndRetries()
    {
        var requests = new List<CapturedRequest>();
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            requests.Add(CapturedRequest.From(req));
            if (req.RequestUri!.Host == "registry.example" && req.Headers.Authorization is null)
            {
                var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
                challenge.Headers.TryAddWithoutValidation(
                    "WWW-Authenticate",
                    "Bearer realm=\"https://auth.example/token\",service=\"registry.example\",scope=\"repository:org/chart:pull\"");
                return Task.FromResult(challenge);
            }

            if (req.RequestUri.Host == "auth.example")
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, $"{{\"token\":\"{SentinelToken}\"}}"));
            }

            var ok = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent("manifest-body"u8.ToArray())
            };
            ok.Content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.oci.image.manifest.v1+json");
            ok.Headers.TryAddWithoutValidation("Docker-Content-Digest", "sha256:" + new string('a', 64));
            ok.Headers.TryAddWithoutValidation("Link", "</v2/org/chart/tags/list?n=10&last=1.0.0>; rel=\"next\"");
            return Task.FromResult(ok);
        });

        var store = new InMemoryRegistryCredentialStore();
        await store.SetAsync("registry.example", new RegistryCredential("alice", SentinelSecret));
        using var transport = new OciRegistryTransport(handler, new RegistryCredentialResolver(store, _ => null));

        var request = new OciRegistryRequest(HttpMethod.Get, "REGISTRY.EXAMPLE", "/v2/org/chart/manifests/1.0.0")
        {
            AcceptMediaTypes = ["application/vnd.oci.image.manifest.v1+json"]
        };

        using var response = await transport.SendAsync(request);
        var body = Encoding.UTF8.GetString(await response.ReadContentAsBytesAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("manifest-body", body);
        Assert.Equal("application/vnd.oci.image.manifest.v1+json", response.ContentType);
        Assert.Equal("sha256:" + new string('a', 64), response.Digest);
        Assert.Equal("</v2/org/chart/tags/list?n=10&last=1.0.0>; rel=\"next\"", response.Link);

        Assert.Equal(3, requests.Count);
        Assert.Null(requests[0].AuthorizationScheme);
        Assert.Equal("https://registry.example/v2/org/chart/manifests/1.0.0", requests[0].Uri);

        Assert.Equal("Basic", requests[1].AuthorizationScheme);
        Assert.Equal(
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"alice:{SentinelSecret}")),
            requests[1].AuthorizationParameter);
        Assert.Contains("service=registry.example", requests[1].Uri);
        Assert.Contains("scope=repository%3Aorg%2Fchart%3Apull", requests[1].Uri);

        Assert.Equal("Bearer", requests[2].AuthorizationScheme);
        Assert.Equal(SentinelToken, requests[2].AuthorizationParameter);
    }

    [Fact]
    public async Task SendAsync_BearerChallenge_SupportsAnonymousTokenAndAccessTokenField()
    {
        var requests = new List<CapturedRequest>();
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            requests.Add(CapturedRequest.From(req));
            if (req.RequestUri!.AbsolutePath == "/token")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, "{\"access_token\":\"anon-token-123\"}"));

            if (req.RequestUri.Host == "ghcr.io" && req.Headers.Authorization is null)
            {
                var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
                challenge.Headers.TryAddWithoutValidation(
                    "WWW-Authenticate",
                    "Bearer realm=\"https://ghcr.io/token\",service=\"ghcr.io\",scope=\"repository:org/public:pull\"");
                return Task.FromResult(challenge);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent("ok"u8.ToArray())
            });
        });

        using var transport = new OciRegistryTransport(handler, new RegistryCredentialResolver(null, _ => null));
        using var response = await transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "ghcr.io", "/v2/org/public/manifests/1.0.0"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, requests.Count);
        Assert.Null(requests[1].AuthorizationScheme);
        Assert.Equal("Bearer", requests[2].AuthorizationScheme);
        Assert.Equal("anon-token-123", requests[2].AuthorizationParameter);
    }

    [Fact]
    public async Task SendAsync_BasicChallenge_AuthenticatesAndRedactsRepeatedUnauthorized()
    {
        var requests = new List<CapturedRequest>();
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            requests.Add(CapturedRequest.From(req));
            var response = JsonResponse(
                HttpStatusCode.Unauthorized,
                $"{{\"errors\":[{{\"code\":\"UNAUTHORIZED\",\"message\":\"bad password {SentinelSecret}\"}}]}}");
            response.Headers.TryAddWithoutValidation("WWW-Authenticate", "Basic realm=\"Private Registry\"");
            return Task.FromResult(response);
        });

        using var transport = new OciRegistryTransport(handler, new RegistryCredentialResolver(null, _ => null));
        var request = new OciRegistryRequest(HttpMethod.Get, "registry.example:5000", "/v2/")
        {
            ExplicitCredential = new RegistryCredential("bob", SentinelSecret)
        };

        var error = await Assert.ThrowsAsync<OciRegistryException>(() => transport.SendAsync(request));

        Assert.Equal(OciRegistryErrorKind.Unauthorized, error.Kind);
        Assert.Equal(HttpStatusCode.Unauthorized, error.StatusCode);
        Assert.Equal("UNAUTHORIZED", error.RegistryErrorCode);
        Assert.Equal(2, requests.Count); // Initial + 1 retry, never loops infinitely.
        Assert.Null(requests[0].AuthorizationScheme);
        Assert.Equal("Basic", requests[1].AuthorizationScheme);
        AssertDoesNotContainSecrets(error, SentinelSecret, requests[1].AuthorizationParameter!);
    }

    [Fact]
    public async Task SendAsync_TranslatesForbiddenNotFoundRateLimitAndServerErrors()
    {
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("/forbidden", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse(
                    HttpStatusCode.Forbidden,
                    $"{{\"errors\":[{{\"code\":\"DENIED\",\"message\":\"secret {SentinelSecret}\"}}]}}"));
            }

            if (req.RequestUri.AbsolutePath.EndsWith("/missing", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse(
                    HttpStatusCode.NotFound,
                    "{\"errors\":[{\"code\":\"MANIFEST_UNKNOWN\",\"message\":\"not found\"}]}"));
            }

            if (req.RequestUri.AbsolutePath.EndsWith("/ratelimit", StringComparison.Ordinal))
            {
                var limited = JsonResponse(
                    HttpStatusCode.TooManyRequests,
                    "{\"errors\":[{\"code\":\"TOOMANYREQUESTS\",\"message\":\"slow down\"}]}");
                limited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(42));
                return Task.FromResult(limited);
            }

            var serverError = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            serverError.Headers.RetryAfter = new RetryConditionHeaderValue(DateTimeOffset.UtcNow.AddSeconds(30));
            return Task.FromResult(serverError);
        });

        using var transport = new OciRegistryTransport(handler, new RegistryCredentialResolver(null, _ => null));

        var forbidden = await Assert.ThrowsAsync<OciRegistryException>(
            () => transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/forbidden")));
        Assert.Equal(OciRegistryErrorKind.Forbidden, forbidden.Kind);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal("DENIED", forbidden.RegistryErrorCode);
        AssertDoesNotContainSecrets(forbidden, SentinelSecret);

        var notFound = await Assert.ThrowsAsync<OciRegistryException>(
            () => transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/missing")));
        Assert.Equal(OciRegistryErrorKind.NotFound, notFound.Kind);
        Assert.Equal("MANIFEST_UNKNOWN", notFound.RegistryErrorCode);

        var rateLimited = await Assert.ThrowsAsync<OciRegistryException>(
            () => transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/ratelimit")));
        Assert.Equal(OciRegistryErrorKind.RateLimited, rateLimited.Kind);
        Assert.Equal(HttpStatusCode.TooManyRequests, rateLimited.StatusCode);
        Assert.Equal("TOOMANYREQUESTS", rateLimited.RegistryErrorCode);
        Assert.Equal(TimeSpan.FromSeconds(42), rateLimited.RetryAfter);

        var unavailable = await Assert.ThrowsAsync<OciRegistryException>(
            () => transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/unavailable")));
        Assert.Equal(OciRegistryErrorKind.ServerError, unavailable.Kind);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.NotNull(unavailable.RetryAfter);
        Assert.True(unavailable.RetryAfter > TimeSpan.Zero);
    }

    [Theory]
    [InlineData("Digest realm=\"Registry\", nonce=\"abc\"")]
    [InlineData("Negotiate")]
    [InlineData("Bearer service=\"registry.example\"")]
    [InlineData("Bearer realm=\"http://auth.example/token\",service=\"registry.example\"")]
    [InlineData("Bearer realm=\"ftp://auth.example/token\"")]
    [InlineData("Bearer realm=\"https://user:pass@auth.example/token\"")]
    [InlineData("Bearer realm=\"unclosed")]
    [InlineData("Bearer realm=\"https://auth.example/token\",realm=\"https://evil.example/token\"")]
    public async Task SendAsync_RejectsUnsupportedOrMalformedChallenges(string challengeHeader)
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Unauthorized);
            response.Headers.TryAddWithoutValidation("WWW-Authenticate", challengeHeader);
            return Task.FromResult(response);
        });

        using var transport = new OciRegistryTransport(handler, new RegistryCredentialResolver(null, _ => null));
        var error = await Assert.ThrowsAsync<OciRegistryException>(
            () => transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/")));

        Assert.Equal(OciRegistryErrorKind.AuthenticationChallengeFailed, error.Kind);
        Assert.Equal(HttpStatusCode.Unauthorized, error.StatusCode);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "{\"error\":\"invalid_scope\"}", OciRegistryErrorKind.AuthenticationChallengeFailed)]
    [InlineData(HttpStatusCode.Unauthorized, "{\"errors\":[{\"code\":\"UNAUTHORIZED\"}]}", OciRegistryErrorKind.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, "{\"errors\":[{\"code\":\"DENIED\"}]}", OciRegistryErrorKind.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests, "{}", OciRegistryErrorKind.RateLimited)]
    [InlineData(HttpStatusCode.OK, "{}", OciRegistryErrorKind.AuthenticationChallengeFailed)]
    [InlineData(HttpStatusCode.OK, "{\"token\":\"bad token with space\"}", OciRegistryErrorKind.AuthenticationChallengeFailed)]
    [InlineData(HttpStatusCode.OK, "not-json", OciRegistryErrorKind.AuthenticationChallengeFailed)]
    public async Task SendAsync_TranslatesTokenEndpointFailuresWithoutLeakingCredentials(
        HttpStatusCode tokenStatus,
        string tokenBody,
        OciRegistryErrorKind expectedKind)
    {
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.Host == "registry.example")
            {
                var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
                challenge.Headers.TryAddWithoutValidation(
                    "WWW-Authenticate",
                    "Bearer realm=\"https://auth.example/token\",service=\"registry.example\"");
                return Task.FromResult(challenge);
            }

            var tokenResponse = JsonResponse(tokenStatus, tokenBody);
            if (tokenStatus == HttpStatusCode.TooManyRequests)
                tokenResponse.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(15));
            return Task.FromResult(tokenResponse);
        });

        using var transport = new OciRegistryTransport(handler, new RegistryCredentialResolver(null, _ => null));
        var request = new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/")
        {
            ExplicitCredential = new RegistryCredential("alice", SentinelSecret)
        };

        var error = await Assert.ThrowsAsync<OciRegistryException>(() => transport.SendAsync(request));

        Assert.Equal(expectedKind, error.Kind);
        AssertDoesNotContainSecrets(error, SentinelSecret);
        if (tokenStatus == HttpStatusCode.TooManyRequests)
            Assert.Equal(TimeSpan.FromSeconds(15), error.RetryAfter);
    }

    [Fact]
    public async Task SendAsync_CrossHostAndCrossPortRedirects_NeverForwardCredentials()
    {
        var requests = new List<CapturedRequest>();
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            requests.Add(CapturedRequest.From(req));

            if (req.RequestUri!.Host == "registry.example" && req.RequestUri.Port == 443)
            {
                if (req.Headers.Authorization is null)
                {
                    var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
                    challenge.Headers.TryAddWithoutValidation(
                        "WWW-Authenticate",
                        "Bearer realm=\"https://auth.example/token\",service=\"registry.example\"");
                    return Task.FromResult(challenge);
                }

                if (req.RequestUri.AbsolutePath == "/v2/org/chart/blobs/sha256:1")
                {
                    var sameOriginRedirect = new HttpResponseMessage(HttpStatusCode.TemporaryRedirect);
                    sameOriginRedirect.Headers.Location = new Uri("/v2/org/chart/blobs/sha256:1-step2", UriKind.Relative);
                    return Task.FromResult(sameOriginRedirect);
                }

                if (req.RequestUri.AbsolutePath == "/v2/org/chart/blobs/sha256:1-step2")
                {
                    var crossHostRedirect = new HttpResponseMessage(HttpStatusCode.TemporaryRedirect);
                    crossHostRedirect.Headers.Location = new Uri("https://cdn.storage.example/blob?sig=abc");
                    return Task.FromResult(crossHostRedirect);
                }

                if (req.RequestUri.AbsolutePath == "/v2/org/chart/blobs/cross-port")
                {
                    var crossPortRedirect = new HttpResponseMessage(HttpStatusCode.TemporaryRedirect);
                    crossPortRedirect.Headers.Location = new Uri("https://registry.example:5000/blob");
                    return Task.FromResult(crossPortRedirect);
                }
            }

            if (req.RequestUri.Host == "auth.example")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, $"{{\"token\":\"{SentinelToken}\"}}"));

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent("blob-bytes"u8.ToArray())
            });
        });

        using var transport = new OciRegistryTransport(handler, new RegistryCredentialResolver(null, _ => null));

        // 1. Same-origin redirect keeps Bearer token; subsequent cross-host redirect strips it.
        using (var response = await transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/org/chart/blobs/sha256:1")
        {
            ExplicitCredential = new RegistryCredential("alice", SentinelSecret),
            AdditionalHeaders = new Dictionary<string, string> { ["X-Custom-Registry-Header"] = "only-origin" }
        }))
        {
            Assert.Equal("blob-bytes", Encoding.UTF8.GetString(await response.ReadContentAsBytesAsync()));
        }

        // Request 0: unchallenged, 1: token, 2: step1 (Bearer), 3: step2 same origin (Bearer), 4: cdn.storage.example (NO auth, NO custom header)
        Assert.Equal(5, requests.Count);
        Assert.Equal("Bearer", requests[2].AuthorizationScheme);
        Assert.Equal("Bearer", requests[3].AuthorizationScheme);
        Assert.True(requests[3].HasHeader("X-Custom-Registry-Header"));
        Assert.Equal("https://cdn.storage.example/blob?sig=abc", requests[4].Uri);
        Assert.Null(requests[4].AuthorizationScheme);
        Assert.False(requests[4].HasHeader("X-Custom-Registry-Header"));

        // 2. Same host on a different port strips Bearer token.
        requests.Clear();
        using (var response = await transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/org/chart/blobs/cross-port")
        {
            ExplicitCredential = new RegistryCredential("alice", SentinelSecret)
        }))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var crossPortRequest = Assert.Single(requests, r => r.Uri == "https://registry.example:5000/blob");
        Assert.Null(crossPortRequest.AuthorizationScheme);
    }

    [Fact]
    public async Task SendAsync_TokenEndpointCrossHostRedirect_NeverForwardsBasicCredentials()
    {
        var requests = new List<CapturedRequest>();
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            requests.Add(CapturedRequest.From(req));
            if (req.RequestUri!.Host == "registry.example" && req.Headers.Authorization is null)
            {
                var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
                challenge.Headers.TryAddWithoutValidation("WWW-Authenticate", "Bearer realm=\"https://auth.example/token\"");
                return Task.FromResult(challenge);
            }

            if (req.RequestUri.Host == "auth.example")
            {
                var redirect = new HttpResponseMessage(HttpStatusCode.Found);
                redirect.Headers.Location = new Uri("https://external-idp.example/token");
                return Task.FromResult(redirect);
            }

            if (req.RequestUri.Host == "external-idp.example")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, $"{{\"token\":\"{SentinelToken}\"}}"));

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        using var transport = new OciRegistryTransport(handler, new RegistryCredentialResolver(null, _ => null));
        using var response = await transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/")
        {
            ExplicitCredential = new RegistryCredential("alice", SentinelSecret)
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var authRequest = Assert.Single(requests, r => r.Uri.StartsWith("https://auth.example/token", StringComparison.Ordinal));
        var externalRequest = Assert.Single(requests, r => r.Uri == "https://external-idp.example/token");
        Assert.Equal("Basic", authRequest.AuthorizationScheme);
        Assert.Null(externalRequest.AuthorizationScheme);
    }

    [Fact]
    public async Task SendAsync_CrossHostRedirectReturning401_NeverAuthenticatesForeignHost()
    {
        var requests = new List<CapturedRequest>();
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            requests.Add(CapturedRequest.From(req));
            if (req.RequestUri!.Host == "registry.example")
            {
                var redirect = new HttpResponseMessage(HttpStatusCode.TemporaryRedirect);
                redirect.Headers.Location = new Uri("https://untrusted.example/blob");
                return Task.FromResult(redirect);
            }

            var foreignChallenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
            foreignChallenge.Headers.TryAddWithoutValidation("WWW-Authenticate", "Basic realm=\"Evil\"");
            return Task.FromResult(foreignChallenge);
        });

        using var transport = new OciRegistryTransport(handler, new RegistryCredentialResolver(null, _ => null));
        var error = await Assert.ThrowsAsync<OciRegistryException>(() => transport.SendAsync(
            new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/org/chart/blobs/sha256:1")
            {
                ExplicitCredential = new RegistryCredential("alice", SentinelSecret)
            }));

        Assert.Equal(OciRegistryErrorKind.Unauthorized, error.Kind);
        Assert.Equal(2, requests.Count);
        Assert.All(requests, r => Assert.Null(r.AuthorizationScheme));
    }

    [Fact]
    public async Task SendAsync_RejectsHttpsDowngradeAndExcessiveRedirects()
    {
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.AbsolutePath == "/v2/downgrade")
            {
                var downgrade = new HttpResponseMessage(HttpStatusCode.Found);
                downgrade.Headers.Location = new Uri("http://registry.example/v2/plain");
                return Task.FromResult(downgrade);
            }

            var loop = new HttpResponseMessage(HttpStatusCode.Found);
            loop.Headers.Location = new Uri("/v2/loop", UriKind.Relative);
            return Task.FromResult(loop);
        });

        using var transport = new OciRegistryTransport(
            handler,
            new RegistryCredentialResolver(null, _ => null),
            new OciRegistryTransportOptions { MaxRedirects = 2 });

        var downgradeError = await Assert.ThrowsAsync<OciRegistryException>(
            () => transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/downgrade")));
        Assert.Equal(OciRegistryErrorKind.RedirectFailed, downgradeError.Kind);

        var loopError = await Assert.ThrowsAsync<OciRegistryException>(
            () => transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/loop")));
        Assert.Equal(OciRegistryErrorKind.RedirectFailed, loopError.Kind);
    }

    [Fact]
    public async Task SendAsync_EnforcesResponseLimitsForKnownLengthChunkedAndTokenBodies()
    {
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.AbsolutePath == "/v2/known-oversized")
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(new byte[32])
                });
            }

            if (req.RequestUri.AbsolutePath == "/v2/chunked-oversized")
            {
                // Non-seekable StreamContent omits Content-Length, simulating chunked transfer encoding.
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new NonSeekableStream(new MemoryStream(new byte[32])))
                });
            }

            if (req.RequestUri.Host == "registry.example")
            {
                var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
                challenge.Headers.TryAddWithoutValidation("WWW-Authenticate", "Bearer realm=\"https://auth.example/token\"");
                return Task.FromResult(challenge);
            }

            var oversizedToken = "{\"token\":\"" + new string('x', 128) + "\"}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new NonSeekableStream(new MemoryStream(Encoding.UTF8.GetBytes(oversizedToken))))
            });
        });

        using var transport = new OciRegistryTransport(
            handler,
            new RegistryCredentialResolver(null, _ => null),
            new OciRegistryTransportOptions
            {
                MaxResponseBytes = 16,
                MaxMetadataResponseBytes = 32
            });

        var knownError = await Assert.ThrowsAsync<OciRegistryException>(
            () => transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/known-oversized")));
        Assert.Equal(OciRegistryErrorKind.ResponseLimitExceeded, knownError.Kind);

        using var chunkedResponse = await transport.SendAsync(
            new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/chunked-oversized"));
        var chunkedError = await Assert.ThrowsAsync<OciRegistryException>(
            () => chunkedResponse.ReadContentAsBytesAsync());
        Assert.Equal(OciRegistryErrorKind.ResponseLimitExceeded, chunkedError.Kind);

        var tokenError = await Assert.ThrowsAsync<OciRegistryException>(
            () => transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/token-oversized")));
        Assert.Equal(OciRegistryErrorKind.ResponseLimitExceeded, tokenError.Kind);
    }

    [Fact]
    public async Task SendAsync_HonorsCallerCancellationAndRequestTimeout()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new FakeHttpMessageHandler(async (_, ct) =>
        {
            var pending = Task.Delay(TimeSpan.FromSeconds(10), ct);
            started.TrySetResult();
            await pending;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var resolver = new RegistryCredentialResolver(null, _ => null);
        using var transport = new OciRegistryTransport(handler, resolver);
        var request = new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/");

        // A pre-canceled token must fail before entering the handler.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => transport.SendAsync(request, new CancellationToken(canceled: true)));
        Assert.False(started.Task.IsCompleted);

        // Cancel only once the handler is waiting. Do not race two short timers on a busy runner.
        using var caller = new CancellationTokenSource();
        var inFlight = transport.SendAsync(request, caller.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        caller.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => inFlight);

        // Exercise the short request timeout independently, without caller cancellation.
        using var timed = new OciRegistryTransport(handler, resolver,
            new OciRegistryTransportOptions { RequestTimeout = TimeSpan.FromMilliseconds(50) });
        await Assert.ThrowsAsync<TimeoutException>(() => timed.SendAsync(request));
    }

    [Fact]
    public void CreateDefaultHandler_ConfiguresProxyTlsCustomCaAndDisablesAutoRedirect()
    {
        using var trustedRoot = CreateSelfSignedCa("CN=HelmSharp Test Root");
        using var untrustedRoot = CreateSelfSignedCa("CN=HelmSharp Untrusted Root");
        using var leaf = CreateSignedLeaf("CN=registry.example", trustedRoot);

        var proxy = new WebProxy("http://proxy.internal:8080");
        using var handler = OciRegistryTransport.CreateDefaultHandler(new OciRegistryTransportOptions
        {
            UseProxy = true,
            Proxy = proxy,
            CustomTrustedRoots = new X509Certificate2Collection(trustedRoot)
        });

        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseCookies);
        Assert.True(handler.UseProxy);
        Assert.Same(proxy, handler.Proxy);
        Assert.NotNull(handler.SslOptions.RemoteCertificateValidationCallback);

        Assert.True(OciRegistryTransport.ValidateCustomCertificate(
            leaf,
            serverChain: null,
            SslPolicyErrors.RemoteCertificateChainErrors,
            new X509Certificate2Collection(trustedRoot)));

        Assert.False(OciRegistryTransport.ValidateCustomCertificate(
            leaf,
            serverChain: null,
            SslPolicyErrors.RemoteCertificateChainErrors,
            new X509Certificate2Collection(untrustedRoot)));

        Assert.False(OciRegistryTransport.ValidateCustomCertificate(
            leaf,
            serverChain: null,
            SslPolicyErrors.RemoteCertificateNameMismatch,
            new X509Certificate2Collection(trustedRoot)));
    }

    [Fact]
    public void OptionsAndRequestValidation_RejectsUnsafeOrConflictingConfigurations()
    {
        Assert.Throws<ArgumentException>(() => OciRegistryTransport.CreateDefaultHandler(new OciRegistryTransportOptions
        {
            InsecureSkipTlsVerify = true,
            CaFilePath = "/tmp/ca.pem"
        }));

        Assert.Throws<ArgumentException>(() => OciRegistryTransport.CreateDefaultHandler(new OciRegistryTransportOptions
        {
            UseProxy = false,
            Proxy = new WebProxy("http://proxy.internal:8080")
        }));

        Assert.Throws<ArgumentException>(() => OciRegistryTransport.CreateDefaultHandler(new OciRegistryTransportOptions
        {
            ClientKeyFilePath = "/tmp/client.key"
        }));

        Assert.Throws<ArgumentException>(() => new OciRegistryRequest(HttpMethod.Get, "https://registry.example", "/v2/"));
        Assert.Throws<ArgumentException>(() => new OciRegistryRequest(HttpMethod.Get, "registry.example", "//evil.example/v2/"));
        Assert.Throws<ArgumentException>(() => new OciRegistryRequest(HttpMethod.Get, "registry.example", "v2/no-leading-slash"));
    }

    [Fact]
    public async Task SendAsync_RejectsAuthorizationInAdditionalHeaders()
    {
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        using var transport = new OciRegistryTransport(handler);

        var request = new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/")
        {
            AdditionalHeaders = new Dictionary<string, string>
            {
                ["Authorization"] = "Bearer smuggled-token"
            }
        };

        await Assert.ThrowsAsync<ArgumentException>(() => transport.SendAsync(request));
    }

    [Fact]
    public async Task SendAsync_AllowPlainHttp_UsesHttpSchemeAndAllowsHttpRealm()
    {
        var requests = new List<CapturedRequest>();
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            requests.Add(CapturedRequest.From(req));
            if (req.RequestUri!.AbsolutePath == "/v2/" && req.Headers.Authorization is null)
            {
                var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
                challenge.Headers.TryAddWithoutValidation("WWW-Authenticate", "Bearer realm=\"http://localhost:5001/token\"");
                return Task.FromResult(challenge);
            }

            if (req.RequestUri.AbsolutePath == "/token")
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, "{\"token\":\"local-dev-token\"}"));

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        using var transport = new OciRegistryTransport(
            handler,
            new RegistryCredentialResolver(null, _ => null),
            new OciRegistryTransportOptions { AllowPlainHttp = true });

        using var response = await transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "localhost:5000", "/v2/"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("http://localhost:5000/v2/", requests[0].Uri);
        Assert.Equal("http://localhost:5001/token", requests[1].Uri);
        Assert.Equal("Bearer", requests[2].AuthorizationScheme);
    }

    [Fact]
    public void Constructor_RejectsInjectedHandlersWithAutoRedirectEnabled()
    {
        using var defaultHttpHandler = new HttpClientHandler();
        Assert.Throws<ArgumentException>(() => new OciRegistryTransport(defaultHttpHandler));

        using var defaultSocketsHandler = new SocketsHttpHandler();
        Assert.Throws<ArgumentException>(() => new OciRegistryTransport(defaultSocketsHandler));

        using var wrappedHandler = new PassThroughDelegatingHandler(new SocketsHttpHandler { AllowAutoRedirect = true });
        Assert.Throws<ArgumentException>(() => new OciRegistryTransport(wrappedHandler));

        using var manualRedirectHandler = new PassThroughDelegatingHandler(new SocketsHttpHandler { AllowAutoRedirect = false });
        using var transport = new OciRegistryTransport(manualRedirectHandler);
        Assert.NotNull(transport);
    }

    [Fact]
    public void ValidateCustomCertificate_RequiresServerAuthenticationUsageWhenEkuIsRestricted()
    {
        using var trustedRoot = CreateSelfSignedCa("CN=HelmSharp EKU Test Root");
        using var serverLeaf = CreateSignedLeaf("CN=registry.example", trustedRoot, "1.3.6.1.5.5.7.3.1");
        using var clientOnlyLeaf = CreateSignedLeaf("CN=registry.example", trustedRoot, "1.3.6.1.5.5.7.3.2");
        using var codeSigningLeaf = CreateSignedLeaf("CN=registry.example", trustedRoot, "1.3.6.1.5.5.7.3.3");

        var roots = new X509Certificate2Collection(trustedRoot);

        Assert.True(OciRegistryTransport.ValidateCustomCertificate(
            serverLeaf,
            serverChain: null,
            SslPolicyErrors.RemoteCertificateChainErrors,
            roots));

        Assert.False(OciRegistryTransport.ValidateCustomCertificate(
            clientOnlyLeaf,
            serverChain: null,
            SslPolicyErrors.RemoteCertificateChainErrors,
            roots));

        Assert.False(OciRegistryTransport.ValidateCustomCertificate(
            codeSigningLeaf,
            serverChain: null,
            SslPolicyErrors.RemoteCertificateChainErrors,
            roots));
    }

    [Fact]
    public async Task SendAsync_EnforcesRequestTimeoutAndCallerCancellationWhileStreamingBody()
    {
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new StallingStream())
        }));

        using var transport = new OciRegistryTransport(
            handler,
            new RegistryCredentialResolver(null, _ => null),
            new OciRegistryTransportOptions { RequestTimeout = TimeSpan.FromMilliseconds(60) });

        // 1. Headers arrive immediately, then body stalls past RequestTimeout -> TimeoutException.
        using (var response = await transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/stalled")))
        {
            await Assert.ThrowsAsync<TimeoutException>(() => response.ReadContentAsBytesAsync());
        }

        // 2. Caller cancels body read before RequestTimeout -> OperationCanceledException.
        using (var response = await transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/stalled")))
        using (var readCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(15)))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => response.ReadContentAsBytesAsync(readCts.Token));
        }
    }

    [Fact]
    public async Task SendAsync_InfiniteTimeout_PreservesSendCallerCancellationDuringBodyRead()
    {
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new StallingStream())
        }));

        using var transport = new OciRegistryTransport(
            handler,
            new RegistryCredentialResolver(null, _ => null),
            new OciRegistryTransportOptions { RequestTimeout = Timeout.InfiniteTimeSpan });

        using var sendCts = new CancellationTokenSource();
        using var response = await transport.SendAsync(
            new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/stalled"),
            sendCts.Token);

        sendCts.CancelAfter(TimeSpan.FromMilliseconds(20));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => response.ReadContentAsBytesAsync());
    }

    [Fact]
    public async Task SendAsync_SynchronousBodyRead_EnforcesTimeoutAndCallerCancellation()
    {
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new StallingStream())
        }));

        // 1. Synchronous read stalls past RequestTimeout -> TimeoutException.
        using (var timeoutTransport = new OciRegistryTransport(
            handler,
            new RegistryCredentialResolver(null, _ => null),
            new OciRegistryTransportOptions { RequestTimeout = TimeSpan.FromMilliseconds(50) }))
        using (var response = await timeoutTransport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/stalled")))
        using (var reader = new StreamReader(response.Content, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true))
        {
            Assert.Throws<TimeoutException>(() => reader.ReadToEnd());
        }

        // 2. Synchronous read with infinite timeout honors original SendAsync caller cancellation.
        using (var infiniteTransport = new OciRegistryTransport(
            handler,
            new RegistryCredentialResolver(null, _ => null),
            new OciRegistryTransportOptions { RequestTimeout = Timeout.InfiniteTimeSpan }))
        using (var sendCts = new CancellationTokenSource())
        using (var response = await infiniteTransport.SendAsync(
            new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/stalled"),
            sendCts.Token))
        {
            sendCts.CancelAfter(TimeSpan.FromMilliseconds(20));
            var buffer = new byte[16];
            Assert.ThrowsAny<OperationCanceledException>(() => response.Content.Read(buffer, 0, buffer.Length));
        }
    }

    [Fact]
    public async Task SendAsync_BearerChallenge_DisposesChallengeResponseBeforeTokenRequest()
    {
        var challengeDisposed = false;
        var disposedBeforeTokenRequest = false;

        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.AbsolutePath == "/token")
            {
                disposedBeforeTokenRequest = challengeDisposed;
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, $"{{\"token\":\"{SentinelToken}\"}}"));
            }

            if (req.Headers.Authorization is null)
            {
                var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized)
                {
                    Content = new TrackingDisposableContent("{\"errors\":[{\"code\":\"UNAUTHORIZED\"}]}", () => challengeDisposed = true)
                };
                challenge.Headers.TryAddWithoutValidation(
                    "WWW-Authenticate",
                    "Bearer realm=\"https://registry.example/token\",service=\"registry.example\"");
                return Task.FromResult(challenge);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent("ok"u8.ToArray())
            });
        });

        using var transport = new OciRegistryTransport(handler, new RegistryCredentialResolver(null, _ => null));
        using var response = await transport.SendAsync(new OciRegistryRequest(HttpMethod.Get, "registry.example", "/v2/"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(challengeDisposed);
        Assert.True(disposedBeforeTokenRequest);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json)
        => new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private static void AssertDoesNotContainSecrets(Exception error, params string[] secrets)
    {
        var diagnostic = error.ToString();
        foreach (var secret in secrets)
            Assert.DoesNotContain(secret, diagnostic, StringComparison.Ordinal);
    }

    private static X509Certificate2 CreateSelfSignedCa(string subject)
    {
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
    }

    private static X509Certificate2 CreateSignedLeaf(string subject, X509Certificate2 issuer, string? extendedKeyUsageOid = null)
    {
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        if (extendedKeyUsageOid is not null)
        {
            var oids = new OidCollection { new Oid(extendedKeyUsageOid) };
            req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(oids, critical: false));
        }

        var serial = new byte[8];
        RandomNumberGenerator.Fill(serial);
        return req.Create(issuer, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(10), serial);
    }

    private sealed record CapturedRequest(
        string Uri,
        string? AuthorizationScheme,
        string? AuthorizationParameter,
        HashSet<string> HeaderNames)
    {
        public bool HasHeader(string name) => HeaderNames.Contains(name);

        public static CapturedRequest From(HttpRequestMessage request)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var header in request.Headers)
                names.Add(header.Key);

            return new CapturedRequest(
                request.RequestUri!.AbsoluteUri,
                request.Headers.Authorization?.Scheme,
                request.Headers.Authorization?.Parameter,
                names);
        }
    }

    private sealed class FakeHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => responder(request, cancellationToken);
    }

    private sealed class PassThroughDelegatingHandler(HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler);

    private sealed class TrackingDisposableContent(string body, System.Action onDispose) : StringContent(body, Encoding.UTF8, "application/json")
    {
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                onDispose();
            base.Dispose(disposing);
        }
    }

    private sealed class StallingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
            return 0;
        }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class NonSeekableStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => inner.ReadAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
