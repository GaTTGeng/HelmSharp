using System.Net;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.Chart;
using HelmSharp.Repo;

namespace HelmSharp.Tests;

public sealed class RepositoryOperationTests : IDisposable
{
    private const string Url = "https://charts.test/stable/";
    private const string Index = """
        apiVersion: v1
        entries:
          sample:
            - name: sample
              version: 1.2.3
              description: Example chart
              urls: [sample-1.2.3.tgz]
        """;

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("helmsharp-repository-");
    private readonly Options _options = new();
    private readonly List<Handler> _owners = [];
    private readonly List<(string Host, string? Scheme)> _requests = [];

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task Facade_OpensOneDefaultRepositoryPerCallAndSharesOnlyConfiguration()
    {
        var client = new HelmClient(_options,
            (_, _, _, _) => throw new InvalidOperationException("Unexpected cluster access."),
            settings =>
            {
                Assert.Null(settings);
                return Open();
            });
        Assert.Empty(_owners);

        var add = await client.RepoAddAsync("stable", Url);
        Assert.Equal($"Repository \"stable\" added with URL: {Url}", add.StandardOutput);
        Assert.Equal(1, Assert.Single(_owners).DisposeCount);

        using var list = JsonDocument.Parse((await client.RepoListAsync()).StandardOutput);
        var item = Assert.Single(list.RootElement.EnumerateArray());
        Assert.Equal("stable", item.GetProperty("name").GetString());
        Assert.Equal(Url.TrimEnd('/'), item.GetProperty("url").GetString());

        Assert.Equal("Successfully updated: stable" + Environment.NewLine +
            "Update complete. 1 updated, 0 failed." + Environment.NewLine, (await client.RepoUpdateAsync()).StandardOutput);
        var cache = Path.Combine(_root.FullName, "stable-index.yaml");
        Assert.True(File.Exists(cache));
        Assert.Equal("stable/sample", SingleName(await client.SearchRepoAsync("example")));
        Assert.Equal("Repository \"stable\" removed.", (await client.RepoRemoveAsync("stable")).StandardOutput);
        Assert.False(File.Exists(cache));
        Assert.Equal("[]", (await client.RepoListAsync()).StandardOutput);
        Assert.Equal(6, _owners.Count);
        Assert.All(_owners, owner => Assert.Equal(1, owner.DisposeCount));
        Assert.Single(_requests);
        Assert.Equal(0, _options.Reads);
    }

    [Fact]
    public async Task Search_CachedAndDirectRoutesKeepConfiguredAuthorizationScoped()
    {
        var operation = Create();
        await operation.AddAsync("stable", Url, username: "fixture");
        Assert.Equal("[]", (await operation.SearchAsync("example")).StandardOutput);
        Assert.Empty(_requests);

        Assert.True((await operation.UpdateAsync()).Succeeded);
        Assert.Equal("stable/sample", SingleName(await operation.SearchAsync("example")));
        Assert.Equal("sample", SingleName(await operation.SearchAsync("example", Url)));
        Assert.Equal(2, _requests.Count);
        Assert.Equal("charts.test", _requests[0].Host);
        Assert.Equal("Basic", _requests[0].Scheme);
        Assert.Null(_requests[1].Scheme);
        Assert.Equal(5, _owners.Count);
        Assert.All(_owners, owner => Assert.Equal(1, owner.DisposeCount));
        Assert.Equal(0, _options.Reads);
    }

    [Fact]
    public async Task Update_ReportsPerRepositoryFailuresWithoutDiscardingUsableIndexes()
    {
        var operation = Create();
        await operation.AddAsync("stable", Url);
        await operation.AddAsync("offline", "https://offline.test");
        var cache = Path.Combine(_root.FullName, "offline-index.yaml");
        await File.WriteAllTextAsync(cache, Index);

        var result = await operation.UpdateAsync();

        Assert.True(result.Succeeded);
        Assert.Equal("Failed to update offline: index unavailable" + Environment.NewLine +
            "Successfully updated: stable" + Environment.NewLine +
            "Update complete. 1 updated, 1 failed." + Environment.NewLine, result.StandardOutput);
        Assert.Equal(Index, await File.ReadAllTextAsync(cache));
        Assert.Equal(1, _owners[^1].DisposeCount);
    }

