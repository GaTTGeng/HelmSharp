using HelmSharp.Action;
using HelmSharp.DocsSnippets;
using HelmSharp.Registry;
using HelmSharp.Repo;
using static HelmSharp.Tests.CapabilityAssertions;

namespace HelmSharp.Tests;

public class RepositoryCapabilityTests
{
    [Fact]
    public void Capabilities_ExposeOnlyTheirAssignedLegacyOverloads()
    {
        AssertContract<IHelmRepositoryClient>(
            "RepoAddAsync", "RepoRemoveAsync", "RepoListAsync", "RepoIndexAsync",
            "RepoIndexAsync", "RepoUpdateAsync", "SearchRepoAsync");
        AssertContract<IHelmRegistryClient>("RegistryLoginAsync", "RegistryLogoutAsync");
        AssertContract<IHelmMetadataClient>("VersionAsync", "EnvAsync");
        AssertContract<IHelmHubSearch>("SearchHubAsync");
    }

    [Fact]
    public void EveryLegacyOverload_HasExactlyOneCapabilityOwner()
    {
        var client = typeof(HelmClient);
        var legacy = client.GetInterfaceMap(typeof(IHelmClient)).TargetMethods;
        var owned = client.GetInterfaces()
            .Where(type => type != typeof(IHelmClient) && type.Namespace == typeof(IHelmClient).Namespace)
            .SelectMany(type => client.GetInterfaceMap(type).TargetMethods);

        // Compare the actual targets, retaining duplicate entries and distinct overloads.
        Assert.Equal(legacy.OrderBy(method => method.MetadataToken), owned.OrderBy(method => method.MetadataToken));
    }

    [Fact]
    public void ExplicitAdapters_ExposeOnlyTheSelectedContractAndPreserveEveryCall()
    {
        AssertForwarding<IHelmRepositoryClient>(HelmServiceAdapters.ForRepositories);
        AssertForwarding<IHelmRegistryClient>(HelmServiceAdapters.ForRegistry);
        AssertForwarding<IHelmMetadataClient>(HelmServiceAdapters.ForMetadata);
        AssertForwarding<IHelmHubSearch>(HelmServiceAdapters.ForHubSearch);
    }

    [Fact]
    public async Task LegacyProvider_AdvertisesNoCapabilitiesAndIsNotProbed()
    {
        IHelmClient legacy = new LegacyHelmClient();
        Assert.IsNotAssignableFrom<IHelmRepositoryClient>(legacy);
        Assert.IsNotAssignableFrom<IHelmRegistryClient>(legacy);
        Assert.IsNotAssignableFrom<IHelmMetadataClient>(legacy);
        Assert.Null(await ClientCapabilities.TrySearchHubAsync(legacy, "sample"));
    }

    [Fact]
    public void RepositoryAndRegistryAdapters_DoNotAdvertiseOciTransportOrHubSearch()
    {
        IHelmClient client = new HelmClient(new Options(new HelmExecutionOptions()));
        var repository = HelmServiceAdapters.ForRepositories(client);
        var registry = HelmServiceAdapters.ForRegistry(client);
        Assert.IsNotAssignableFrom<IHelmHubSearch>(repository);
        Assert.IsNotAssignableFrom<IHelmChartDistributionClient>(repository);
        Assert.IsNotAssignableFrom<IHelmChartPublisher>(repository);
        Assert.IsNotAssignableFrom<IHelmChartDistributionClient>(registry);
        Assert.IsNotAssignableFrom<IHelmChartPublisher>(registry);
    }

    [Fact]
    public async Task HubOnlyProvider_DiscoveryDoesNotCallTheServiceOrPromiseRepositorySearch()
    {
        var provider = new HubProvider();
        IHelmClient legacy = provider;
        Assert.IsAssignableFrom<IHelmHubSearch>(legacy);
        Assert.IsNotAssignableFrom<IHelmRepositoryClient>(legacy);
        Assert.Equal(0, provider.CallCount);

        using var source = new CancellationTokenSource();
        var result = await ClientCapabilities.TrySearchHubAsync(legacy, "sample", source.Token);
        Assert.Same(provider.Result, result);
        Assert.Equal(("sample", source.Token), provider.Call);
        Assert.Equal(1, provider.CallCount);
        Assert.Same(result, await legacy.SearchHubAsync("sample"));
    }

    [Fact]
    public async Task NarrowConsumers_UseLocalIndexesAndTheSameCredentialStoreAsLegacyCallers()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var store = new InMemoryRegistryCredentialStore();
            var client = new HelmClient(new Options(new HelmExecutionOptions
            {
                RegistryCredentialStore = store,
                RegistryConfigPath = Path.Combine(directory.FullName, "registry", "config.json")
            }));
            IHelmClient legacy = client;
            IHelmRepositoryClient repositories = client;
            IHelmRegistryClient registry = client;
            IHelmMetadataClient metadata = client;

            var output = Path.Combine(directory.FullName, "custom.yaml");
            var indexed = await repositories.RepoIndexAsync(new HelmRepoIndexRequest
            {
                DirectoryPath = directory.FullName,
                OutputPath = output
            });
            Assert.True(indexed.Succeeded);
            Assert.True(File.Exists(output));
            var conventional = await ClientCapabilities.BuildIndexAsync(client, directory.FullName);
            Assert.True(conventional.Succeeded);
            Assert.True(File.Exists(Path.Combine(directory.FullName, "index.yaml")));
            Assert.Equal((await legacy.RepoIndexAsync(directory.FullName)).StandardOutput, conventional.StandardOutput);

            Assert.Equal((await legacy.VersionAsync()).StandardOutput, (await metadata.VersionAsync()).StandardOutput);
            Assert.Equal((await legacy.EnvAsync()).StandardOutput, (await metadata.EnvAsync()).StandardOutput);

            const string host = "registry.example";
            Assert.True((await registry.RegistryLoginAsync(host, "sample", "fixture-only")).Succeeded);
            Assert.NotNull(await store.GetAsync(host));
            Assert.True((await legacy.RegistryLogoutAsync(host)).Succeeded);
            Assert.Null(await store.GetAsync(host));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private sealed class HubProvider : LegacyHelmClient, IHelmClient, IHelmHubSearch
    {
        public int CallCount { get; private set; }
        public (string, CancellationToken) Call { get; private set; }
        public CommandResult Result { get; } = new() { ExitCode = 1, StandardError = "Hub unavailable" };

        public Task<CommandResult> SearchHubAsync(string keyword, CancellationToken cancellationToken = default)
        {
            CallCount++;
            Call = (keyword, cancellationToken);
            return Task.FromResult(Result);
        }
    }

    private sealed class Options(HelmExecutionOptions options) : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(options);
    }
}
