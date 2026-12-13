using HelmSharp.Action;
using HelmSharp.DocsSnippets;
using static HelmSharp.Tests.CapabilityAssertions;

namespace HelmSharp.Tests;

public class ChartDependencyCapabilityTests
{
    [Fact]
    public void Capabilities_ExposeOnlyTheirAssignedLegacyOverloads()
    {
        AssertContract<IHelmChartClient>(
            "LintAsync", "ShowManifestAsync", "ShowChartAsync", "ShowValuesAsync",
            "ShowReadmeAsync", "ShowCrdsAsync", "ShowAllAsync");
        AssertContract<IHelmChartCreator>("CreateAsync");
        AssertContract<IHelmChartDistributionClient>("PackageAsync", "PackageAsync", "PullAsync", "PullAsync");
        AssertContract<IHelmChartPublisher>("PushAsync");
        AssertContract<IHelmDependencyClient>(
            "DependencyBuildAsync", "DependencyBuildAsync", "DependencyListAsync",
            "DependencyListAsync", "DependencyUpdateAsync", "DependencyUpdateAsync");
    }

    [Fact]
    public async Task NarrowConsumers_UseTheSameLocalChartAsLegacyCallers()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var client = new HelmClient(new Options(), (_, _, _, _) =>
                throw new InvalidOperationException("Unexpected cluster access."));
            IHelmClient legacy = client;
            IHelmChartCreator creator = client;
            IHelmChartDistributionClient distribution = client;
            IHelmChartPublisher publisher = client;

            var created = await creator.CreateAsync("sample", directory.FullName);
            Assert.True(created.Succeeded, created.StandardError);
            var chart = Path.Combine(directory.FullName, "sample");

            var metadata = await ClientCapabilities.TryInspectChartAsync(legacy, chart);
            Assert.NotNull(metadata);
            Assert.True(metadata.Succeeded);
            Assert.Equal((await legacy.ShowChartAsync(chart)).StandardOutput, metadata.StandardOutput);

            var dependencies = await ClientCapabilities.ListDependenciesAsync(client, chart);
            Assert.True(dependencies.Succeeded);
            Assert.Equal((await legacy.DependencyListAsync(chart)).StandardOutput, dependencies.StandardOutput);

            var packaged = await distribution.PackageAsync(new HelmPackageRequest
            {
                ChartPath = chart,
                Destination = directory.FullName,
                Version = "1.2.3"
            });
            Assert.True(packaged.Succeeded, packaged.StandardError);
            var archive = Path.Combine(directory.FullName, "sample-1.2.3.tgz");
            Assert.True(File.Exists(archive));

            // A cancelled publication must never contact a registry.
            var cancelled = new CancellationToken(canceled: true);
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                publisher.PushAsync(archive, "oci://registry.example.com/team", cancelled));
            Assert.Equal(cancelled, error.CancellationToken);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task LegacyProvider_AdvertisesNoChartCapabilitiesAndIsNotProbed()
    {
        IHelmClient legacy = new LegacyHelmClient();
        Assert.Null(await ClientCapabilities.TryInspectChartAsync(legacy, "sample"));
        Assert.IsNotAssignableFrom<IHelmChartCreator>(legacy);
        Assert.IsNotAssignableFrom<IHelmChartDistributionClient>(legacy);
        Assert.IsNotAssignableFrom<IHelmChartPublisher>(legacy);
        Assert.IsNotAssignableFrom<IHelmDependencyClient>(legacy);
    }

    [Fact]
    public void ExplicitAdapters_ExposeOnlyTheSelectedContractAndPreserveEveryCall()
    {
        AssertForwarding<IHelmChartClient>(HelmChartAdapters.ForInspection);
        AssertForwarding<IHelmChartCreator>(HelmChartAdapters.ForCreation);
        AssertForwarding<IHelmChartDistributionClient>(HelmChartAdapters.ForDistribution);
        AssertForwarding<IHelmChartPublisher>(HelmChartAdapters.ForPublication);
        AssertForwarding<IHelmDependencyClient>(HelmChartAdapters.ForDependencies);
    }

    private sealed class Options : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(new HelmExecutionOptions());
    }
}
