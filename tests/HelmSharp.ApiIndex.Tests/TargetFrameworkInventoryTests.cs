namespace HelmSharp.ApiIndex.Tests;

public sealed class TargetFrameworkInventoryTests
{
    [Fact]
    public void MultiTfm_IdenticalApiAcrossTfms_IsNotDuplicatedAndCarriesOrderedTfms()
    {
        const string source = """
            namespace Sample.MultiTfm;

            public sealed class SharedService
            {
                public string Name { get; init; } = string.Empty;
                public void Execute(int count) { }
            }
            """;

        var c8 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/SharedService.cs", ["NET8_0"]);
        var c9 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/SharedService.cs", ["NET9_0", "NET9_0_OR_GREATER"]);
        var c10 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/SharedService.cs", ["NET10_0", "NET9_0_OR_GREATER", "NET10_0_OR_GREATER"]);

        var inventory = RoslynApiInventoryBuilder.Build(
            "Sample",
            "src/Sample/Sample.csproj",
            [
                new TargetCompilation("net10.0", c10),
                new TargetCompilation("net8.0", c8),
                new TargetCompilation("net9.0", c9)
            ]);

        Assert.Equal(["net8.0", "net9.0", "net10.0"], inventory.TargetFrameworks);

        var type = Assert.Single(inventory.Types);
        Assert.Equal(["net8.0", "net9.0", "net10.0"], type.TargetFrameworks);
        Assert.Empty(type.ConditionalSignatures);

        Assert.Equal(2, type.Members.Count);
        Assert.All(type.Members, m => Assert.Equal(["net8.0", "net9.0", "net10.0"], m.TargetFrameworks));
    }

    [Fact]
    public void MultiTfm_ConditionalTypesMembersAndSignatureDifferences_AreRepresentedDeterministically()
    {
        const string source = """
            using System;

            namespace Sample.MultiTfm;

            public interface IBaseContract { }

            public interface INet10Contract { }

            public sealed class AdaptiveClient : IBaseContract
            #if NET10_0_OR_GREATER
                , INet10Contract
            #endif
            {
                public string SharedProperty { get; } = string.Empty;

            #if NET8_0
                public string ReadPayload() => string.Empty;
                public void LegacyOnly() { }
            #else
                public ReadOnlyMemory<char> ReadPayload() => ReadOnlyMemory<char>.Empty;
            #endif

            #if NET10_0_OR_GREATER
                public void Net10Only() { }
            #endif
            }

            #if NET10_0_OR_GREATER
            public sealed class Net10OnlyFeature
            {
                public int Version => 10;
            }
            #endif
            """;

        var c8 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/AdaptiveClient.cs", ["NET8_0"]);
        var c9 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/AdaptiveClient.cs", ["NET9_0", "NET9_0_OR_GREATER"]);
        var c10 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/AdaptiveClient.cs", ["NET10_0", "NET9_0_OR_GREATER", "NET10_0_OR_GREATER"]);

        var forward = RoslynApiInventoryBuilder.Build(
            "Sample",
            "src/Sample/Sample.csproj",
            [
                new TargetCompilation("net8.0", c8),
                new TargetCompilation("net9.0", c9),
                new TargetCompilation("net10.0", c10)
            ]);

        var reversed = RoslynApiInventoryBuilder.Build(
            "Sample",
            "src/Sample/Sample.csproj",
            [
                new TargetCompilation("net10.0", c10),
                new TargetCompilation("net9.0", c9),
                new TargetCompilation("net8.0", c8)
            ]);

        // Deterministic regardless of input compilation order.
        Assert.Equal(forward.TargetFrameworks, reversed.TargetFrameworks);
        Assert.Equal(
            forward.Types.Select(t => (t.Id, t.Signature, string.Join(",", t.TargetFrameworks))),
            reversed.Types.Select(t => (t.Id, t.Signature, string.Join(",", t.TargetFrameworks))));

        // AdaptiveClient is represented once (not duplicated across TFMs) with conditional type signatures.
        var client = Assert.Single(forward.Types, t => t.Name == "AdaptiveClient");
        Assert.Equal(["net8.0", "net9.0", "net10.0"], client.TargetFrameworks);
        Assert.Equal(2, client.ConditionalSignatures.Count);
        Assert.Equal("public sealed class AdaptiveClient : IBaseContract", client.ConditionalSignatures[0].Signature);
        Assert.Equal(["net8.0", "net9.0"], client.ConditionalSignatures[0].TargetFrameworks);
        Assert.Equal("public sealed class AdaptiveClient : IBaseContract, INet10Contract", client.ConditionalSignatures[1].Signature);
        Assert.Equal(["net10.0"], client.ConditionalSignatures[1].TargetFrameworks);

        // Shared member appears once with all 3 TFMs.
        var sharedProp = Assert.Single(client.Members, m => m.Name == "SharedProperty");
        Assert.Equal(["net8.0", "net9.0", "net10.0"], sharedProp.TargetFrameworks);

        // TFM-only members carry exact TFMs and are not misattributed.
        var legacyOnly = Assert.Single(client.Members, m => m.Name == "LegacyOnly");
        Assert.Equal(["net8.0"], legacyOnly.TargetFrameworks);

        var net10Only = Assert.Single(client.Members, m => m.Name == "Net10Only");
        Assert.Equal(["net10.0"], net10Only.TargetFrameworks);

        // Method whose return type changed between net8.0 and net9.0+/net10.0 is represented as two distinct signatures.
        var readPayloads = client.Members.Where(m => m.Name == "ReadPayload").ToArray();
        Assert.Equal(2, readPayloads.Length);

        var net8Read = Assert.Single(readPayloads, m => m.Signature == "public string ReadPayload()");
        Assert.Equal(["net8.0"], net8Read.TargetFrameworks);

        var modernRead = Assert.Single(readPayloads, m => m.Signature == "public ReadOnlyMemory<char> ReadPayload()");
        Assert.Equal(["net9.0", "net10.0"], modernRead.TargetFrameworks);

        // Net10OnlyFeature appears once with only net10.0.
        var net10Feature = Assert.Single(forward.Types, t => t.Name == "Net10OnlyFeature");
        Assert.Equal(["net10.0"], net10Feature.TargetFrameworks);
        var versionProp = Assert.Single(net10Feature.Members);
        Assert.Equal(["net10.0"], versionProp.TargetFrameworks);
    }
}
