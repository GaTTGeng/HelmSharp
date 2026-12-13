using System.Net;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.Repo;

namespace HelmSharp.Tests;

public sealed class HelmRepositoryQueriesTests : IDisposable
{
    private const string Marker = "SYNTHETIC_QUERY_MARKER";
    private const string Index = """
        apiVersion: v1
        entries:
          sample:
          - version: 2.0.0-rc.1
            description: Example preview
          - version: 1.2.3+build.4
            appVersion: SYNTHETIC_QUERY_MARKER
            description: Example SYNTHETIC_QUERY_MARKER
            urls: [https://charts.test/SYNTHETIC_QUERY_MARKER]
          - version: 1.0.0
            description: Example old
        """;
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("helmsharp-query-");
    private string Config => Path.Combine(_root.FullName, "repositories.yaml");
    private HelmRepositoryQueries Queries => new(Config, _root.FullName);

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task RepoList_ExposesOnlyNamesAndWebOrigins()
    {
        const string yaml = """
            repositories:
            - name: stable
              url: https://SYNTHETIC_QUERY_MARKER@charts.test:8443/private/SYNTHETIC_QUERY_MARKER?label=SYNTHETIC_QUERY_MARKER#SYNTHETIC_QUERY_MARKER
              username: SYNTHETIC_QUERY_MARKER
              password: SYNTHETIC_QUERY_MARKER
              caFile: SYNTHETIC_QUERY_MARKER
              certFile: SYNTHETIC_QUERY_MARKER
              keyFile: SYNTHETIC_QUERY_MARKER
            - name: alpha
              url: http://charts.test/alpha
            """;
        await File.WriteAllTextAsync(Config, yaml);
        var result = await Queries.RepoListResultAsync();
        var rows = Success(result);
        Assert.Equal(["alpha", "stable"], rows.Select(row => row.Name));
        Assert.Equal(["http://charts.test", "https://charts.test:8443"], rows.Select(row => row.Origin));
        Assert.Equal(["Name", "Origin"], Fields(rows[1]));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(yaml, await File.ReadAllTextAsync(Config));
        Assert.Single(_root.GetFileSystemInfos());
    }

