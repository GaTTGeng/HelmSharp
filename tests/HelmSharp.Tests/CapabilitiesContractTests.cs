using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class CapabilitiesContractTests
{
    private static string ChartPath => TestFixtures.ChartPath("capabilities");

    [Theory]
    [InlineData(null, "v1.29.0|1|29", true)]
    [InlineData("  ", "v1.29.0|1|29", true)]
    [InlineData("1.29.0", "v1.29.0|1|29", false)]
    [InlineData("1.24.0", "v1.24.0|1|24", true)]
    [InlineData("1.25.0", "v1.25.0|1|25", false)]
    public async Task OfflineCatalog_PrunesOnlyForExplicitTargets(
        string? target, string version, bool batchBeta)
    {
        var rendered = await RenderAsync(target);
        Assert.Contains($"version: \"{version}\"", rendered);
        AssertApis(rendered, batchBeta, customEntries: "");
    }

    [Fact]
    public async Task CustomEntries_AreExactAndCanRestoreAFilteredVersion()
    {
        var rendered = await RenderAsync("1.25.0",
            "batch/v1beta1", "example.test/v1", "example.test/v1");
        AssertApis(rendered, batchBeta: true, customEntries: "x");

        var differentCase = await RenderAsync("1.25.0", "Example.test/v1");
        AssertApis(differentCase, batchBeta: false, customEntries: "");
    }

    [HelmCliFact]
    public async Task ClientSideDefaults_IncludeBuiltinApisButUseDifferentVersionSources()
    {
        var cli = await HelmCliRunner.GetVersionShortAsync(CancellationToken.None);
        Assert.True(cli.ExitCode == 0, cli.Stderr);
        var helm = await RenderHelmAsync(null);
        var sdk = await RenderAsync(null);

        AssertApis(helm, batchBeta: true, customEntries: "");
        AssertApis(sdk, batchBeta: true, customEntries: "");
        Assert.Contains("version: \"v1.29.0|1|29\"", sdk);
        Assert.Matches(@"version: ""v(\d+)\.(\d+)\.\d+\|\1\|\2""", helm);
        // The client-go version is specific to the CLI build, not a universal Helm default.
        if (cli.Stdout.Trim().Split('+')[0] == "v4.2.2")
            Assert.Contains("version: \"v1.36.0|1|36\"", helm);
    }

    [HelmCliTheory]
    [InlineData("1.25.0", "v1.25.0|1|25")]
    [InlineData("1.29.0", "v1.29.0|1|29")]
    public async Task ExplicitTarget_HelmRetainsRegisteredVersions_AndAppendsDuplicates(
        string target, string fields)
    {
        var helm = await RenderHelmAsync(target);
        var sdk = await RenderAsync(target);
        var version = $"version: \"{fields}\"";
        Assert.Contains(version, helm);
        Assert.Contains(version, sdk);
        AssertApis(helm, batchBeta: true, customEntries: "");
        AssertApis(sdk, batchBeta: false, customEntries: "");

        string[] custom = ["example.test/v1", "example.test/v1"];
        AssertApis(await RenderHelmAsync(target, custom), batchBeta: true, customEntries: "xx");
        AssertApis(await RenderAsync(target, custom), batchBeta: false, customEntries: "x");
    }

    private static async Task<string> RenderAsync(string? target, params string[] apiVersions)
    {
        var chart = await HelmChartLoader.LoadAsync(ChartPath, CancellationToken.None);
        return new HelmTemplateRenderer(chart, "probe", "default",
            new Dictionary<string, object?>(), target, apiVersions, isUpgrade: false).Render();
    }

    private static async Task<string> RenderHelmAsync(string? target, params string[] apiVersions)
    {
        var result = await HelmCliRunner.TemplateCapabilitiesAsync(
            ChartPath, target, apiVersions, CancellationToken.None);
        Assert.True(result.ExitCode == 0, result.Stderr);
        return result.Stdout;
    }

    private static void AssertApis(string rendered, bool batchBeta, string customEntries)
    {
        Assert.Contains("core: \"true\"", rendered);
        Assert.Contains("apps: \"true\"", rendered);
        Assert.Contains(batchBeta ? "batchBeta: \"true\"" : "batchBeta: \"false\"", rendered);
        Assert.Contains(customEntries.Length == 0 ? "custom: \"false\"" : "custom: \"true\"", rendered);
        Assert.Contains("kind: \"false\"", rendered);
        Assert.Contains($"customEntries: \"{customEntries}\"", rendered);
    }
}
