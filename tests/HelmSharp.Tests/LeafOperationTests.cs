using System.Net;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.Registry;

namespace HelmSharp.Tests;

public sealed class LeafOperationTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("helmsharp-leaf-");
    private readonly Options _options = new();

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task Registry_CancellationPrecedesOptionsAndValidation()
    {
        var registry = new RegistryOperation(new OperationContextFactory(_options));
        var token = new CancellationToken(canceled: true);

        var login = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => registry.LoginAsync("", "", "", token));
        var logout = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => registry.LogoutAsync("", token));

        Assert.Equal(token, login.CancellationToken);
        Assert.Equal(token, logout.CancellationToken);
        Assert.Equal(0, _options.Reads);
    }

    [Fact]
    public async Task Registry_InvalidPathIsACommandFailureBeforeHostValidation()
    {
        _options.Current = Settings("  ");
        var registry = new RegistryOperation(new OperationContextFactory(_options));

        var login = await registry.LoginAsync("", "", "");
        var logout = await registry.LogoutAsync("");

        Assert.Equal(1, login.ExitCode);
        Assert.Equal(1, logout.ExitCode);
        Assert.StartsWith("Registry config path cannot be empty or whitespace.", login.StandardError);
        Assert.Equal(login.StandardError, logout.StandardError);
        Assert.Equal(2, _options.Reads);
    }

    [Fact]
    public async Task Registry_ProviderFailureStillPropagatesOutsideThePathCheck()
    {
        var registry = new RegistryOperation(new OperationContextFactory(_options));

        await Assert.ThrowsAsync<ArgumentException>(() => registry.LoginAsync("", "", ""));
        await Assert.ThrowsAsync<ArgumentException>(() => registry.LogoutAsync(""));

        Assert.Equal(2, _options.Reads);
    }

    [Fact]
    public async Task Registry_FacadeAndOperationUseOnlyTheCurrentStoreAndMetadataFile()
    {
        var first = Settings(Path.Combine(_root.FullName, "first.json"));
        var other = Settings(Path.Combine(_root.FullName, "other.json"));
        var registry = new RegistryOperation(new OperationContextFactory(_options));
        IHelmRegistryClient client = new HelmClient(_options);
        const string host = "example.test:5000";
        _options.Current = first;

        var login = await registry.LoginAsync("https://EXAMPLE.test:5000/", "fixture", "unused");
        Assert.Equal($"Login Succeeded for: https://{host}", login.StandardOutput);
        Assert.NotNull(await first.RegistryCredentialStore!.GetAsync(host, CancellationToken.None));
        using var metadata = JsonDocument.Parse(await File.ReadAllTextAsync(first.RegistryConfigPath!));
        Assert.Empty(metadata.RootElement.GetProperty("auths").GetProperty(host).EnumerateObject());

        _options.Current = other;
        Assert.Equal($"Not logged in to: https://{host}", (await registry.LogoutAsync(host)).StandardOutput);
        Assert.False(File.Exists(other.RegistryConfigPath));
        Assert.NotNull(await first.RegistryCredentialStore.GetAsync(host, CancellationToken.None));

        _options.Current = first;
        var logout = await client.RegistryLogoutAsync(host);
        Assert.Equal($"Removed login credentials for: https://{host}", logout.StandardOutput);
        Assert.Null(await first.RegistryCredentialStore.GetAsync(host, CancellationToken.None));
        Assert.Equal(3, _options.Reads);
    }

    [Fact]
    public async Task Hub_EscapesQueryAndReturnsUnmodifiedContentWithoutOwningTheClient()
    {
        const string payload = " { \"packages\": [] }\n";
        var handler = new Handler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(payload)
        });
        using (var http = new HttpClient(handler))
        {
            var operation = new HubSearchOperation(http);
            var result = await operation.SearchAsync("a +/?&#");
            Assert.Equal(0, result.ExitCode);
            Assert.Equal(payload, result.StandardOutput);
            Assert.Equal("https://artifacthub.io/api/v1/packages/search?kind=0&offset=0&limit=20&ts_query=a%20%2B%2F%3F%26%23",
                Assert.Single(handler.Requests));
            Assert.Equal(payload, (await operation.SearchAsync("again")).StandardOutput);
            Assert.Equal(0, handler.DisposeCount);
        }
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task Hub_QueryArgumentFailurePrecedesHttpErrorHandling()
    {
        var handler = new Handler((_, _) => throw new InvalidOperationException("Unexpected request."));
        using var http = new HttpClient(handler);
        var operation = new HubSearchOperation(http);
        IHelmHubSearch client = new HelmClient(_options);

        await Assert.ThrowsAsync<ArgumentNullException>(() => operation.SearchAsync(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => client.SearchHubAsync(null!));
        Assert.Empty(handler.Requests);
        Assert.Equal(0, _options.Reads);
    }

    [Fact]
    public async Task Hub_TransportFailureIsACommandResult()
    {
        var handler = new Handler((_, _) => throw new HttpRequestException("offline"));
        using var http = new HttpClient(handler);

        var result = await new HubSearchOperation(http).SearchAsync("chart");

        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.StandardOutput);
        Assert.Equal("Failed to search hub: offline", result.StandardError);
    }

    [Fact]
    public async Task Hub_CancellationDuringRequestIsAlsoACommandFailure()
    {
        using var caller = new CancellationTokenSource();
        var handler = new Handler((_, token) =>
        {
            caller.Cancel();
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Expected caller cancellation.");
        });
        using var http = new HttpClient(handler);

        var result = await new HubSearchOperation(http).SearchAsync("chart", caller.Token);

        Assert.Single(handler.Requests);
        Assert.True(caller.IsCancellationRequested);
        Assert.Equal(1, result.ExitCode);
        Assert.StartsWith("Failed to search hub: ", result.StandardError);
        Assert.Equal(0, handler.DisposeCount);
    }

    [Fact]
    public async Task Environment_ReadsSettingsPerCallAndPreservesEmptyValuesAndFinalNewline()
    {
        var settings = new Dictionary<string, string>();
        var operation = new EnvironmentOperation(name => settings.GetValueOrDefault(name));
        var defaults = await operation.EnvAsync(new CancellationToken(canceled: true));
        Assert.Equal(string.Join(Environment.NewLine,
            "HELM_DRIVER=secret",
            "HELM_NAMESPACE=default",
            "HELM_KUBECONFIG=~/.kube/config",
            "HELM_CONFIG_HOME=~/.config/helm",
            "HELM_CACHE_HOME=~/.cache/helm",
            "HELM_DATA_HOME=~/.local/share/helm", ""), defaults.StandardOutput);

        settings["HELM_NAMESPACE"] = "sample";
        settings["HELM_KUBECONFIG"] = "";
        settings["HELM_CONFIG_HOME"] = "config";
        settings["HELM_CACHE_HOME"] = "cache";
        settings["HELM_DATA_HOME"] = "data";
        var changed = await operation.EnvAsync();
        Assert.Equal(string.Join(Environment.NewLine,
            "HELM_DRIVER=secret",
            "HELM_NAMESPACE=sample",
            "HELM_KUBECONFIG=",
            "HELM_CONFIG_HOME=config",
            "HELM_CACHE_HOME=cache",
            "HELM_DATA_HOME=data", ""), changed.StandardOutput);
    }

    [Fact]
    public async Task Version_StaticAndFacadeReturnTheAssemblyVersionWithoutReadingOptions()
    {
        var token = new CancellationToken(canceled: true);
        IHelmMetadataClient client = new HelmClient(_options);
        var expected = $"HelmSharp {typeof(HelmClient).Assembly.GetName().Version!.ToString(3)}";

        Assert.Equal(expected, (await EnvironmentOperation.VersionAsync(token)).StandardOutput);
        Assert.Equal(expected, (await client.VersionAsync(token)).StandardOutput);
        Assert.Equal(0, _options.Reads);
    }

    private static HelmExecutionOptions Settings(string path) => new()
    {
        RegistryConfigPath = path,
        RegistryCredentialStore = new InMemoryRegistryCredentialStore()
    };

    private sealed class Options : IHelmOptionsProvider
    {
        public int Reads { get; private set; }
        public HelmExecutionOptions? Current { get; set; }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        {
            Reads++;
            return ValueTask.FromResult(Current ?? throw new ArgumentException("No settings configured."));
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        public int DisposeCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.OriginalString);
            return Task.FromResult(respond(request, cancellationToken));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeCount++;
            base.Dispose(disposing);
        }
    }
}