    [Fact]
    public async Task RepoList_DoesNotFallBackToTheOriginalEndpointOrAnUnsafeName()
    {
        await File.WriteAllTextAsync(Config, """
            repositories:
            - name: sample
              url: file:///SYNTHETIC_QUERY_MARKER
            - name: bad?label=SYNTHETIC_QUERY_MARKER
              url: https://charts.test
            - name: broken
              url: SYNTHETIC_QUERY_MARKER
            """);
        var result = await Queries.RepoListResultAsync();
        var rows = Success(result);
        Assert.Equal(["broken", "sample"], rows.Select(row => row.Name));
        Assert.All(rows, row => Assert.Null(row.Origin));
        Assert.Equal("repository.omitted", Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    public async Task LegacyCatalog_IsReadOnlyAndYamlTakesPrecedence()
    {
        await File.WriteAllTextAsync(Path.Combine(_root.FullName, "repositories.json"), """
            {"demo":{"Name":"demo","Url":"https://charts.test/base","Other":"SYNTHETIC_QUERY_MARKER"}}
            """);
        Assert.Equal("demo", Assert.Single(Success(await Queries.RepoListResultAsync())).Name);
        await File.WriteAllTextAsync(Config, "repositories: []");
        Assert.Empty(Success(await Queries.RepoListResultAsync()));
    }

    [Fact]
    public async Task EmptyLocations_AreNotCreatedAndSearchDoesNotClaimAValidCache()
    {
        var queries = new HelmRepositoryQueries(
            Path.Combine(_root.FullName, "missing", "repositories.yaml"), Path.Combine(_root.FullName, "cache"));
        Assert.Empty(Success(await queries.RepoListResultAsync()));
        Error(await queries.SearchRepoResultAsync("sample"), "repository.unconfigured");
        Assert.Empty(_root.GetFileSystemInfos());
    }

    [Fact]
    public void BlankOverrides_DoNotSelectAmbientLocations()
    {
        Assert.Throws<ArgumentException>(() => new HelmRepositoryQueries(" ", _root.FullName));
        Assert.Throws<ArgumentException>(() => new HelmRepositoryQueries(Config, ""));
    }

    [Theory]
    [InlineData("SYNTHETIC_QUERY_MARKER")]
    [InlineData("repositories: SYNTHETIC_QUERY_MARKER")]
    public async Task InvalidCatalogShape_DoesNotClaimAnEmptyList(string yaml)
    {
        await File.WriteAllTextAsync(Config, yaml);
        Error(await Queries.RepoListResultAsync(), "repository.invalid");
        Error(await Queries.SearchRepoResultAsync("sample"), "repository.invalid");
    }

    [Fact]
    public async Task UnreadableCatalog_DoesNotFallBackToLegacyData()
    {
        await File.WriteAllTextAsync(Path.Combine(_root.FullName, "repositories.json"), "{}");
        var queries = new HelmRepositoryQueries(_root.FullName, _root.FullName);
        Error(await queries.RepoListResultAsync(), "operation.io");
    }

    [Fact]
    public async Task CachedSearch_UsesLatestStableAndKeepsUsableIndexesInOrder()
    {
        await File.WriteAllTextAsync(Config, """
            repositories:
            - name: zeta
              url: https://charts.test/z
            - name: alpha
              url: https://charts.test/a
            - name: missing
              url: https://charts.test/m
            - name: broken
              url: https://charts.test/b
            """);
        await IndexAsync("alpha", Index);
        await IndexAsync("zeta", Index);
        await IndexAsync("broken", "apiVersion: v1\nextra: SYNTHETIC_QUERY_MARKER");
        var result = await Queries.SearchRepoResultAsync("example");
        var rows = Success(result);
        Assert.Equal(["alpha", "zeta"], rows.Select(row => row.Repository));
        Assert.All(rows, row =>
        {
            Assert.Equal("sample", row.Chart);
            Assert.Equal("1.2.3+build.4", row.Version);
            Assert.Equal(["Chart", "Repository", "Version"], Fields(row));
        });
        Assert.Equal("repository.cache_skipped", Assert.Single(result.Diagnostics).Code);
        Assert.Equal(4, _root.GetFiles().Length);
        Assert.Equal(Index, await File.ReadAllTextAsync(IndexPath("alpha")));
        Assert.Empty(Success(await Queries.SearchRepoResultAsync("not-matched")));
    }

    [Fact]
    public async Task CachedSearch_DistinguishesMissingIndexesFromEmptyMatches()
    {
        await File.WriteAllTextAsync(Config, "repositories:\n- name: demo\n  url: https://charts.test");
        Error(await Queries.SearchRepoResultAsync("sample"), "repository.cache_unavailable");
        await IndexAsync("demo", "apiVersion: v1\nentries: {}");
        var result = await Queries.SearchRepoResultAsync("sample");
        Assert.Empty(Success(result));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public async Task DirectIndexSearch_IsRejectedBeforeLoadingConfiguration()
    {
        await File.WriteAllTextAsync(Config, "repositories: [SYNTHETIC_QUERY_MARKER");
        var queries = Queries;
        var diagnostic = Error(await queries.SearchRepoResultAsync("sample", "https://charts.test/" + Marker),
            "validation.unsupported");
        Assert.Equal(("RepoUrl", HelmOperationPhase.Validate), (diagnostic.Field, diagnostic.Phase));
        Error(await queries.RepoListResultAsync(), "repository.invalid");
        Assert.Single(_root.GetFiles());
    }

    [Fact]
    public async Task Hub_ProjectsOnlyPackageIdentitiesFromOneServiceResponse()
    {
        const string response = """
            {"packages":[
              {"name":"one","version":"1.0.0","description":"SYNTHETIC_QUERY_MARKER",
               "repository":{"name":"team","url":"https://charts.test/SYNTHETIC_QUERY_MARKER"}},
              {"name":"two","version":"1.1.0","links":["SYNTHETIC_QUERY_MARKER"]}]}
            """;
        var handler = new Handler((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.EndsWith("ts_query=a%20%2B%2F%3F", request.RequestUri!.Query);
            return Reply(response);
        });
        using var http = new HttpClient(handler);
        var result = await WithHub(http).SearchHubResultAsync("a +/?");
        var rows = Success(result);
        Assert.Equal(["one", "two"], rows.Select(row => row.Name));
        Assert.Equal("team", rows[0].Repository);
        Assert.Equal("1.1.0", rows[1].Version);
        Assert.Null(rows[1].Repository);
        Assert.Equal(["Name", "Repository", "Version"], Fields(rows[0]));
        Assert.Equal(1, handler.Calls);
        Assert.Equal(response, (await new HubSearchOperation(http).SearchAsync("a +/?")).StandardOutput);
    }

    [Fact]
    public async Task Hub_LimitsOutputToTheRequestedPageSize()
    {
        var body = JsonSerializer.Serialize(new { packages = Enumerable.Range(0, 21)
            .Select(i => new { name = "chart-" + i, version = "1.0.0" }) });
        using var http = new HttpClient(new Handler((_, _) => Reply(body)));
        var rows = Success(await WithHub(http).SearchHubResultAsync("sample"));
        Assert.Equal(20, rows.Count);
        Assert.Equal("chart-19", rows[^1].Name);
    }

    [Theory]
    [InlineData(401, "hub.denied")]
    [InlineData(403, "hub.denied")]
    [InlineData(503, "hub.unavailable")]
    public async Task Hub_ReportsOnlyStatusAndCatalogText(int status, string code)
    {
        var handler = new Handler((_, _) => new HttpResponseMessage((HttpStatusCode)status)
        {
            Content = new StringContent(Marker),
            ReasonPhrase = Marker
        });
        using var http = new HttpClient(handler);
        var diagnostic = Error(await WithHub(http).SearchHubResultAsync(Marker), code);
        Assert.Equal(status, diagnostic.HttpStatus);
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData("SYNTHETIC_QUERY_MARKER")]
    [InlineData("{\"packages\":{}}")]
    [InlineData("{\"packages\":[{\"name\":\"one\",\"version\":\"1.0.0\"},{\"name\":\"SYNTHETIC_QUERY_MARKER\"}]}")]
    public async Task Hub_InvalidResponseNeverReturnsPartialData(string payload)
    {
        using var http = new HttpClient(new Handler((_, _) => Reply(payload)));
        Error(await WithHub(http).SearchHubResultAsync("demo"), "hub.invalid_response");
    }

    [Fact]
    public async Task Hub_ValidatesBeforeTransportAndPropagatesUnexpectedFaults()
    {
        var handler = new Handler((_, _) => throw new ApplicationException());
        using var http = new HttpClient(handler);
        var queries = WithHub(http);
        var finding = Error(await queries.SearchHubResultAsync("  "), "validation.invalid_option");
        Assert.Equal("Keyword", finding.Field);
        Assert.Equal(0, handler.Calls);
        await Assert.ThrowsAsync<ApplicationException>(() => queries.SearchHubResultAsync("demo"));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Hub_DistinguishesTimeoutFromUnclassifiedCancellation()
    {
        using var timeout = new HttpClient(new Handler((_, _) =>
            throw new TaskCanceledException(Marker, new TimeoutException(Marker))));
        Error(await WithHub(timeout).SearchHubResultAsync("sample"), "operation.timeout");

        using var canceled = new HttpClient(new Handler((_, _) => throw new OperationCanceledException()));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WithHub(canceled).SearchHubResultAsync("sample"));
    }

    [Fact]
    public async Task Cancellation_WinsBeforeReadsAndOnConcurrentTransportFailure()
    {
        using var caller = new CancellationTokenSource();
        var handler = new Handler((_, _) =>
        {
            caller.Cancel();
            throw new HttpRequestException(Marker);
        });
        using var http = new HttpClient(handler);
        var queries = WithHub(http);
        var token = new CancellationToken(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queries.RepoListResultAsync(token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queries.SearchRepoResultAsync("", Marker, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queries.SearchHubResultAsync(" ", token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queries.VersionResultAsync(token));
        Assert.Equal(0, handler.Calls);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => queries.SearchHubResultAsync("sample", caller.Token));
        Assert.Equal(caller.Token, error.CancellationToken);
    }

    [Fact]
    public async Task ProductVersion_MatchesTheProductAssemblyWithoutReadingConfiguration()
    {
        await File.WriteAllTextAsync(Config, "repositories: [");
        var version = Success(await Queries.VersionResultAsync());
        Assert.Equal(typeof(HelmClient).Assembly.GetName().Version!.ToString(3), version.Version);
        Assert.Equal("HelmSharp " + version.Version, (await EnvironmentOperation.VersionAsync()).StandardOutput);
    }

    private string IndexPath(string name) => Path.Combine(_root.FullName, HelmChartRepository.GetRepositoryIndexCacheFileName(name));
    private Task IndexAsync(string name, string contents) => File.WriteAllTextAsync(IndexPath(name), contents);
    private HelmRepositoryQueries WithHub(HttpClient client) => new(
        new HelmRepositoryOptions { RepositoryConfigPath = Config, CacheDirectory = _root.FullName },
        new HubSearchOperation(client));

    private static HttpResponseMessage Reply(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json) };
    private static string[] Fields(object row) => JsonSerializer.SerializeToElement(row).EnumerateObject()
        .Select(item => item.Name).Order(StringComparer.Ordinal).ToArray();

    private static T Success<T>(HelmOperationResult<T> result) where T : class
    {
        Assert.True(result.Succeeded, string.Join(", ", result.Diagnostics.Select(d => d.Code)));
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
        return Assert.IsAssignableFrom<T>(result.Value);
    }

    private static HelmDiagnostic Error<T>(HelmOperationResult<T> result, string code) where T : class
    {
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
        var error = Assert.Single(result.Diagnostics, diagnostic => diagnostic.Severity == HelmDiagnosticSeverity.Error);
        Assert.Equal(code, error.Code);
        return error;
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Null(request.Headers.Authorization);
            return Task.FromResult(respond(request, cancellationToken));
        }
    }
}
