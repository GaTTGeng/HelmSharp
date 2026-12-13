using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using HelmSharp.Registry;

namespace HelmSharp.Tests;

/// <summary>
/// Regression and integration tests for scoped OCI repository tag listing,
/// RFC 8288 pagination, cursor/bound enforcement, authentication, rate limiting, and cancellation.
/// </summary>
public sealed class OciTagListTests
{
    [Fact]
    public async Task ListTagsAsync_MultiPageLocalRegistry_ReturnsDeterministicCompleteTagsWithoutCrossRepositoryLeakage()
    {
        await using var registry = LocalTagListRegistryServer.Start();
        registry.SetTags("team/chart-a", ["2.0.0", "1.0.0", "1.2.0", "1.0.0-rc.1", "1.10.0"]);
        registry.SetTags("team/chart-b", ["9.9.9", "8.8.8"]);
        registry.SetTags("team/chart-a-extra", ["7.7.7"]);
        registry.PageSize = 2;

        using var client = new OciRegistryClient(new OciRegistryTransportOptions
        {
            AllowPlainHttp = true,
            UseProxy = false
        });

        // Uppercase host is normalized before requests are sent.
        var tags = await client.ListTagsAsync($"oci://{registry.Authority.ToUpperInvariant()}/team/chart-a");

        Assert.Equal(["1.0.0", "1.0.0-rc.1", "1.10.0", "1.2.0", "2.0.0"], tags);
        Assert.Equal(3, registry.RequestPaths.Count);
        Assert.All(registry.RequestPaths, path => Assert.StartsWith("/v2/team/chart-a/tags/list", path, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ListTagsAsync_ConcurrentLocalRegistries_KeepTheirOwnEndpoints()
    {
        await using var first = LocalTagListRegistryServer.Start();
        await using var second = LocalTagListRegistryServer.Start();
        Assert.NotEqual(first.Authority, second.Authority);
        first.SetTags("team/chart", ["1.0.0"]);
        second.SetTags("team/chart", ["2.0.0"]);

        using var client = new OciRegistryClient(
            new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false },
            new InMemoryRegistryCredentialStore());
        var results = await Task.WhenAll(
            client.ListTagsAsync($"oci://{first.Authority}/team/chart"),
            client.ListTagsAsync($"oci://{second.Authority}/team/chart"));

        Assert.Equal("1.0.0", Assert.Single(results[0]));
        Assert.Equal("2.0.0", Assert.Single(results[1]));
    }

    [Fact]
    public async Task ListTagsAsync_EmptyAndNullTagsPayload_ReturnsEmptyList()
    {
        var payloads = new Queue<string>(
        [
            "{\"name\":\"team/empty\",\"tags\":[]}",
            "{\"name\":\"team/nulltags\",\"tags\":null}"
        ]);

        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            var body = payloads.Dequeue();
            return Task.FromResult(CreateJsonResponse(HttpStatusCode.OK, body));
        });

        using var client = new OciRegistryClient(handler);

        var empty = await client.ListTagsAsync("oci://registry.example/team/empty");
        var nullTags = await client.ListTagsAsync("oci://registry.example/team/nulltags");

        Assert.Empty(empty);
        Assert.Empty(nullTags);
    }

