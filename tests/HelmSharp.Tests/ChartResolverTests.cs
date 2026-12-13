using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.Chart;
using HelmSharp.Registry;
using HelmSharp.Repo;

namespace HelmSharp.Tests;

public sealed class ChartResolverTests : IDisposable
{
    private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Charts");
    private static readonly string Archive = Path.Combine(Fixtures, "builtins-1.2.3.tgz");
    private readonly DirectoryInfo _cache = Directory.CreateTempSubdirectory("helmsharp-resolve-");

    public void Dispose() => _cache.Delete(recursive: true);

    [Theory]
    [InlineData("builtins")]
    [InlineData("builtins-1.2.3.tgz")]
    public async Task LocalInput_PreservesPathAndLoadsWithoutRepository(string fixture)
    {
        var path = Path.Combine(Fixtures, ".", fixture);
        var resolver = LocalResolver();
        var options = new HelmExecutionOptions();
        Assert.Equal(path, await resolver.ResolvePathAsync(path, "9.9.9", options, default));
        var chart = await resolver.ResolveAndLoadAsync(path, "9.9.9", options, default);
        Assert.Equal("builtins", chart.Name);
        Assert.Equal("1.2.3", chart.Version);
    }

    [Fact]
    public async Task PassThrough_DoesNotCheckCancellationBeforeIo()
    {
        var resolver = LocalResolver();
        var canceled = new CancellationToken(true);
        foreach (var input in new[] { Archive, "stable/builtins", "unresolved", "file:///values" })
            Assert.Equal(input, await resolver.ResolvePathAsync(input, null, new HelmExecutionOptions(), canceled));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => resolver.LoadAsync(Archive, canceled));
    }

    [Fact]
    public async Task Load_UsesCurrentArchiveBudgetRatherThanResolutionOptions()
    {
        var resolver = LocalResolver(new HelmExecutionOptions
        {
            ArchiveLimits = new HelmChartArchiveLimits { MaxCompressedBytes = 1 }
        });
        var error = await Assert.ThrowsAsync<ChartArchiveLimitExceededException>(
            () => resolver.ResolveAndLoadAsync(Archive, null, new HelmExecutionOptions(), default));
        Assert.Equal(ChartArchiveLimitKind.CompressedBytes, error.Limit);
    }

    [Fact]
    public async Task Load_MissingChartMetadataRetainsLoaderDiagnostic()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => LocalResolver().LoadAsync(_cache.FullName, default));
        Assert.Equal($"Chart.yaml was not found in chart {_cache.FullName}.", error.Message);
    }

    [Theory]
    [InlineData("http://repo.test/charts/builtins", "1.2.3", "/charts/selected.tgz")]
    [InlineData("HTTPS://repo.test/charts/builtins", null, "/charts/latest.tgz")]
    [InlineData("https://repo.test/direct.tgz", null, "/direct.tgz")]
    public async Task Http_UsesRequestedVersionAndDisposesBeforeLoad(string reference, string? version, string archivePath)
    {
        var bytes = await File.ReadAllBytesAsync(Archive);
        var handler = new ProbeHandler((path, _) =>
            path.EndsWith("/index.yaml", StringComparison.Ordinal) ? IndexResponse() : Bytes(bytes));
        using var caller = new CancellationTokenSource();
        var reads = 0;
        var contexts = new OperationContextFactory(new Provider(token =>
        {
            Assert.Equal(caller.Token, token);
            Assert.Equal(1, handler.DisposeCount);
            reads++;
            return new HelmExecutionOptions();
        }));
        var resolver = new ChartResolver(contexts, options => Repository(options, handler));

        var chart = await resolver.ResolveAndLoadAsync(reference, version, new HelmExecutionOptions(), caller.Token);

        Assert.Equal("builtins", chart.Name);
        Assert.Equal(1, reads);
        Assert.Equal(1, handler.DisposeCount);
        string[] expected = archivePath == "/direct.tgz" ? [archivePath] : ["/charts/index.yaml", archivePath];
        Assert.Equal(expected, handler.Paths);
    }

    [Fact]
    public async Task HttpPrefixWithoutScheme_LeavesFinalDecisionToRepository()
    {
        var handler = new ProbeHandler((_, _) => throw new InvalidOperationException("Unexpected download."));
        var resolver = new ChartResolver(new OperationContextFactory(new Provider(_ => new HelmExecutionOptions())), options =>
        {
            Assert.IsType<DefaultRegistryCredentialProvider>(options!.RegistryCredentialProvider);
            return Repository(options, handler);
        });
        const string input = "http-mirror/builtins";
        Assert.Equal(input, await resolver.ResolvePathAsync(input, null, new HelmExecutionOptions(), default));
        Assert.Empty(handler.Paths);
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task Http_MissingVersionDisposesRepositoryAndDoesNotLoad()
    {
        var handler = new ProbeHandler((_, _) => IndexResponse());
        var resolver = RemoteResolver(handler);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            resolver.ResolveAndLoadAsync("https://repo.test/charts/builtins", "4.0.0", new HelmExecutionOptions(), default));
        Assert.Contains("version constraint '4.0.0'", error.Message);
        Assert.Equal("/charts/index.yaml", Assert.Single(handler.Paths));
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task Http_InFlightCancellationPropagatesAndDisposesRepository()
    {
        using var caller = new CancellationTokenSource();
        var handler = new ProbeHandler((_, token) =>
        {
            caller.Cancel();
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Caller cancellation did not reach the repository.");
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            RemoteResolver(handler).ResolveAndLoadAsync("https://repo.test/chart.tgz", null, new HelmExecutionOptions(), caller.Token));
        Assert.Single(handler.Paths);
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task Oci_UsesExistingTransportWithRequestedTagAndCallerOptions()
    {
        static string Digest(byte[] data) => "sha256:" + Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
        var archive = await File.ReadAllBytesAsync(Archive);
        var config = """{"name":"builtins","version":"1.2.3","apiVersion":"v2"}"""u8.ToArray();
        var manifest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 2,
            mediaType = OciChartContentValidator.ManifestType,
            config = new { mediaType = OciChartContentValidator.ConfigType, digest = Digest(config), size = config.Length },
            layers = new[] { new { mediaType = OciChartContentValidator.ChartType, digest = Digest(archive), size = archive.Length } }
        });
        const string root = "/v2/team/builtins";
        var handler = new ProbeHandler((path, _) =>
        {
            if (path == $"{root}/manifests/1.2.3")
                return Bytes(manifest, OciChartContentValidator.ManifestType);
            if (path == $"{root}/blobs/{Digest(config)}") return Bytes(config);
            if (path == $"{root}/blobs/{Digest(archive)}") return Bytes(archive);
            throw new InvalidOperationException(path);
        });
        var settings = new HelmExecutionOptions
        {
            ArchiveLimits = new HelmChartArchiveLimits(),
            RegistryCredentialStore = new InMemoryRegistryCredentialStore(),
            OciRegistryTransportOptions = new OciRegistryTransportOptions { UseProxy = false }
        };
        var resolver = new ChartResolver(new OperationContextFactory(new Provider(_ => settings)), options =>
        {
            Assert.NotNull(options);
            Assert.Same(settings.ArchiveLimits, options.ArchiveLimits);
            Assert.Same(settings.OciRegistryTransportOptions, options.OciTransportOptions);
            Assert.Same(settings.RegistryCredentialStore, options.RegistryCredentialProvider);
            return Repository(options, handler);
        });

        var chart = await resolver.ResolveAndLoadAsync("oci://registry.test/team/builtins", "1.2.3", settings, default);
        Assert.Equal("builtins", chart.Name);
        Assert.Equal("1.2.3", chart.Version);
        Assert.Equal(3, handler.Paths.Count);
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task Oci_ConflictingTagRetainsVersionErrorAndDoesNotDownload()
    {
        var handler = new ProbeHandler((_, _) => throw new InvalidOperationException("Unexpected download."));
        var resolver = RemoteResolver(handler);
        await Assert.ThrowsAsync<ArgumentException>("version", () => resolver.ResolvePathAsync(
            "oci://registry.test/team/builtins:1.0.0", "1.2.3", new HelmExecutionOptions(), default));
        Assert.Empty(handler.Paths);
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task TemplateWithNotes_DoesNotAddRemoteResolution()
    {
        var reads = 0;
        var client = new HelmClient(new Provider(_ => ++reads == 1
                ? new HelmExecutionOptions()
                : throw new InvalidOperationException("load options")),
            (_, _, _, _) => throw new InvalidOperationException("Unexpected cluster access."),
            _ => throw new InvalidOperationException("Unexpected repository access."));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.TemplateWithNotesAsync(new HelmTemplateRequest { Chart = "https://repo.test/chart.tgz", ReleaseName = "test" }));
        Assert.Equal("load options", error.Message);
        Assert.Equal(2, reads);
    }

    private static ChartResolver LocalResolver(HelmExecutionOptions? options = null)
        => new(new OperationContextFactory(new Provider(_ => options ?? new HelmExecutionOptions())),
            _ => throw new InvalidOperationException("Unexpected repository access."));

    private ChartResolver RemoteResolver(ProbeHandler handler)
        => new(new OperationContextFactory(new Provider(_ => throw new InvalidOperationException("Unexpected load."))),
            options => Repository(options, handler));

    private HelmChartRepository Repository(HelmRepositoryOptions? options, ProbeHandler handler)
        => new(new HelmRepositoryOptions
        {
            CacheDirectory = _cache.FullName,
            ConfigDirectory = _cache.FullName,
            ArchiveLimits = options!.ArchiveLimits,
            OciTransportOptions = options.OciTransportOptions,
            RegistryCredentialProvider = options.RegistryCredentialProvider
        }, handler);

    private static HttpResponseMessage Bytes(byte[] bytes, string? mediaType = null)
    {
        var content = new ByteArrayContent(bytes);
        if (mediaType is not null) content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private static HttpResponseMessage IndexResponse() => new(HttpStatusCode.OK)
    {
        Content = new StringContent("""
            apiVersion: v1
            entries:
              builtins:
              - name: builtins
                version: 2.0.0
                urls: [latest.tgz]
              - name: builtins
                version: 1.2.3
                urls: [selected.tgz]
            """)
    };

    private sealed class Provider(Func<CancellationToken, HelmExecutionOptions> read) : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(read(cancellationToken));
    }

    private sealed class ProbeHandler(Func<string, CancellationToken, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];
        public int DisposeCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Paths.Add(path);
            return Task.FromResult(respond(path, cancellationToken));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeCount++;
            base.Dispose(disposing);
        }
    }
}
