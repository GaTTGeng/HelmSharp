using System.Net;
using System.Security.Cryptography;
using HelmSharp.Action;
using HelmSharp.Chart;
using HelmSharp.Registry;
using HelmSharp.Repo;

namespace HelmSharp.Tests;

public sealed class ChartDistributionOperationTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("helmsharp-distribution-");
    private readonly Options _options = new();

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task RequestOverloads_RejectNullBeforeOptionsOrIo()
    {
        var operation = Create();
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => operation.PackageAsync((HelmPackageRequest)null!));
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => operation.PullAsync((HelmPullRequest)null!));
        Assert.Equal(0, _options.Reads);
    }

    [Fact]
    public async Task Package_OverridesOnlyArchivedMetadataAndDoesNotRequestOptions()
    {
        var chart = await MakeChartAsync();
        var destination = Path.Combine(_root.FullName, "packages");
        var path = Path.Combine(destination, "demo-2.0.1.tgz");
        var result = await Create().PackageAsync(chart, destination, "2.0.1", "5.1");

        Assert.Equal(0, _options.Reads);
        Assert.Equal($"Successfully packaged chart and saved it to: {path}", result.StandardOutput);
        var loaded = await HelmChartLoader.LoadAsync(path, default);
        Assert.Equal("2.0.1", loaded.Version);
        Assert.Equal("5.1", loaded.AppVersion);
        Assert.Equal("1.2.3+build.4", (await HelmChartLoader.LoadAsync(chart, default)).Version);
    }

    [Fact]
    public async Task Package_ReturnsDependencyFailureUnchangedBeforePacking()
    {
        using var caller = new CancellationTokenSource();
        var failure = new CommandResult { ExitCode = 7, StandardError = "dependency update stopped" };
        var operation = Create(update: (request, token) =>
        {
            Assert.Equal(_root.FullName, request.ChartPath);
            Assert.Equal(caller.Token, token);
            return Task.FromResult(failure);
        });

        var result = await operation.PackageAsync(new HelmPackageRequest
        {
            ChartPath = _root.FullName, Destination = _root.FullName, DependencyUpdate = true
        }, caller.Token);
        Assert.Same(failure, result);
        Assert.Empty(_root.GetFileSystemInfos());
    }

    [Fact]
    public async Task Facade_PackageWithUpdateUsesTheSameDependencyCommand()
    {
        var chart = await MakeChartAsync();
        await File.AppendAllTextAsync(Path.Combine(chart, "Chart.yaml"),
            "dependencies:\n  - name: missing\n    version: 1.0.0\n    repository: ''\n");
        var client = new HelmClient(_options,
            (_, _, _, _) => throw new InvalidOperationException("Unexpected cluster access."),
            _ => Repository(new Handler((_, _) => throw new InvalidOperationException("Unexpected network I/O."))));
        var direct = await client.DependencyUpdateAsync(chart);
        var packaged = await client.PackageAsync(new HelmPackageRequest
        {
            ChartPath = chart, Destination = _root.FullName, DependencyUpdate = true
        });

        Assert.False(direct.Succeeded);
        Assert.Contains("missing", direct.StandardError);
        Assert.Equal(direct.StandardError, packaged.StandardError);
        Assert.Equal(direct.ExitCode, packaged.ExitCode);
        Assert.Empty(_root.GetFiles("*.tgz"));
        Assert.Empty(Directory.GetDirectories(chart, ".helmsharp-dependency-*"));
    }

    [Fact]
    public async Task Package_PreCanceledFileReadDoesNotProduceArchive()
    {
        var token = new CancellationToken(true);
        var chart = await MakeChartAsync();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Create().PackageAsync(chart, _root.FullName, cancellationToken: token));
        Assert.Equal(token, error.CancellationToken);
        Assert.Empty(_root.GetFiles("*.tgz"));
    }

    [Fact]
    public async Task Pull_SelectsRequestedVersionAndUsesTheSuppliedDestination()
    {
        var bytes = await File.ReadAllBytesAsync(TestFixtures.ChartPath("builtins-1.2.3.tgz"));
        var handler = new Handler((request, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = request.RequestUri!.AbsolutePath switch
            {
                "/charts/index.yaml" => new StringContent("""
                    apiVersion: v1
                    entries:
                      builtins:
                      - name: builtins
                        version: 2.0.0
                        urls: [newer.tgz]
                      - name: builtins
                        version: 1.2.3
                        urls: [selected.tgz]
                    """),
                "/charts/selected.tgz" => new ByteArrayContent(bytes),
                _ => throw new InvalidOperationException("Unexpected request.")
            }
        });
        var destination = Path.Combine(_root.FullName, "pull");
        var result = await Create(handler).PullAsync("https://charts.test/charts/builtins", "1.2.3", destination);

        var path = Path.Combine(destination, "builtins-1.2.3.tgz");
        Assert.Equal($"Chart pulled to: {path}", result.StandardOutput);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(path));
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task Pull_CancellationDuringDownloadPropagatesAndDisposesRepository()
    {
        using var caller = new CancellationTokenSource();
        var handler = new Handler((_, token) =>
        {
            caller.Cancel();
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Expected caller cancellation.");
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Create(handler).PullAsync(
            "https://charts.test/demo.tgz", destination: _root.FullName, cancellationToken: caller.Token));
        Assert.Equal(1, handler.DisposeCount);
        Assert.Empty(_root.GetFiles("*.tgz"));
    }

    [Fact]
    public async Task Pull_RejectsConflictingOciTagBeforeDownload()
    {
        var handler = new Handler((_, _) => throw new InvalidOperationException("Unexpected download."));
        await Assert.ThrowsAsync<ArgumentException>("version", () => Create(handler).PullAsync(new HelmPullRequest
        {
            ChartReference = "oci://registry.test/team/demo:1.0.0", Version = "2.0.0", Destination = _root.FullName
        }));
        Assert.Equal(1, handler.DisposeCount);
    }

    [Theory]
    [InlineData("https://registry.test/team")]
    [InlineData("oci://registry.test/team:tag")]
    [InlineData("oci://registry.test/team@sha256:1111111111111111111111111111111111111111111111111111111111111111")]
    public async Task Push_RejectsUnsupportedDestinationsBeforeInputLookup(string destination)
    {
        var result = await Create().PushAsync("absent.tgz", destination);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal("Invalid OCI push destination.", result.StandardError);
        Assert.Equal(0, _options.Reads);
    }

    [Fact]
    public async Task Push_CancellationPrecedesDestinationValidation()
    {
        var token = new CancellationToken(true);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Create().PushAsync("absent.tgz", "invalid", token));
        Assert.Equal(token, error.CancellationToken);
        Assert.Equal(0, _options.Reads);
    }

    [Fact]
    public async Task Push_UnsupportedManifestIsACommandFailureAndDisposesClient()
    {
        var chart = await MakeChartAsync();
        var handler = new Handler((request, _) => new HttpResponseMessage(
            request.Method == HttpMethod.Head ? HttpStatusCode.OK : HttpStatusCode.UnsupportedMediaType));

        var result = await Create(handler).PushAsync(chart, "oci://registry.test/team");

        Assert.Equal(1, result.ExitCode);
        Assert.Equal("OCI registry request failed with HTTP 415.", result.StandardError);
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task Push_CancellationInFlightDisposesClientAndPreservesInput()
    {
        using var caller = new CancellationTokenSource();
        var chart = await MakeChartAsync();
        var handler = new Handler((_, token) =>
        {
            caller.Cancel();
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Expected caller cancellation.");
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Create(handler).PushAsync(chart, "oci://registry.test/team", caller.Token));
        Assert.Equal(1, handler.DisposeCount);
        Assert.True(File.Exists(Path.Combine(chart, "Chart.yaml")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Push_PublishesNormalizedTagAndLeavesCallerFilesIntact(bool useArchive)
    {
        var chart = await MakeChartAsync();
        var input = useArchive ? await HelmChartPackager.PackageAsync(chart, _root.FullName) : chart;
        if (useArchive) await File.WriteAllTextAsync(input + ".prov", "provenance");
        var heads = 0;
        Task<byte[]>? manifest = null;
        var handler = new Handler((request, _) =>
        {
            if (request.Method == HttpMethod.Head)
            {
                heads++;
                return new HttpResponseMessage(HttpStatusCode.OK);
            }
            Assert.Equal(HttpMethod.Put, request.Method);
            Assert.Equal("/v2/team/demo/manifests/1.2.3_build.4", request.RequestUri!.AbsolutePath);
            manifest = request.Content!.ReadAsByteArrayAsync();
            return new HttpResponseMessage(HttpStatusCode.Created);
        });

        var result = await Create(handler).PushAsync(input, "oci://registry.test/team");

        Assert.True(result.Succeeded, result.StandardError);
        Assert.Equal(useArchive ? 3 : 2, heads);
        Assert.NotNull(manifest);
        var digest = "sha256:" + Convert.ToHexString(SHA256.HashData(await manifest)).ToLowerInvariant();
        Assert.Equal($"Pushed: oci://registry.test/team/demo:1.2.3_build.4\nDigest: {digest}\nResolved: oci://registry.test/team/demo@{digest}",
            result.StandardOutput);
        Assert.Equal(1, handler.DisposeCount);
        Assert.True(File.Exists(Path.Combine(chart, "Chart.yaml")));
        Assert.Equal(useArchive ? 1 : 0, _root.GetFiles("*.tgz").Length);
        if (useArchive) Assert.Equal("provenance", await File.ReadAllTextAsync(input + ".prov"));
    }

    private async Task<string> MakeChartAsync()
    {
        var path = _root.CreateSubdirectory("source").FullName;
        await File.WriteAllTextAsync(Path.Combine(path, "Chart.yaml"), "apiVersion: v2\nname: demo\nversion: 1.2.3+build.4\n");
        return path;
    }

    private ChartDistributionOperation Create(Handler? handler = null,
        Func<HelmDependencyUpdateRequest, CancellationToken, Task<CommandResult>>? update = null)
        => new(new OperationContextFactory(_options),
            _ => Repository(handler ?? throw new InvalidOperationException("Unexpected repository.")),
            update ?? ((_, _) => throw new InvalidOperationException("Unexpected dependency update.")),
            _ => new OciRegistryClient(handler ?? throw new InvalidOperationException("Unexpected registry."),
                credentialProvider: new InMemoryRegistryCredentialStore(), disposeHandler: true));

    private HelmChartRepository Repository(Handler handler)
        => new(new HelmRepositoryOptions
        {
            CacheDirectory = _root.FullName,
            ConfigDirectory = _root.FullName,
            RegistryCredentialProvider = new InMemoryRegistryCredentialStore()
        }, handler);

    private sealed class Options : IHelmOptionsProvider
    {
        public int Reads { get; private set; }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        {
            Reads++;
            return ValueTask.FromResult(new HelmExecutionOptions());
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
