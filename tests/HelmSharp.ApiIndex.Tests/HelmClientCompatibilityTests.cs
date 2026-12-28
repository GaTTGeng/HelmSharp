namespace HelmSharp.ApiIndex.Tests;

[Collection("MsBuildProjectInventory")]
public sealed class HelmClientCompatibilityTests
{
    [MsBuildProjectFact]
    public async Task PublicOperations_RetainBaselineSignaturesOnEveryTarget()
    {
        var root = FixtureCompilationHelper.FindRepositoryRoot();
        var inventory = await MsBuildProjectInventoryLoader.LoadProjectAsync(
            Path.Combine(root, "src", "HelmSharp.Action", "HelmSharp.Action.csproj"),
            new ProjectInventoryLoadOptions(Configuration: "Release", RepositoryRoot: root));

        // Keep this independent of the regenerated API pages. A new overload must not
        // hide the removal of an old one; an additive member is not itself a break.
        var shared = await File.ReadAllLinesAsync(
            Path.Combine(AppContext.BaseDirectory, "Snapshots", "IHelmClient.signatures.txt"));
        Assert.NotEmpty(shared);
        string[] classOnly =
        [
            "public HelmClient(IHelmOptionsProvider optionsProvider)",
            "public static string GenerateReleaseName(string chartName, string? nameTemplate = null)",
            "public Task<CommandResult> RepoIndexAsync(string dirPath, string? url, CancellationToken cancellationToken, string? mergeIndexPath)"
        ];

        var contract = Assert.Single(inventory.Types, t => t.FullName == "HelmSharp.Action.IHelmClient");
        var client = Assert.Single(inventory.Types, t => t.FullName == "HelmSharp.Action.HelmClient");
        var framework = Assert.Single(inventory.TargetFrameworks);
        Assert.Equal("net10.0", framework);
        AssertSignatures(contract, framework, shared);
        AssertSignatures(client, framework, shared.Concat(classOnly));
    }

    private static void AssertSignatures(ApiTypeSymbol type, string framework, IEnumerable<string> expected)
    {
        var actual = type.Members
            .Where(member => member.TargetFrameworks.Contains(framework))
            .Select(member => member.Signature)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var signature in expected)
            Assert.True(actual.Contains(signature), $"{type.FullName} ({framework}) is missing: {signature}");
    }
}
