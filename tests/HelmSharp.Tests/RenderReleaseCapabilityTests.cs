using System.Reflection;
using HelmSharp.Action;
using HelmSharp.DocsSnippets;

namespace HelmSharp.Tests;

public class RenderReleaseCapabilityTests
{
    [Fact]
    public void Capabilities_ExposeOnlyTheirAssignedLegacyOperations()
    {
        AssertContract<IHelmRenderer>("TemplateAsync", "TemplateWithNotesAsync");
        AssertContract<IHelmReleaseDiff>("DiffAsync");
        AssertContract<IHelmReleaseReader>(
            "ListReleasesAsync", "StatusAsync", "HistoryAsync", "GetValuesAsync",
            "GetManifestAsync", "GetNotesAsync", "GetHooksAsync", "GetAllAsync");
        AssertContract<IHelmReleaseClient>(
            "UpgradeInstallAsync", "UpgradeInstallStreamAsync", "UninstallAsync",
            "UninstallAsync", "RollbackAsync", "TestAsync");
        AssertContract<IHelmRevisionStatusReader>("StatusRevisionAsync");
        AssertContract<IHelmRevisionValuesReader>("GetValuesRevisionAsync");
        AssertContract<IHelmRollbackRequestClient>("RollbackAsync");

        Assert.NotNull(typeof(IHelmReleaseClient).GetMethod(nameof(IHelmReleaseClient.RollbackAsync),
            [typeof(string), typeof(int), typeof(string), typeof(CancellationToken)]));
        Assert.NotNull(typeof(IHelmRollbackRequestClient).GetMethod(nameof(IHelmRollbackRequestClient.RollbackAsync),
            [typeof(HelmRollbackRequest), typeof(CancellationToken)]));
    }

    private static void AssertContract<T>(params string[] names)
    {
        var contract = typeof(T);
        Assert.True(contract.IsPublic && contract.IsInterface);
        Assert.Empty(contract.GetInterfaces());
        Assert.False(contract.IsAssignableFrom(typeof(IHelmClient)));

        var legacy = typeof(HelmClient).GetInterfaceMap(typeof(IHelmClient));
        var current = typeof(HelmClient).GetInterfaceMap(contract);
        Assert.Equal(names.Order(), current.InterfaceMethods.Select(method => method.Name).Order());
        var nullability = new NullabilityInfoContext();

        foreach (var (method, target) in current.InterfaceMethods.Zip(current.TargetMethods))
        {
            Assert.True(method.IsAbstract);
            var parameters = method.GetParameters();
            var original = typeof(IHelmClient).GetMethod(method.Name, parameters.Select(p => p.ParameterType).ToArray());
            Assert.NotNull(original);
            Assert.Equal(original.ReturnType, method.ReturnType);
            Assert.Equal(legacy.TargetMethods[Array.IndexOf(legacy.InterfaceMethods, original)], target);
            foreach (var (before, after) in original.GetParameters().Zip(parameters))
            {
                Assert.Equal(before.Name, after.Name);
                Assert.Equal(before.IsOptional, after.IsOptional);
                Assert.Equal(before.DefaultValue, after.DefaultValue);
                Assert.Equal(nullability.Create(before).ReadState, nullability.Create(after).ReadState);
            }
        }
    }

    [Fact]
    public async Task NarrowConsumers_RenderAndPreviewWithoutClusterAccess()
    {
        var client = new HelmClient(new Options(), (_, _, _, _) =>
            throw new InvalidOperationException("Unexpected cluster access."));
        var chart = TestFixtures.ChartPath("notes");
        var rendered = await ClientCapabilities.RenderAsync(client, chart);
        var preview = await ClientCapabilities.PreviewReleaseAsync(client, chart);

        Assert.True(rendered.Succeeded);
        Assert.Contains("name: preview-notes", rendered.StandardOutput);
        Assert.True(preview.Succeeded);
        Assert.Contains("name: preview-notes", preview.StandardOutput);
        Assert.Contains("Release preview dry run complete", preview.StandardOutput);

        IHelmRenderer renderer = client;
        var notes = await renderer.TemplateWithNotesAsync(new HelmTemplateRequest
        {
            Chart = chart,
            ReleaseName = "preview"
        });
        Assert.Contains("Thank you for installing notes.", notes.StandardOutput);

        IHelmReleaseClient releases = client;
        var chunks = new List<string>();
        await foreach (var chunk in releases.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            Chart = chart,
            ReleaseName = "preview",
            DryRun = true
        }))
            chunks.Add(chunk);

        Assert.Equal(string.Join(Environment.NewLine, chunks) + Environment.NewLine, preview.StandardOutput);
    }

    [Fact]
    public async Task LegacyProvider_DoesNotAdvertiseOptionalOperationsOrLoseDefaultBehavior()
    {
        IHelmClient legacy = new LegacyHelmClient();
        Assert.Null(await ClientCapabilities.TryReadStatusAsync(legacy, "sample", 3));
        Assert.IsNotAssignableFrom<IHelmRevisionValuesReader>(legacy);
        Assert.IsNotAssignableFrom<IHelmRollbackRequestClient>(legacy);

        // Only direct legacy calls should still reach the original faulted tasks.
        var status = legacy.StatusRevisionAsync("sample", 3);
        var values = legacy.GetValuesRevisionAsync("sample", 3);
        var rollback = legacy.RollbackAsync(new HelmRollbackRequest());
        await Assert.ThrowsAsync<NotSupportedException>(() => status);
        await Assert.ThrowsAsync<NotSupportedException>(() => values);
        await Assert.ThrowsAsync<NotSupportedException>(() => rollback);
    }

    [Fact]
    public async Task RevisionStatus_DiscoveryDoesNotImplyOtherOptionalOperations()
    {
        var provider = new StatusProvider();
        IHelmClient client = provider;
        Assert.IsAssignableFrom<IHelmRevisionStatusReader>(client);
        Assert.IsNotAssignableFrom<IHelmRevisionValuesReader>(client);
        Assert.IsNotAssignableFrom<IHelmRollbackRequestClient>(client);
        Assert.Equal(0, provider.CallCount);

        using var source = new CancellationTokenSource();
        var result = await ClientCapabilities.TryReadStatusAsync(client, "sample", 3, source.Token);

        Assert.Same(provider.Result, result);
        Assert.Equal(("sample", 3, source.Token), provider.Call);
        Assert.Equal(1, provider.CallCount);
        Assert.Same(result, await client.StatusRevisionAsync("sample", 3));
    }

    private sealed class StatusProvider : LegacyHelmClient, IHelmClient, IHelmRevisionStatusReader
    {
        public int CallCount { get; private set; }
        public (string, int, CancellationToken) Call { get; private set; }
        public CommandResult Result { get; } = new() { ExitCode = 1, StandardError = "revision not found" };

        public Task<CommandResult> StatusRevisionAsync(
            string releaseName, int revision, string? @namespace = null, CancellationToken cancellationToken = default)
        {
            CallCount++;
            Call = (releaseName, revision, cancellationToken);
            return Task.FromResult(Result);
        }
    }

    private sealed class Options : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(new HelmExecutionOptions());
    }
}
