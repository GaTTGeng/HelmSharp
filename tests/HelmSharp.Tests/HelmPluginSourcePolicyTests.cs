using System.Net;
using System.Xml.Linq;
using HelmSharp.Action;

namespace HelmSharp.Tests;

public sealed class HelmPluginSourcePolicyTests : IDisposable
{
    private const string Host = "packages.example.org";
    private const string Source = "https://packages.example.org/releases/demo";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "helmsharp-policy", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task OriginalEntryPoints_KeepTheirSignaturesAndTrustedLocalDirectories()
    {
        var type = typeof(HelmPluginManager);
        var constructor = type.GetConstructor([typeof(string)]);
        Assert.NotNull(constructor);
        Assert.True(constructor.GetParameters()[0].IsOptional);
        var install = type.GetMethod(nameof(HelmPluginManager.InstallAsync),
            [typeof(string), typeof(string), typeof(CancellationToken)]);
        Assert.NotNull(install);
        Assert.Equal(typeof(Task<string>), install.ReturnType);
        Assert.True(install.GetParameters()[2].IsOptional);

        var source = Path.Combine(_root, "source");
        Directory.CreateDirectory(Path.Combine(source, "nested"));
        await File.WriteAllTextAsync(Path.Combine(source, "nested", "notes.txt"), "local fixture");

        var manager = new HelmPluginManager(Path.Combine(_root, "legacy"));
        var installed = await manager.InstallAsync("demo", source, default);
        Assert.Equal("local fixture", await File.ReadAllTextAsync(Path.Combine(installed, "nested", "notes.txt")));

        var restricted = new HelmPluginManager(Path.Combine(_root, "restricted"),
            new HelmPluginInstallOptions { AllowedHosts = [Host] });
        await Assert.ThrowsAsync<InvalidOperationException>(() => restricted.InstallAsync("demo", source));
        Assert.Empty(restricted.List());

        var local = new HelmPluginManager(Path.Combine(_root, "local"),
            new HelmPluginInstallOptions { AllowedHosts = [], AllowLocalDirectories = true });
        Assert.True(File.Exists(Path.Combine(await local.InstallAsync("demo", source), "plugin.json")));
    }

    [Fact]
    public void PublicXml_DescribesTheSourceAndExecutionTrustBoundary()
    {
        var xml = XDocument.Load(Path.ChangeExtension(typeof(HelmPluginManager).Assembly.Location, ".xml"));
        var members = xml.Descendants("member").ToDictionary(m => m.Attribute("name")!.Value, m => m.Value);
        const string manager = "M:HelmSharp.Action.HelmPluginManager.";
        Assert.Contains("HTTPS by default", members[manager + "InstallAsync(System.String,System.String,System.Threading.CancellationToken)"]);
        var execution = members[manager + "RunAsync(System.String,System.String[],System.Threading.CancellationToken)"];
        Assert.Contains("OS privileges", execution);
        Assert.Contains("sandbox", execution);
        Assert.Contains("single-hop", members["P:HelmSharp.Action.HelmPluginInstallOptions.HttpMessageHandler"]);
    }

    [Theory]
    [InlineData("http://packages.example.org/releases/demo")]
    [InlineData("ftp://packages.example.org/releases/demo")]
    [InlineData("https://mirror.example.org/releases/demo")]
    [InlineData("https://packages.example.org/other/demo")]
    public async Task DeniedSource_NeverReachesTransportOrCreatesAnInstall(string source)
    {
        using var handler = new RecordingHandler(_ => Text());
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            AllowedHosts = [Host],
            IsRemoteSourceAllowed = uri => uri.AbsolutePath.StartsWith("/releases/", StringComparison.Ordinal),
            HttpMessageHandler = handler
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.InstallAsync("demo", source));

