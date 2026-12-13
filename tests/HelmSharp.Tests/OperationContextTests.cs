using System.Net;
using System.Text;
using HelmSharp.Action;
using k8s;

namespace HelmSharp.Tests;

public class OperationContextTests
{
    [Fact]
    public void Constructors_KeepNullGuardOrderAndParameterNames()
    {
        var provider = new OptionsProvider(_ => new HelmExecutionOptions());
        Assert.Throws<ArgumentNullException>("optionsProvider", () => new HelmClient(null!));
        Assert.Throws<ArgumentNullException>("createKubernetesClientAsync", () => new HelmClient(provider, null!));
        Assert.Throws<ArgumentNullException>("createChartRepository",
            () => new HelmClient(provider, (_, _, _, _) => throw new InvalidOperationException(), null!));
    }

    [Fact]
    public async Task Context_UsesPerCallOptionsAndResolvesOverridesAtPointOfUse()
    {
        var settings = new HelmExecutionOptions { DefaultNamespace = "configured", TimeoutSeconds = 23 };
        using var caller = new CancellationTokenSource();
        var factory = new OperationContextFactory(new OptionsProvider(token =>
            token == caller.Token ? settings : new HelmExecutionOptions()));

        var first = await factory.CreateAsync(caller.Token);
        var second = await factory.CreateAsync(CancellationToken.None);

        Assert.Same(settings, first.Options);
        Assert.Equal("default", second.ResolveNamespace(null));
        Assert.Equal("configured", first.ResolveNamespace(null));
        Assert.Equal("explicit", first.ResolveNamespace("explicit"));
        Assert.Equal("", first.ResolveNamespace(""));
        Assert.Equal(23, first.ResolveTimeout(null));
        Assert.Equal(12, first.ResolveTimeout(12));
        Assert.Equal(12, first.ResolveUninstallHookTimeout(12));
        settings.TimeoutSeconds = 37;
        Assert.Equal(37, first.ResolveUninstallHookTimeout(0));
        Assert.Equal(0, first.ResolveTimeout(0));
        Assert.Equal(37, first.ResolveTimeout(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-1)]
    public void OptionalTimeout_DisabledBorrowsOriginalCallerToken(int? seconds)
    {
        using var caller = new CancellationTokenSource();
        using var scope = OperationTimeout.StartIfPositive(caller.Token, seconds);
        Assert.Equal(caller.Token, scope.Token);
        caller.Cancel();
        Assert.True(scope.Token.IsCancellationRequested);
        Assert.False(scope.HasTimedOut);
    }

    [Fact]
    public void LinkedTimeout_IsolatedAcrossCallsAndUnlinkedOnDispose()
    {
        using var caller = new CancellationTokenSource();
        using var active = OperationTimeout.Start(caller.Token, 60);
        CancellationToken finished;
        using (var other = OperationTimeout.StartIfPositive(caller.Token, 60))
        {
            finished = other.Token;
            Assert.NotEqual(finished, active.Token);
        }

        caller.Cancel();
        Assert.True(active.Token.IsCancellationRequested);
        Assert.False(active.HasTimedOut);
        Assert.False(finished.IsCancellationRequested);
    }

    [Fact]
    public async Task LifecycleTimeout_ConfiguredZeroStillStartsTimerWithoutCancelingCaller()
    {
        using var caller = new CancellationTokenSource();
        using var scope = OperationTimeout.Start(caller.Token, 0);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = scope.Token.Register(() => canceled.SetResult());
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(scope.HasTimedOut);
        Assert.False(caller.IsCancellationRequested);
    }

    [Fact]
    public async Task Uninstall_TimeoutCoversOptionsReadAndIsDisposedOnProviderFailure()
    {
        using var caller = new CancellationTokenSource();
        CancellationToken seen = default;
        var client = new HelmClient(new OptionsProvider(token =>
        {
            seen = token;
            throw new InvalidOperationException("options");
        }));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => client.UninstallAsync(
            new HelmUninstallRequest { ReleaseName = "app", TimeoutSeconds = 60 }, caller.Token));
        Assert.Equal("options", error.Message);
        Assert.True(seen.CanBeCanceled);
        Assert.NotEqual(caller.Token, seen);
        caller.Cancel();
        Assert.False(seen.IsCancellationRequested);
    }

