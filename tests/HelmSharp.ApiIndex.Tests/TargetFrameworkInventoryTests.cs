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

    [Fact]
    public void MultiTfm_SameShortTypeNameInDifferentNamespaces_PreservesDistinctVariants()
    {
        const string source = """
            namespace Sample.V1
            {
                public sealed class Result { }
                public interface IContract { }
            }

            namespace Sample.V2
            {
                public sealed class Result { }
                public interface IContract { }
            }

            namespace Sample.MultiTfm
            {
                public sealed class VersionedReader :
            #if NET8_0
                    Sample.V1.IContract
            #else
                    Sample.V2.IContract
            #endif
                {
            #if NET8_0
                    public Sample.V1.Result Read() => new();
                    public Sample.V1.Result Current { get; } = new();
            #else
                    public Sample.V2.Result Read() => new();
                    public Sample.V2.Result Current { get; } = new();
            #endif
                }
            }
            """;

        var c8 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/VersionedReader.cs", ["NET8_0"]);
        var c10 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/VersionedReader.cs", ["NET10_0", "NET10_0_OR_GREATER"]);

        var inventory = RoslynApiInventoryBuilder.Build(
            "Sample",
            "src/Sample/Sample.csproj",
            [
                new TargetCompilation("net8.0", c8),
                new TargetCompilation("net10.0", c10)
            ]);

        var reader = Assert.Single(inventory.Types, t => t.Name == "VersionedReader");
        Assert.Equal(["net8.0", "net10.0"], reader.TargetFrameworks);

        // Type-level interface difference with identical short name is preserved via CanonicalSignature.
        Assert.Equal(2, reader.ConditionalSignatures.Count);
        Assert.Equal("public sealed class VersionedReader : Sample.V1.IContract", reader.ConditionalSignatures[0].CanonicalSignature);
        Assert.Equal(["net8.0"], reader.ConditionalSignatures[0].TargetFrameworks);
        Assert.Equal("public sealed class VersionedReader : Sample.V2.IContract", reader.ConditionalSignatures[1].CanonicalSignature);
        Assert.Equal(["net10.0"], reader.ConditionalSignatures[1].TargetFrameworks);

        // Method variants with the same doc ID and same short Signature ("public Result Read()") are NOT silently merged.
        var readMethods = reader.Members.Where(m => m.Name == "Read").ToArray();
        Assert.Equal(2, readMethods.Length);
        Assert.All(readMethods, m => Assert.Equal("public Result Read()", m.Signature));
        Assert.Equal(["net8.0"], Assert.Single(readMethods, m => m.CanonicalSignature == "public Sample.V1.Result Read()").TargetFrameworks);
        Assert.Equal(["net10.0"], Assert.Single(readMethods, m => m.CanonicalSignature == "public Sample.V2.Result Read()").TargetFrameworks);

        // Property variants with the same doc ID and same short Signature ("public Result Current { get; }") are NOT silently merged.
        var currentProps = reader.Members.Where(m => m.Name == "Current").ToArray();
        Assert.Equal(2, currentProps.Length);
        Assert.All(currentProps, m => Assert.Equal("public Result Current { get; }", m.Signature));
        Assert.Equal(["net8.0"], Assert.Single(currentProps, m => m.CanonicalSignature == "public Sample.V1.Result Current { get; }").TargetFrameworks);
        Assert.Equal(["net10.0"], Assert.Single(currentProps, m => m.CanonicalSignature == "public Sample.V2.Result Current { get; }").TargetFrameworks);
    }

    [Fact]
    public void MultiTfm_InterfaceAbstractVsDefaultImplementation_PreservesDistinctVariants()
    {
        const string source = """
            namespace Sample.MultiTfm;

            public interface IRunner
            {
            #if NET8_0
                void Execute();
                string Label { get; }
            #else
                void Execute() { }
                string Label => "default";
            #endif
            }
            """;

        var c8 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/IRunner.cs", ["NET8_0"]);
        var c10 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/IRunner.cs", ["NET10_0", "NET10_0_OR_GREATER"]);

        var inventory = RoslynApiInventoryBuilder.Build(
            "Sample",
            "src/Sample/Sample.csproj",
            [
                new TargetCompilation("net8.0", c8),
                new TargetCompilation("net10.0", c10)
            ]);

        var runner = Assert.Single(inventory.Types, t => t.Name == "IRunner");

        var executeVariants = runner.Members.Where(m => m.Name == "Execute").ToArray();
        Assert.Equal(2, executeVariants.Length);

        var abstractExecute = Assert.Single(executeVariants, m => m.IsAbstract);
        Assert.False(abstractExecute.IsVirtual);
        Assert.Equal(["net8.0"], abstractExecute.TargetFrameworks);
        Assert.Equal("public abstract void Execute()", abstractExecute.CanonicalSignature);

        var defaultExecute = Assert.Single(executeVariants, m => !m.IsAbstract);
        Assert.True(defaultExecute.IsVirtual);
        Assert.Equal(["net10.0"], defaultExecute.TargetFrameworks);
        Assert.Equal("public virtual void Execute()", defaultExecute.CanonicalSignature);

        var labelVariants = runner.Members.Where(m => m.Name == "Label").ToArray();
        Assert.Equal(2, labelVariants.Length);
        Assert.Equal(["net8.0"], Assert.Single(labelVariants, m => m.IsAbstract).TargetFrameworks);
        Assert.Equal(["net10.0"], Assert.Single(labelVariants, m => !m.IsAbstract && m.IsVirtual).TargetFrameworks);
    }

    [Fact]
    public void MultiTfm_AbstractOverrideVsConcreteOverride_PreservesDistinctVariants()
    {
        const string source = """
            namespace Sample.MultiTfm;

            public class BaseRunner
            {
                public virtual void Execute() { }
            }

            public abstract class DerivedRunner : BaseRunner
            {
            #if NET8_0
                public abstract override void Execute();
            #else
                public override void Execute() { }
            #endif
            }
            """;

        var c8 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/DerivedRunner.cs", ["NET8_0"]);
        var c10 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/DerivedRunner.cs", ["NET10_0", "NET10_0_OR_GREATER"]);

        var inventory = RoslynApiInventoryBuilder.Build(
            "Sample",
            "src/Sample/Sample.csproj",
            [
                new TargetCompilation("net8.0", c8),
                new TargetCompilation("net10.0", c10)
            ]);

        var derived = Assert.Single(inventory.Types, t => t.Name == "DerivedRunner");
        var variants = derived.Members.Where(m => m.Name == "Execute").ToArray();
        Assert.Equal(2, variants.Length);

        var abstractOverride = Assert.Single(variants, m => m.IsAbstract);
        Assert.True(abstractOverride.IsOverride);
        Assert.Equal(["net8.0"], abstractOverride.TargetFrameworks);
        Assert.Equal("public abstract override void Execute()", abstractOverride.Signature);

        var concreteOverride = Assert.Single(variants, m => !m.IsAbstract);
        Assert.True(concreteOverride.IsOverride);
        Assert.Equal(["net10.0"], concreteOverride.TargetFrameworks);
        Assert.Equal("public override void Execute()", concreteOverride.Signature);
    }

    [Fact]
    public void MultiTfm_BoxedNumericParameterDefaults_PreservesDistinctLiteralTypes()
    {
        const string source = """
            using System.Runtime.InteropServices;

            namespace Sample.MultiTfm;

            public sealed class BoxedDefaults
            {
            #if NET8_0
                public void Run(
                    [Optional, DefaultParameterValue(1L)] object value,
                    [Optional, DefaultParameterValue((byte)1)] object small) { }
            #else
                public void Run(
                    [Optional, DefaultParameterValue(1d)] object value,
                    [Optional, DefaultParameterValue((short)1)] object small) { }
            #endif
            }
            """;

        var c8 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/BoxedDefaults.cs", ["NET8_0"]);
        var c10 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/BoxedDefaults.cs", ["NET10_0", "NET10_0_OR_GREATER"]);

        var inventory = RoslynApiInventoryBuilder.Build(
            "Sample",
            "src/Sample/Sample.csproj",
            [
                new TargetCompilation("net8.0", c8),
                new TargetCompilation("net10.0", c10)
            ]);

        var type = Assert.Single(inventory.Types, t => t.Name == "BoxedDefaults");
        var variants = type.Members.Where(m => m.Name == "Run").ToArray();
        Assert.Equal(2, variants.Length);

        var net8Variant = Assert.Single(variants, m => m.Signature == "public void Run(object value = 1L, object small = (byte)1)");
        Assert.Equal(["net8.0"], net8Variant.TargetFrameworks);

        var net10Variant = Assert.Single(variants, m => m.Signature == "public void Run(object value = 1d, object small = (short)1)");
        Assert.Equal(["net10.0"], net10Variant.TargetFrameworks);
    }

    [Fact]
    public void MultiTfm_XmlDocumentation_PrefersLatestNonNullDocumentationAcrossTfms()
    {
        const string source = """
            namespace Sample.MultiTfm;

            #if NET9_0_OR_GREATER
            /// <summary>Modern service summary for net9+.</summary>
            #else
            /// <summary>Legacy service summary for net8.</summary>
            #endif
            public sealed class DocumentedService
            {
            #if NET9_0_OR_GREATER
                /// <summary>Modern execute summary for net9+.</summary>
            #else
                /// <summary>Legacy execute summary for net8.</summary>
            #endif
                public void Execute() { }

            #if NET8_0
                /// <summary>Fallback summary only present on net8.</summary>
            #endif
                public void FallbackDoc() { }
            }
            """;

        var c8 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/DocumentedService.cs", ["NET8_0"]);
        var c9 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/DocumentedService.cs", ["NET9_0", "NET9_0_OR_GREATER"]);
        var c10 = FixtureCompilationHelper.CreateCompilation(source, "Sample", "src/Sample/DocumentedService.cs", ["NET10_0", "NET9_0_OR_GREATER", "NET10_0_OR_GREATER"]);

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

        foreach (var inventory in new[] { forward, reversed })
        {
            var type = Assert.Single(inventory.Types, t => t.Name == "DocumentedService");
            Assert.Equal("Modern service summary for net9+.", type.XmlDocumentation?.Summary);

            var execute = Assert.Single(type.Members, m => m.Name == "Execute");
            Assert.Equal("Modern execute summary for net9+.", execute.XmlDocumentation?.Summary);

            var fallback = Assert.Single(type.Members, m => m.Name == "FallbackDoc");
            Assert.Equal("Fallback summary only present on net8.", fallback.XmlDocumentation?.Summary);
        }
    }

    [Fact]
    public void NormalizePath_SiblingDirectoryWithSharedPrefix_IsNotTreatedAsRepositoryRelative()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "HelmSharpApiIndexPathBoundaryTest");
        var repoRoot = Path.Combine(baseDir, "HelmSharp");
        var inRepoFile = Path.Combine(repoRoot, "src", "InRepo.cs");
        var siblingFile = Path.Combine(baseDir, "HelmSharp2", "External.cs");
        var projectFile = Path.Combine(repoRoot, "src", "Sample.csproj");

        var compilation = FixtureCompilationHelper.CreateCompilation(
            [
                (inRepoFile, "namespace Sample; public sealed class InRepoType { }"),
                (siblingFile, "namespace Sample; public sealed class ExternalType { }")
            ],
            "Sample");

        var inventory = RoslynApiInventoryBuilder.BuildSingle(
            "Sample",
            projectFile,
            "net10.0",
            compilation,
            repositoryRoot: repoRoot);

        Assert.Equal("src/Sample.csproj", inventory.ProjectPath);

        var inRepoType = Assert.Single(inventory.Types, t => t.Name == "InRepoType");
        Assert.Equal("src/InRepo.cs", Assert.Single(inRepoType.SourceLocations).FilePath);

        var externalType = Assert.Single(inventory.Types, t => t.Name == "ExternalType");
        var externalPath = Assert.Single(externalType.SourceLocations).FilePath;
        Assert.DoesNotContain("..", externalPath, StringComparison.Ordinal);
        Assert.Equal(Path.GetFullPath(siblingFile).Replace('\\', '/'), externalPath);
    }
}