        Assert.Empty(handler.Requests);
        Assert.Empty(manager.List());
    }

    [Fact]
    public async Task EmptyHostList_DeniesEvenWhenThePolicyWouldAllow()
    {
        using var handler = new RecordingHandler(_ => Text());
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            AllowedHosts = [],
            IsRemoteSourceAllowed = _ => true,
            HttpMessageHandler = handler
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.InstallAsync("demo", Source));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task RelativeAndAbsoluteRedirects_UseTheSameHostSnapshotAndPolicy()
    {
        var hosts = new[] { "PACKAGES.EXAMPLE.ORG", "mirror.example.org" };
        var approved = new List<Uri>();
        using var handler = new RecordingHandler(uri => uri.AbsolutePath switch
        {
            "/releases/demo" => Redirect("current"),
            "/releases/current" => Redirect("https://mirror.example.org/stable"),
            _ => Text()
        });
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            AllowedHosts = hosts,
            IsRemoteSourceAllowed = uri => { approved.Add(uri); return true; },
            HttpMessageHandler = handler
        });
        hosts[1] = "other.example.org";

        var path = await manager.InstallAsync("demo", Source);

        Assert.Equal(new[] { Source, "https://packages.example.org/releases/current", "https://mirror.example.org/stable" },
            handler.Requests.Select(uri => uri.AbsoluteUri));
        Assert.Equal(approved, handler.Requests);
        Assert.Equal("text fixture", await File.ReadAllTextAsync(Path.Combine(path, "plugin.sh")));
        Assert.False(handler.Disposed);
    }

    [Theory]
    [InlineData("https://mirror.example.org/releases/demo")]
    [InlineData("/other/demo")]
    [InlineData("http://packages.example.org/releases/demo")]
    public async Task DeniedRedirect_StopsAfterFirstHopEvenWhenHttpWasEnabled(string target)
    {
        using var handler = new RecordingHandler(_ => Redirect(target));
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            AllowedHosts = [Host],
            AllowInsecureHttp = true,
            IsRemoteSourceAllowed = uri => uri.AbsolutePath.StartsWith("/releases/", StringComparison.Ordinal),
            HttpMessageHandler = handler
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.InstallAsync("demo", Source));

        Assert.Equal(new Uri(Source), Assert.Single(handler.Requests));
        Assert.Empty(manager.List());
    }

    [Fact]
    public async Task Http_RequiresExplicitOptInAndStillChecksTheHost()
    {
        using var handler = new RecordingHandler(_ => Text());
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            AllowedHosts = [Host],
            AllowInsecureHttp = true,
            HttpMessageHandler = handler
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            manager.InstallAsync("demo", "http://mirror.example.org/releases/demo"));
        await manager.InstallAsync("demo", "http://packages.example.org/releases/demo");

        Assert.Equal(Host, Assert.Single(handler.Requests).Host);
    }

    [Fact]
    public async Task RedirectWithoutLocation_DoesNotInstallTheResponse()
    {
        using var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.TemporaryRedirect));
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions { HttpMessageHandler = handler });
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.InstallAsync("demo", Source));
        Assert.Single(handler.Requests);
        Assert.Empty(manager.List());
    }

    [Fact]
    public async Task RedirectCountIsBounded()
    {
        using var handler = new RecordingHandler(_ => Redirect("/releases/current"));
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions { HttpMessageHandler = handler });
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.InstallAsync("demo", Source));
        Assert.Equal(6, handler.Requests.Count);
        Assert.Empty(manager.List());
    }

    [Fact]
    public async Task CancelledOrUnsuccessfulRequests_DoNotReserveTheName()
    {
        using var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions { HttpMessageHandler = handler });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            manager.InstallAsync("demo", Source, new CancellationToken(canceled: true)));
        Assert.Empty(handler.Requests);
        await Assert.ThrowsAsync<HttpRequestException>(() => manager.InstallAsync("demo", Source));
        Assert.Single(handler.Requests);
        Assert.Empty(manager.List());
    }

    [Fact]
    public void AutomaticRedirectsMustBeDisabledOnStandardHandlers()
    {
        using var handler = new HttpClientHandler { UseCookies = false };
        Assert.Throws<ArgumentException>(() =>
            new HelmPluginManager(_root, new HelmPluginInstallOptions { HttpMessageHandler = handler }));

        handler.AllowAutoRedirect = false;
        _ = new HelmPluginManager(_root, new HelmPluginInstallOptions { HttpMessageHandler = handler });
    }

    private static HttpResponseMessage Redirect(string location) =>
        new(HttpStatusCode.Found) { Headers = { Location = new Uri(location, UriKind.RelativeOrAbsolute) } };

    private static HttpResponseMessage Text() => new(HttpStatusCode.OK) { Content = new StringContent("text fixture") };

    private sealed class RecordingHandler(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];
        public bool Disposed { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Null(request.Headers.Authorization);
            Assert.False(request.Headers.Contains("Cookie"));
            var uri = Assert.IsType<Uri>(request.RequestUri);
            Requests.Add(uri);
            return Task.FromResult(respond(uri));
        }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}
