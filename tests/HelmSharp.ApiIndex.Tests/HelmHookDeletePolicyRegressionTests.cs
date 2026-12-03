namespace HelmSharp.ApiIndex.Tests;

[CollectionDefinition("MsBuildProjectInventory", DisableParallelization = true)]
public sealed class MsBuildProjectInventoryCollection;

[Collection("MsBuildProjectInventory")]
public sealed class HelmHookDeletePolicyRegressionTests
{
    [Fact]
    public void SyntheticFixture_HelmHookDeletePolicy_ExcludesMembersOfAdjacentInternalTypes()
    {
        const string source = """
            using System;
            using System.Collections.Generic;

            namespace HelmSharp.Action;

            /// <summary>
            /// Hook delete policy.
            /// </summary>
            public enum HelmHookDeletePolicy
            {
                /// <summary>Delete an earlier instance before creating the hook.</summary>
                BeforeHookCreation,

                /// <summary>Delete the hook after its execution succeeds.</summary>
                HookSucceeded,

                /// <summary>Attempt bounded cleanup after hook failure.</summary>
                HookFailed
            }

            internal sealed class HelmHook
            {
                public string Path { get; init; } = string.Empty;
                public string Manifest { get; init; } = string.Empty;
                public List<HelmHookDeletePolicy> DeletePolicies { get; } = new();
                public int Weight { get; init; }
                public DateTimeOffset? LastRunStartedAt { get; set; }
            }

            internal sealed class HelmHookExecutor
            {
                public HelmHookExecutor(string fieldManager, int timeoutSeconds) { }
                public (string RemainingManifest, List<HelmHook> Hooks) ExtractHooks(string manifest) => (manifest, new());
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(
            source,
            filePath: "src/HelmSharp.Action/HelmHookExecutor.cs");

        var policyType = Assert.Single(inventory.Types);
        Assert.Equal("T:HelmSharp.Action.HelmHookDeletePolicy", policyType.Id);
        Assert.Equal("HelmSharp.Action", policyType.Namespace);
        Assert.Equal("HelmHookDeletePolicy", policyType.Name);
        Assert.Equal(ApiTypeKind.Enum, policyType.Kind);
        Assert.Equal("public enum HelmHookDeletePolicy", policyType.Signature);
        Assert.Equal("int", policyType.EnumUnderlyingType);
        Assert.Equal("Hook delete policy.", policyType.XmlDocumentation?.Summary);

        Assert.Equal(
            ["BeforeHookCreation", "HookFailed", "HookSucceeded"],
            policyType.Members.Select(m => m.Name).ToArray());

        Assert.All(policyType.Members, member =>
        {
            Assert.Equal(ApiMemberKind.EnumMember, member.Kind);
            Assert.Equal("T:HelmSharp.Action.HelmHookDeletePolicy", member.OwnerTypeId);
        });

        Assert.DoesNotContain(policyType.Members, m => m.Name is "Path" or "Manifest" or "DeletePolicies" or "Weight" or "ExtractHooks");
        Assert.DoesNotContain(inventory.Types, t => t.Name is "HelmHook" or "HelmHookExecutor");
    }

    [Fact]
    public async Task RealHelmSharpActionProject_HelmHookDeletePolicy_ContainsOnlyItsOwnEnumMembersAcrossAllTfms()
    {
        var repoRoot = FixtureCompilationHelper.FindRepositoryRoot();
        var actionProjectPath = Path.Combine(repoRoot, "src", "HelmSharp.Action", "HelmSharp.Action.csproj");

        var inventory = await MsBuildProjectInventoryLoader.LoadProjectAsync(
            actionProjectPath,
            new ProjectInventoryLoadOptions(Configuration: "Release", RepositoryRoot: repoRoot));

        Assert.Equal("HelmSharp.Action", inventory.ProjectName);
        Assert.Equal("src/HelmSharp.Action/HelmSharp.Action.csproj", inventory.ProjectPath);
        Assert.Equal(["net8.0", "net9.0", "net10.0"], inventory.TargetFrameworks);

        var policyType = Assert.Single(inventory.Types, t => t.Name == "HelmHookDeletePolicy");
        Assert.Equal("T:HelmSharp.Action.HelmHookDeletePolicy", policyType.Id);
        Assert.Equal("HelmSharp.Action", policyType.Namespace);
        Assert.Equal(ApiTypeKind.Enum, policyType.Kind);
        Assert.Equal(["net8.0", "net9.0", "net10.0"], policyType.TargetFrameworks);
        Assert.Contains(policyType.SourceLocations, l => l.FilePath == "src/HelmSharp.Action/HelmHookExecutor.cs");

        Assert.Equal(
            ["BeforeHookCreation", "HookFailed", "HookSucceeded"],
            policyType.Members.Select(m => m.Name).ToArray());

        Assert.All(policyType.Members, member =>
        {
            Assert.Equal(ApiMemberKind.EnumMember, member.Kind);
            Assert.Equal(["net8.0", "net9.0", "net10.0"], member.TargetFrameworks);
        });

        Assert.DoesNotContain(inventory.Types, t => t.Name is "HelmHook" or "HelmHookExecutor");

        // Verify keyword parameter escaping on real public API declarations (e.g. @namespace).
        var helmClientInterface = Assert.Single(inventory.Types, t => t.Name == "IHelmClient");
        var uninstallOverloads = helmClientInterface.Members.Where(m => m.Name == "UninstallAsync").ToArray();
        Assert.NotEmpty(uninstallOverloads);
        Assert.Contains(uninstallOverloads, m => m.Signature.Contains("string? @namespace", StringComparison.Ordinal));
        Assert.DoesNotContain(uninstallOverloads, m => m.Signature.Contains("string? namespace", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AllSupportedProjects_ProduceDeterministicPublicInventoriesWithoutDuplicates()
    {
        var repoRoot = FixtureCompilationHelper.FindRepositoryRoot();
        var projectFiles = SupportedProjects.DiscoverProjectFiles(repoRoot);

        Assert.Equal(9, projectFiles.Count);

        var inventories = await MsBuildProjectInventoryLoader.LoadSupportedProjectsAsync(
            repoRoot,
            new ProjectInventoryLoadOptions(Configuration: "Release", RepositoryRoot: repoRoot));

        Assert.Equal(projectFiles.Count, inventories.Count);

        foreach (var inventory in inventories)
        {
            Assert.Equal(["net8.0", "net9.0", "net10.0"], inventory.TargetFrameworks);
            Assert.NotEmpty(inventory.Types);

            // No duplicate type IDs.
            Assert.Equal(
                inventory.Types.Count,
                inventory.Types.Select(t => t.Id).Distinct(StringComparer.Ordinal).Count());

            foreach (var type in inventory.Types)
            {
                Assert.NotEmpty(type.TargetFrameworks);
                Assert.NotEmpty(type.SourceLocations);
                Assert.All(type.SourceLocations, loc =>
                {
                    Assert.StartsWith("src/", loc.FilePath, StringComparison.Ordinal);
                    Assert.True(loc.Line > 0);
                });

                // No duplicate (Member.Id, Member.CanonicalSignature) entries within a type.
                Assert.Equal(
                    type.Members.Count,
                    type.Members.Select(m => (m.Id, m.CanonicalSignature)).Distinct().Count());
            }
        }
    }
}