    [Fact]
    public async Task RepositoryFactoryFailurePropagatesWithoutReadingOptions()
    {
        var failure = new InvalidOperationException("Cannot open repository.");
        var operation = new RepositoryOperation(new OperationContextFactory(_options), () => throw failure);

        var result = operation.ListAsync();
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => result));
        Assert.Equal(0, _options.Reads);
    }

    [Fact]
    public async Task CommandFailuresStillDisposeEachRepository()
    {
        var operation = Create();
        await Assert.ThrowsAsync<InvalidOperationException>(() => operation.RemoveAsync("absent"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => operation.SearchAsync("sample"));
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            operation.SearchAsync("sample", "https://offline.test"));
        Assert.Equal("index unavailable", error.Message);
        Assert.Equal(3, _owners.Count);
        Assert.All(_owners, owner => Assert.Equal(1, owner.DisposeCount));
    }

    [Fact]
    public async Task Add_PreCanceledCallStillOpensAndDisposesWithoutSaving()
    {
        var token = new CancellationToken(canceled: true);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Create().AddAsync("stable", Url, cancellationToken: token));

        Assert.Equal(token, error.CancellationToken);
        Assert.Equal(1, Assert.Single(_owners).DisposeCount);
        Assert.False(File.Exists(Path.Combine(_root.FullName, "repositories.yaml")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InFlightCancellationIsNotReportedAsAPartialFailure(bool update)
    {
        using var caller = new CancellationTokenSource();
        var operation = new RepositoryOperation(new OperationContextFactory(_options), () =>
            Open((_, token) =>
            {
                caller.Cancel();
                token.ThrowIfCancellationRequested();
                throw new InvalidOperationException("Expected caller cancellation.");
            }));
        await operation.AddAsync("stable", Url);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => update
            ? operation.UpdateAsync(caller.Token)
            : operation.SearchAsync("sample", Url, caller.Token));

        Assert.False(File.Exists(Path.Combine(_root.FullName, "stable-index.yaml")));
        Assert.Equal(2, _owners.Count);
        Assert.All(_owners, owner => Assert.Equal(1, owner.DisposeCount));
    }

    [Fact]
    public async Task Index_UsesRequestLimitsWithoutMutatingTheRequestOrOpeningARepository()
    {
        var operation = Create();
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => operation.IndexAsync((HelmRepoIndexRequest)null!));
        Assert.Equal(0, _options.Reads);
        var output = Path.Combine(_root.FullName, "custom.yaml");
        await File.WriteAllTextAsync(output, "unchanged");
        File.Copy(TestFixtures.ChartPath("builtins-1.2.3.tgz"), Path.Combine(_root.FullName, "builtins-1.2.3.tgz"));
        _options.Limits = new HelmChartArchiveLimits { MaxCompressedBytes = 1 };
        var request = new HelmRepoIndexRequest
        {
            DirectoryPath = _root.FullName, Url = Url, OutputPath = output, FailOnInvalidPackage = true
        };
        await Assert.ThrowsAsync<InvalidDataException>(() => operation.IndexAsync(request));
        Assert.Null(request.ArchiveLimits);
        Assert.Equal("unchanged", await File.ReadAllTextAsync(output));

        request.ArchiveLimits = HelmChartArchiveLimits.Default;
        Assert.Equal($"Index generated at: {output}", (await operation.IndexAsync(request)).StandardOutput);
        Assert.Contains(Url + "builtins-1.2.3.tgz", await File.ReadAllTextAsync(output));
        Assert.Equal(2, _options.Reads);
        Assert.Empty(_owners);
    }

    [Fact]
    public async Task Facade_IndexOverloadsKeepMergePathAfterTokenAndNeverOpenRepository()
    {
        var client = new HelmClient(_options,
            (_, _, _, _) => throw new InvalidOperationException("Unexpected cluster access."),
            _ => throw new InvalidOperationException("Unexpected repository."));
        var path = Path.Combine(_root.FullName, "index.yaml");
        var merge = Path.Combine(_root.FullName, "earlier.yaml");
        await File.WriteAllTextAsync(merge, Index);

        var initial = await client.RepoIndexAsync(_root.FullName, Url);
        Assert.Equal($"Index generated at: {path}", initial.StandardOutput);
        Assert.DoesNotContain("sample-1.2.3.tgz", await File.ReadAllTextAsync(path));
        var merged = await client.RepoIndexAsync(_root.FullName, Url, CancellationToken.None, merge);
        Assert.Equal(initial.StandardOutput, merged.StandardOutput);
        Assert.Contains("sample-1.2.3.tgz", await File.ReadAllTextAsync(path));
        Assert.Equal(2, _options.Reads);
    }

    private RepositoryOperation Create() => new(new OperationContextFactory(_options), () => Open());

    private HelmChartRepository Open(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage>? respond = null)
    {
        var owner = new Handler(respond ?? Respond);
        _owners.Add(owner);
        return new HelmChartRepository(new HelmRepositoryOptions
        {
            CacheDirectory = _root.FullName, ConfigDirectory = _root.FullName
        }, owner, _ => new Handler(respond ?? Respond));
    }

    private HttpResponseMessage Respond(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var host = request.RequestUri!.Host;
        _requests.Add((host, request.Headers.Authorization?.Scheme));
        if (host == "offline.test") throw new HttpRequestException("index unavailable");
        Assert.Equal(Url + "index.yaml", request.RequestUri.AbsoluteUri);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Index) };
    }

    private static string? SingleName(CommandResult result)
    {
        Assert.True(result.Succeeded, result.StandardError);
        using var document = JsonDocument.Parse(result.StandardOutput);
        return Assert.Single(document.RootElement.EnumerateArray()).GetProperty("name").GetString();
    }

    private sealed class Options : IHelmOptionsProvider
    {
        public int Reads { get; private set; }
        public HelmChartArchiveLimits? Limits { get; set; }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        {
            Reads++;
            return ValueTask.FromResult(new HelmExecutionOptions { ArchiveLimits = Limits });
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int DisposeCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            => Task.FromResult(respond(request, token));

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeCount++;
            base.Dispose(disposing);
        }
    }
}