    [Fact]
    public async Task ListTagsAsync_DeduplicatesAndSortsOutOfOrderMultiPageTags()
    {
        var page = 0;
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            page++;
            if (page == 1)
            {
                Assert.Equal("/v2/team/chart/tags/list", request.RequestUri!.PathAndQuery);
                var response = CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[\"2.0.0\",\"1.0.0\"]}");
                response.Headers.TryAddWithoutValidation("Link", "</v2/team/chart/tags/list?n=2&last=1.0.0>; rel=\"next\"");
                return Task.FromResult(response);
            }

            Assert.Equal("/v2/team/chart/tags/list?n=2&last=1.0.0", request.RequestUri!.PathAndQuery);
            return Task.FromResult(CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[\"1.0.0\",\"0.9.0\",\"1.5.0\"]}"));
        });

        using var client = new OciRegistryClient(handler);
        var tags = await client.ListTagsAsync("oci://registry.example/team/chart");

        Assert.Equal(["0.9.0", "1.0.0", "1.5.0", "2.0.0"], tags);
    }

    [Fact]
    public async Task ListTagsAsync_WithBearerAuth_AuthenticatesAndCompletesMultiPageListing()
    {
        await using var registry = LocalTagListRegistryServer.Start();
        registry.RequireBearerAuth("alice", "s3cr3t-password", "bearer-tok-999");
        registry.SetTags("team/private-chart", ["0.1.0", "0.2.0", "0.3.0"]);
        registry.PageSize = 2;

        var store = new InMemoryRegistryCredentialStore();
        using var client = new OciRegistryClient(
            new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false },
            store);

        await client.LoginAsync(registry.Authority, "alice", "s3cr3t-password");
        var tags = await client.ListTagsAsync($"oci://{registry.Authority}/team/private-chart");

        Assert.Equal(["0.1.0", "0.2.0", "0.3.0"], tags);
        Assert.True(registry.TokenRequests >= 1);
    }

    [Fact]
    public async Task ListTagsAsync_Unauthorized_ThrowsRedactedOciRegistryException()
    {
        await using var registry = LocalTagListRegistryServer.Start();
        registry.RequireBearerAuth("alice", "super-secret-pass", "secret-bearer-token");
        registry.SetTags("team/private-chart", ["1.0.0"]);

        var store = new InMemoryRegistryCredentialStore();
        await store.SetAsync(registry.Authority, new RegistryCredential("alice", "wrong-secret-pass"));

        using var client = new OciRegistryClient(
            new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false },
            store);

        var ex = await Assert.ThrowsAsync<OciRegistryException>(() =>
            client.ListTagsAsync($"oci://{registry.Authority}/team/private-chart"));

        Assert.Equal(OciRegistryErrorKind.Unauthorized, ex.Kind);
        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.DoesNotContain("wrong-secret-pass", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("super-secret-pass", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-bearer-token", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListTagsAsync_RateLimitedMidPagination_ThrowsRateLimitedWithRetryAfter()
    {
        var page = 0;
        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            page++;
            if (page == 1)
            {
                var ok = CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[\"1.0.0\"]}");
                ok.Headers.TryAddWithoutValidation("Link", "</v2/team/chart/tags/list?n=1&last=1.0.0>; rel=\"next\"");
                return Task.FromResult(ok);
            }

            var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = new StringContent("{\"errors\":[{\"code\":\"TOOMANYREQUESTS\"}]}", Encoding.UTF8, "application/json")
            };
            limited.Headers.TryAddWithoutValidation("Retry-After", "45");
            return Task.FromResult(limited);
        });

        using var client = new OciRegistryClient(handler);
        var ex = await Assert.ThrowsAsync<OciRegistryException>(() =>
            client.ListTagsAsync("oci://registry.example/team/chart"));

        Assert.Equal(OciRegistryErrorKind.RateLimited, ex.Kind);
        Assert.Equal(HttpStatusCode.TooManyRequests, ex.StatusCode);
        Assert.Equal("TOOMANYREQUESTS", ex.RegistryErrorCode);
        Assert.Equal(TimeSpan.FromSeconds(45), ex.RetryAfter);
    }

    [Theory]
    [InlineData("</v2/team/chart/tags/list?n=1&last=1.0.0>; rel=next")]
    [InlineData("</v2/team/chart/tags/list?n=1&last=1.0.0>; rel=\"NEXT\"")]
    [InlineData("</v2/team/chart/tags/list?n=1&last=1.0.0>; title=\"page, 2; next\"; rel=\"alternate next\"")]
    [InlineData("</v2/team/chart/tags/list?n=1>; rel=\"prev\", </v2/team/chart/tags/list?n=1&last=1.0.0>; rel=\"next\"")]
    [InlineData("<https://registry.example/v2/team/chart/tags/list?n=1&last=1.0.0>; rel=\"next\"")]
    [InlineData("<?n=1&last=1.0.0>; rel=\"next\"")]
    public async Task ListTagsAsync_ValidRfc8288LinkVariations_FollowNextPage(string linkHeader)
    {
        var page = 0;
        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            page++;
            if (page == 1)
            {
                var ok = CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[\"1.0.0\"]}");
                ok.Headers.TryAddWithoutValidation("Link", linkHeader);
                return Task.FromResult(ok);
            }

            Assert.Equal("/v2/team/chart/tags/list?n=1&last=1.0.0", request.RequestUri!.PathAndQuery);
            return Task.FromResult(CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[\"2.0.0\"]}"));
        });

        using var client = new OciRegistryClient(handler);
        var tags = await client.ListTagsAsync("oci://registry.example/team/chart");

        Assert.Equal(["1.0.0", "2.0.0"], tags);
        Assert.Equal(2, page);
    }

    [Fact]
    public async Task ListTagsAsync_MultipleLinkHeadersAndPrevOnlyLink_HandledCorrectly()
    {
        var page = 0;
        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            page++;
            if (page == 1)
            {
                var first = CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[\"1.0.0\"]}");
                first.Headers.TryAddWithoutValidation("Link", "</v2/team/chart/tags/list?n=1>; rel=\"first\"");
                first.Headers.TryAddWithoutValidation("Link", "</v2/team/chart/tags/list?n=1&last=1.0.0>; rel=\"next\"");
                return Task.FromResult(first);
            }

            var second = CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[\"2.0.0\"]}");
            second.Headers.TryAddWithoutValidation("Link", "</v2/team/chart/tags/list?n=1>; rel=\"prev\"");
            return Task.FromResult(second);
        });

        using var client = new OciRegistryClient(handler);
        var tags = await client.ListTagsAsync("oci://registry.example/team/chart");

        Assert.Equal(["1.0.0", "2.0.0"], tags);
        Assert.Equal(2, page);
    }

    [Theory]
    [InlineData("not-a-link-header")]
    [InlineData("</v2/team/chart/tags/list?last=1.0.0; rel=\"next\"")]
    [InlineData("<>; rel=\"next\"")]
    [InlineData("</v2/team/chart/tags/list?last=1.0.0>")]
    [InlineData("</v2/team/chart/tags/list?last=1.0.0>; rel=\"next")]
    [InlineData("</v2/team/chart/tags/list?last=1.0.0>; =next")]
    [InlineData("</v2/team/chart/tags/list?last=1.0.0>; rel=\"next\",")]
    [InlineData("</v2/team/chart/tags/list?last=1.0.0> garbage; rel=\"next\"")]
    [InlineData("</v2/team/chart/tags/list?last=1.0.0>; rel=\"next\", </v2/team/chart/tags/list?last=2.0.0>; rel=\"next\"")]
    [InlineData("<https://evil.example/v2/team/chart/tags/list?last=1.0.0>; rel=\"next\"")]
    [InlineData("<http://registry.example/v2/team/chart/tags/list?last=1.0.0>; rel=\"next\"")]
    [InlineData("<//evil.example/v2/team/chart/tags/list?last=1.0.0>; rel=\"next\"")]
    [InlineData("<https://user:pass@registry.example/v2/team/chart/tags/list?last=1.0.0>; rel=\"next\"")]
    [InlineData("</v2/team/chart/tags/list?last=1.0.0#frag>; rel=\"next\"")]
    [InlineData("</v2/team/other/tags/list?last=1.0.0>; rel=\"next\"")]
    [InlineData("</v2/team/chart/../other/tags/list?last=1.0.0>; rel=\"next\"")]
    [InlineData("</v2/team/chart/tags/list>; rel=\"next\"")]
    [InlineData("</v2/team/chart/tags/list?last=>; rel=\"next\"")]
    [InlineData("</v2/team/chart/tags/list?last=1.0.0&last=2.0.0>; rel=\"next\"")]
    public async Task ListTagsAsync_MalformedOrOutOfScopeLink_TerminatesSafely(string badLink)
    {
        var requests = 0;
        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            requests++;
            var response = CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[\"1.0.0\"]}");
            response.Headers.TryAddWithoutValidation("Link", badLink);
            return Task.FromResult(response);
        });

        using var client = new OciRegistryClient(handler);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.ListTagsAsync("oci://registry.example/team/chart"));
        Assert.Equal(1, requests);
    }

    [Fact]
    public async Task ListTagsAsync_RepeatedCursorAcrossPages_TerminatesSafely()
    {
        var requests = 0;
        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            requests++;
            var response = CreateJsonResponse(HttpStatusCode.OK, $"{{\"name\":\"team/chart\",\"tags\":[\"1.0.{requests}\"]}}");
            // Same last=1.0.1 cursor repeated even though n changes.
            response.Headers.TryAddWithoutValidation("Link", $"</v2/team/chart/tags/list?n={requests + 1}&last=1.0.1>; rel=\"next\"");
            return Task.FromResult(response);
        });

        using var client = new OciRegistryClient(handler);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.ListTagsAsync("oci://registry.example/team/chart"));
        Assert.Equal(2, requests);
    }

    [Fact]
    public async Task ListTagsAsync_RepeatedPageUrlWithoutLastCursor_TerminatesSafely()
    {
        var requests = 0;
        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            requests++;
            var response = CreateJsonResponse(HttpStatusCode.OK, $"{{\"name\":\"team/chart\",\"tags\":[\"1.0.{requests}\"]}}");
            response.Headers.TryAddWithoutValidation("Link", "</v2/team/chart/tags/list?cursor=opaque-1>; rel=\"next\"");
            return Task.FromResult(response);
        });

        using var client = new OciRegistryClient(handler);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.ListTagsAsync("oci://registry.example/team/chart"));
        Assert.Equal(2, requests);
    }

    [Fact]
    public async Task ListTagsAsync_UnboundedPagination_StopsAtConfiguredPageLimit()
    {
        var requests = 0;
        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            requests++;
            var response = CreateJsonResponse(HttpStatusCode.OK, $"{{\"name\":\"team/chart\",\"tags\":[\"1.0.{requests}\"]}}");
            response.Headers.TryAddWithoutValidation("Link", $"</v2/team/chart/tags/list?n=1&last=1.0.{requests}>; rel=\"next\"");
            return Task.FromResult(response);
        });

        using var client = new OciRegistryClient(handler);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.ListTagsAsync("oci://registry.example/team/chart", maxPages: 3, maxTags: 100));
        Assert.Equal(3, requests);
    }

    [Fact]
    public async Task ListTagsAsync_ExcessiveTagCount_StopsAtConfiguredTagLimit()
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[\"1.0.0\",\"1.0.1\",\"1.0.2\"]}")));

        using var client = new OciRegistryClient(handler);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.ListTagsAsync("oci://registry.example/team/chart", maxPages: 10, maxTags: 2));
    }

    [Theory]
    [InlineData("not-json")]
    [InlineData("[]")]
    [InlineData("{\"name\":\"team/other\",\"tags\":[\"1.0.0\"]}")]
    [InlineData("{\"tags\":[\"1.0.0\"]}")]
    [InlineData("{\"name\":\"team/chart\"}")]
    [InlineData("{\"name\":\"team/chart\",\"tags\":\"1.0.0\"}")]
    [InlineData("{\"name\":\"team/chart\",\"tags\":[123]}")]
    [InlineData("{\"name\":\"team/chart\",\"tags\":[\"bad/tag\"]}")]
    public async Task ListTagsAsync_MalformedOrCrossRepositoryPayload_ThrowsInvalidDataException(string payload)
    {
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(CreateJsonResponse(HttpStatusCode.OK, payload)));

        using var client = new OciRegistryClient(handler);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.ListTagsAsync("oci://registry.example/team/chart"));
    }

    [Fact]
    public async Task ListTagsAsync_OversizedPageResponse_ThrowsResponseLimitExceeded()
    {
        var largeTags = string.Join(',', Enumerable.Range(0, 100).Select(i => $"\"tag-{i:D4}\""));
        var body = $"{{\"name\":\"team/chart\",\"tags\":[{largeTags}]}}";
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(CreateJsonResponse(HttpStatusCode.OK, body)));

        using var client = new OciRegistryClient(
            handler,
            new OciRegistryTransportOptions { MaxResponseBytes = 128 });

        var ex = await Assert.ThrowsAsync<OciRegistryException>(() =>
            client.ListTagsAsync("oci://registry.example/team/chart"));
        Assert.Equal(OciRegistryErrorKind.ResponseLimitExceeded, ex.Kind);
    }

    [Fact]
    public async Task ListTagsAsync_CancellationBetweenPages_TerminatesSafely()
    {
        using var cts = new CancellationTokenSource();
        var requests = 0;
        using var handler = new StubHttpMessageHandler((_, ct) =>
        {
            ct.ThrowIfCancellationRequested();
            requests++;
            if (requests == 1)
            {
                cts.Cancel();
                var ok = CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[\"1.0.0\"]}");
                ok.Headers.TryAddWithoutValidation("Link", "</v2/team/chart/tags/list?n=1&last=1.0.0>; rel=\"next\"");
                return Task.FromResult(ok);
            }

            throw new InvalidOperationException("Second page should not have been requested after cancellation.");
        });

        using var client = new OciRegistryClient(handler);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.ListTagsAsync("oci://registry.example/team/chart", cts.Token));
        Assert.Equal(1, requests);
    }

    [Fact]
    public async Task ListTagsAsync_PreCanceledToken_ThrowsWithoutMakingRequests()
    {
        var requests = 0;
        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            requests++;
            return Task.FromResult(CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[]}"));
        });

        using var client = new OciRegistryClient(handler);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.ListTagsAsync("oci://registry.example/team/chart", cts.Token));
        Assert.Equal(0, requests);
    }

    [Theory]
    [InlineData("https://registry.example/team/chart")]
    [InlineData("oci://registry.example")]
    [InlineData("oci://registry.example/team/Chart")]
    [InlineData("oci://registry.example/team/chart:1.0.0")]
    [InlineData("oci://registry.example/team/chart@sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("oci://user:pass@registry.example/team/chart")]
    [InlineData("oci://registry.example/team/chart?n=10")]
    [InlineData("oci://registry.example/team/chart#frag")]
    public async Task ListTagsAsync_InvalidRepository_RejectedBeforeNetworkIoWithoutEchoingInput(string invalidRepo)
    {
        var requests = 0;
        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            requests++;
            return Task.FromResult(CreateJsonResponse(HttpStatusCode.OK, "{\"name\":\"team/chart\",\"tags\":[]}"));
        });

        using var client = new OciRegistryClient(handler);
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => client.ListTagsAsync(invalidRepo));

        Assert.Equal(0, requests);
        Assert.DoesNotContain(invalidRepo, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListTagsAsync_DisposedClient_ThrowsObjectDisposedException()
    {
        var client = new OciRegistryClient(new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false });
        client.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            client.ListTagsAsync("oci://registry.example/team/chart"));
    }

    private static HttpResponseMessage CreateJsonResponse(HttpStatusCode statusCode, string json)
        => new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => handler(request, cancellationToken);
    }

    private sealed class LocalTagListRegistryServer : IAsyncDisposable
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loopTask;
        private readonly ConcurrentDictionary<string, string[]> _repoTags = new(StringComparer.Ordinal);
        private string? _expectedBasic;
        private string? _issuedBearerToken;
        private int _tokenRequests;

        public string Authority { get; }
        public int PageSize { get; set; } = 100;
        public ConcurrentQueue<string> RequestPaths { get; } = new();
        public int TokenRequests => Volatile.Read(ref _tokenRequests);

        private LocalTagListRegistryServer(TcpListener listener)
        {
            _listener = listener;
            var endpoint = (IPEndPoint)listener.LocalEndpoint;
            Authority = $"127.0.0.1:{endpoint.Port}";
            _loopTask = ServeLoopAsync();
        }

        public static LocalTagListRegistryServer Start()
        {
            // Keep the same socket bound from allocation to disposal. A probe followed
            // by a second bind leaves a window for another test process to take the port.
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            return new LocalTagListRegistryServer(listener);
        }

        public void SetTags(string repository, IEnumerable<string> tags)
            => _repoTags[repository] = tags.OrderBy(static t => t, StringComparer.Ordinal).ToArray();

        public void RequireBearerAuth(string username, string password, string bearerToken)
        {
            _expectedBasic = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
            _issuedBearerToken = bearerToken;
        }

        private async Task ServeLoopAsync()
        {
            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    using var client = await _listener.AcceptTcpClientAsync(_cts.Token);
                    await HandleAsync(client.GetStream(), _cts.Token);
                }
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested) { }
            catch (SocketException) when (_cts.IsCancellationRequested) { }
        }

        // This fixture serves one GET per connection, including token and pagination requests.
        private async Task HandleAsync(NetworkStream stream, CancellationToken cancellationToken)
        {
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            var line = await reader.ReadLineAsync(cancellationToken);
            if (line is null)
                return;

            if (line.Split(' ', 3) is not ["GET", var rawUrl, _])
            {
                await ReplyAsync("400 Bad Request");
                return;
            }
            var uri = new Uri($"http://{Authority}{rawUrl}");
            var path = uri.AbsolutePath;
            const string prefix = "Authorization:";
            string? authorization = null;
            while (await reader.ReadLineAsync(cancellationToken) is { Length: > 0 } header)
            {
                if (header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    authorization = header[prefix.Length..].Trim();
            }

            if (string.Equals(path, "/token", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _tokenRequests);
                if (!string.Equals(authorization, _expectedBasic, StringComparison.Ordinal))
                {
                    await ReplyAsync("401 Unauthorized");
                    return;
                }

                await ReplyAsync("200 OK", new { token = _issuedBearerToken });
                return;
            }

            if (_issuedBearerToken is not null &&
                !string.Equals(authorization, $"Bearer {_issuedBearerToken}", StringComparison.Ordinal))
            {
                await ReplyAsync("401 Unauthorized", extraHeader:
                    $"WWW-Authenticate: Bearer realm=\"http://{Authority}/token\",service=\"test-registry\",scope=\"repository:team/private-chart:pull\"");
                return;
            }

            RequestPaths.Enqueue(rawUrl);

            if (path.StartsWith("/v2/", StringComparison.Ordinal) &&
                path.EndsWith("/tags/list", StringComparison.Ordinal))
            {
                var repo = path["/v2/".Length..^"/tags/list".Length];
                if (!_repoTags.TryGetValue(repo, out var allTags))
                {
                    await ReplyAsync("404 Not Found");
                    return;
                }

                var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
                var last = query["last"];
                var startIndex = 0;
                if (!string.IsNullOrEmpty(last))
                {
                    startIndex = Array.FindIndex(allTags, t => string.CompareOrdinal(t, last) > 0);
                    if (startIndex < 0)
                        startIndex = allTags.Length;
                }

                var pageSize = PageSize;
                if (int.TryParse(query["n"], out var requestedN) && requestedN > 0)
                    pageSize = Math.Min(pageSize, requestedN);

                var page = allTags.Skip(startIndex).Take(pageSize).ToArray();
                var hasMore = startIndex + page.Length < allTags.Length;
                string? link = null;
                if (hasMore && page.Length > 0)
                {
                    var nextLast = Uri.EscapeDataString(page[^1]);
                    link = $"Link: </v2/{repo}/tags/list?n={pageSize}&last={nextLast}>; rel=\"next\"";
                }

                await ReplyAsync("200 OK", new { name = repo, tags = page }, link);
                return;
            }

            await ReplyAsync("404 Not Found");

            async Task ReplyAsync(string status, object? payload = null, string? extraHeader = null)
            {
                byte[] body = payload is null ? [] : JsonSerializer.SerializeToUtf8Bytes(payload);
                var headers = Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 {status}\r\n" +
                    (extraHeader is null ? "" : $"{extraHeader}\r\n") +
                    (payload is null ? "" : "Content-Type: application/json\r\n") +
                    $"Content-Length: {body.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(headers, cancellationToken);
                await stream.WriteAsync(body, cancellationToken);
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _cts.CancelAsync();
            _listener.Stop();
            try { await _loopTask; }
            finally { _cts.Dispose(); }
        }
    }
}