    [Fact]
    public async Task Uninstall_ConvenienceOverloadKeepsBothProviderReadsAndFirstRequestDefaults()
    {
        var first = new HelmExecutionOptions
        {
            DefaultNamespace = "first", KubeConfigPath = "path", KubeConfigContent = "content"
        };
        var second = new HelmExecutionOptions { DefaultNamespace = "second" };
        using var caller = new CancellationTokenSource();
        var reads = 0;
        var handler = new ProbeHandler();
        var client = new HelmClient(new OptionsProvider(token =>
        {
            Assert.Equal(caller.Token, token);
            return ++reads == 1 ? first : second;
        }), (options, path, content, token) =>
        {
            Assert.Same(second, options);
            Assert.Equal(first.KubeConfigPath, path);
            Assert.Equal(first.KubeConfigContent, content);
            Assert.Equal(caller.Token, token);
            return Task.FromResult(CreateClient(handler));
        });

        var result = await client.UninstallAsync("app", cancellationToken: caller.Token);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal(2, reads);
        Assert.NotEmpty(handler.Paths);
        Assert.All(handler.Paths, path => Assert.Equal("/api/v1/namespaces/first/secrets", path));
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task KubernetesFactory_ChecksContentBeforePathAndRequestBeforeConfiguredSource()
    {
        static string Config(string name) => $$"""
            apiVersion: v1
            kind: Config
            current-context: test
            contexts:
            - name: test
              context:
                cluster: test
                user: local
            clusters:
            - name: test
              cluster:
                server: https://{{name}}.test
            users:
            - name: local
              user:
                token: placeholder
            """;

        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, Config("file"));
            var options = new HelmExecutionOptions { KubeConfigContent = Config("configured"), KubeConfigPath = path + ".missing" };
            using var requested = await KubernetesClientFactory.CreateAsync(options, path, Config("request"), default);
            using var configured = await KubernetesClientFactory.CreateAsync(options, path, null, default);
            using var fromPath = await KubernetesClientFactory.CreateAsync(options, path, " ", default);
            Assert.Equal("request.test", requested.BaseUri.Host);
            Assert.Equal("configured.test", configured.BaseUri.Host);
            Assert.Equal("file.test", fromPath.BaseUri.Host);

            var canceled = new CancellationToken(true);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => KubernetesClientFactory.CreateAsync(options, null, " ", canceled));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Session_DisposesClientOnceWhenStoreConstructionFails()
    {
        var handler = new ProbeHandler();
        var client = CreateClient(handler);
        var sessions = new ReleaseSessionFactory((_, _, _, _) => Task.FromResult(client), borrowed =>
        {
            Assert.Same(client, borrowed);
            throw new InvalidOperationException("store");
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => sessions.OpenAsync(new HelmExecutionOptions(), null, null, default));
        Assert.Equal("store", error.Message);
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task Session_StoreBorrowsClientUntilOwnerDisposes()
    {
        var handler = new ProbeHandler();
        var sessions = new ReleaseSessionFactory((_, _, _, _) => Task.FromResult(CreateClient(handler)));
        var session = await sessions.OpenAsync(new HelmExecutionOptions(), null, null, default);
        using (session)
        {
            Assert.Empty(await session.Store.HistoryAsync("app", "test", default));
            Assert.Equal("/api/v1/namespaces/test/secrets", Assert.Single(handler.Paths));
            Assert.Equal(0, handler.DisposeCount);
        }
        session.Dispose();
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task Test_CallerCancellationDuringReadDisposesClientAndPropagates()
    {
        using var caller = new CancellationTokenSource();
        var handler = new ProbeHandler { CancelOnRead = caller };
        var client = new HelmClient(new OptionsProvider(_ => new HelmExecutionOptions()),
            (_, _, _, _) => Task.FromResult(CreateClient(handler)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.TestAsync("app", timeoutSeconds: 60, cancellationToken: caller.Token));
        Assert.NotEmpty(handler.Paths);
        Assert.Equal(1, handler.DisposeCount);
    }

    [Fact]
    public async Task Rollback_ClientFailureUnwindsBothSessionAndLinkedTimeout()
    {
        using var caller = new CancellationTokenSource();
        var handler = new ProbeHandler { FailRead = true };
        CancellationToken operation = default;
        var client = new HelmClient(new OptionsProvider(token =>
        {
            Assert.Equal(caller.Token, token);
            return new HelmExecutionOptions();
        }), (_, _, _, token) =>
        {
            operation = token;
            return Task.FromResult(CreateClient(handler));
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.RollbackAsync(
            new HelmRollbackRequest { ReleaseName = "app" }, caller.Token));
        Assert.NotEmpty(handler.Paths);
        Assert.Equal(1, handler.DisposeCount);
        Assert.True(operation.CanBeCanceled);
        Assert.NotEqual(caller.Token, operation);
        caller.Cancel();
        Assert.False(operation.IsCancellationRequested);
    }

    private static Kubernetes CreateClient(DelegatingHandler handler)
        => new(new KubernetesClientConfiguration { Host = "https://helmsharp.test" }, handler);

    private sealed class OptionsProvider(Func<CancellationToken, HelmExecutionOptions> read) : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(read(cancellationToken));
    }

    private sealed class ProbeHandler : DelegatingHandler
    {
        public bool FailRead { get; init; }
        public CancellationTokenSource? CancelOnRead { get; init; }
        public int DisposeCount { get; private set; }
        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri!.AbsolutePath);
            CancelOnRead?.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            if (FailRead) throw new InvalidOperationException("read");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StringContent("""{"apiVersion":"v1","kind":"SecretList","items":[]}""", Encoding.UTF8, "application/json")
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeCount++;
            base.Dispose(disposing);
        }
    }
}
