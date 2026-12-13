using HelmSharp.Action;
using HelmSharp.DocsSnippets;
using Microsoft.Extensions.DependencyInjection;

namespace HelmSharp.Tests;

public class ClientRegistrationTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void BuiltInBindings_ShareOneClientPerScope(bool registerConcrete, bool registerInterface)
    {
        var services = new ServiceCollection();
        services.AddScoped<IHelmOptionsProvider, Options>();
        if (registerConcrete)
            services.AddScoped<HelmClient>();
        if (registerInterface)
            services.AddScoped<IHelmClient, HelmClient>();

        Assert.Same(services, services.AddHelmClientCapabilities());
        services.AddHelmClientCapabilities();
        using var root = Build(services);
        using var first = root.CreateScope();
        using var second = root.CreateScope();

        var renderer = first.ServiceProvider.GetRequiredService<IHelmRenderer>();
        var client = first.ServiceProvider.GetRequiredService<HelmClient>();
        Assert.Same(client, renderer);
        Assert.NotSame(client, second.ServiceProvider.GetRequiredService<HelmClient>());
        foreach (var contract in typeof(HelmClient).GetInterfaces().Append(typeof(HelmClient)))
        {
            Assert.Same(client, Assert.Single(first.ServiceProvider.GetServices(contract)));
            Assert.Same(second.ServiceProvider.GetRequiredService<HelmClient>(),
                Assert.Single(second.ServiceProvider.GetServices(contract)));
        }
        Assert.Throws<InvalidOperationException>(() => root.GetRequiredService<IHelmRenderer>());
    }

    [Fact]
    public async Task CompiledPreviews_KeepRequestsSeparateAndBorrowTheScopedOptionsProvider()
    {
        var services = new ServiceCollection();
        services.AddScoped<IHelmOptionsProvider, Options>();
        ClientRegistration.AddPreviews(services);
        using var root = Build(services);
        Options options;
        using (var scope = root.CreateScope())
        {
            options = Assert.IsType<Options>(scope.ServiceProvider.GetRequiredService<IHelmOptionsProvider>());
            var render = scope.ServiceProvider.GetRequiredService<ManifestPreview>();
            var release = scope.ServiceProvider.GetRequiredService<ReleasePreview>();
            Assert.Equal(0, options.Reads);

            var chart = TestFixtures.ChartPath("notes");
            var results = await Task.WhenAll(
                render.RenderAsync(chart, "first"),
                release.PreviewAsync(chart, "second"));
            Assert.All(results, result => Assert.True(result.Succeeded, result.StandardError));
            Assert.Contains("name: first-notes", results[0].StandardOutput);
            Assert.DoesNotContain("second-notes", results[0].StandardOutput);
            Assert.Contains("name: second-notes", results[1].StandardOutput);
            Assert.Contains("Release second dry run complete", results[1].StandardOutput);
            Assert.DoesNotContain("first-notes", results[1].StandardOutput);
            Assert.True(options.Reads >= 2);
            Assert.Equal(0, options.Disposals);
        }
        Assert.Equal(1, options.Disposals);
    }

    [Fact]
    public void ExistingCapabilityAndKeyedClient_AreNotReplaced()
    {
        var services = new ServiceCollection();
        var keyed = new LegacyHelmClient();
        var search = new HubSearch();
        services.AddScoped<IHelmOptionsProvider, Options>();
        services.AddKeyedSingleton<IHelmClient>("other", keyed);
        services.AddSingleton<IHelmHubSearch>(search);
        services.AddHelmClientCapabilities();

        using var root = Build(services);
        using var scope = root.CreateScope();
        Assert.Same(search, Assert.Single(scope.ServiceProvider.GetServices<IHelmHubSearch>()));
        Assert.Same(keyed, scope.ServiceProvider.GetRequiredKeyedService<IHelmClient>("other"));
        Assert.Same(scope.ServiceProvider.GetRequiredService<IHelmClient>(),
            scope.ServiceProvider.GetRequiredService<IHelmRenderer>());
    }

    [Fact]
    public async Task CustomClient_ExposesOnlyExplicitBindingsAndIsDisposedOnce()
    {
        var services = new ServiceCollection();
        services.AddScoped<IHelmClient, LegacyHubClient>();
        services.AddHelmClientCapabilities();
        ClientRegistration.AddKnownHubSearch(services);

        // No options provider or fallback client is needed.
        using var root = Build(services);
        LegacyHubClient legacy;
        using (var scope = root.CreateScope())
        {
            legacy = Assert.IsType<LegacyHubClient>(scope.ServiceProvider.GetRequiredService<IHelmClient>());
            Assert.IsNotAssignableFrom<IHelmHubSearch>(legacy);
            var bindings = scope.ServiceProvider.GetRequiredService<IServiceProviderIsService>();
            Assert.False(bindings.IsService(typeof(HelmClient)));
            foreach (var contract in typeof(HelmClient).GetInterfaces().Except([typeof(IHelmClient), typeof(IHelmHubSearch)]))
                Assert.False(bindings.IsService(contract));

            var search = scope.ServiceProvider.GetRequiredService<IHelmHubSearch>();
            Assert.Equal(0, legacy.Calls);
            var result = await search.SearchHubAsync("sample");
            Assert.Equal("sample", result.StandardOutput);
            Assert.Equal(1, legacy.Calls);
            Assert.Equal(0, legacy.Disposals);
        }
        Assert.Equal(1, legacy.Disposals);
    }

    [Fact]
    public void HostOwnedRegistrations_AreLeftIntactWithoutExecutingFactories()
    {
        Assert.Throws<ArgumentNullException>("services", () =>
            HelmServiceCollectionExtensions.AddHelmClientCapabilities(null!));

        AssertUnchanged(services => services.AddSingleton<IHelmClient>(new LegacyHelmClient()));
        AssertUnchanged(services => services.AddTransient<IHelmClient, HelmClient>());
        AssertUnchanged(services => services.AddSingleton<HelmClient>());
        AssertUnchanged(services => services.AddScoped<HelmClient>(_ => throw new InvalidOperationException()));
        AssertUnchanged(services => services.AddScoped<IHelmClient>(_ => throw new InvalidOperationException()));
        AssertUnchanged(services => services.AddScoped<HelmClient>().AddScoped<IHelmClient, HelmClient>());

        static void AssertUnchanged(Action<IServiceCollection> register)
        {
            var services = new ServiceCollection();
            register(services);
            var original = services.ToArray();
            services.AddHelmClientCapabilities();
            Assert.Equal(original, services.ToArray());
        }
    }

    private static ServiceProvider Build(IServiceCollection services)
        => services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

    private sealed class Options : IHelmOptionsProvider, IDisposable
    {
        private int _reads;
        public int Reads => _reads;
        public int Disposals { get; private set; }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _reads);
            return ValueTask.FromResult(new HelmExecutionOptions());
        }

        public void Dispose() => Disposals++;
    }

    private sealed class HubSearch : IHelmHubSearch
    {
        public Task<CommandResult> SearchHubAsync(string keyword, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Registration must not probe the provider.");
    }

    private sealed class LegacyHubClient : LegacyHelmClient, IHelmClient, IDisposable
    {
        public int Calls { get; private set; }
        public int Disposals { get; private set; }

        public Task<CommandResult> SearchHubAsync(string keyword, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new CommandResult { StandardOutput = keyword });
        }

        public void Dispose() => Disposals++;
    }
}
