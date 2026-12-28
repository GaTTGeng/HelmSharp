using System.Text;

namespace HelmSharp.ApiIndex.Tests;

public sealed class ApiIndexMarkdownRendererTests
{
    private const string TestSourceBaseUrl = "https://example.invalid/repo/blob/master";

    [Fact]
    public void RichLanguageConstructs_EnglishAndChinese_MatchSnapshots()
    {
        var fileBeta = NormalizeLf("""
            using System;
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Sample.Zeta;

            /// <summary>
            /// Generic repository with constraints, nullable annotations, overloads, and XML docs.
            /// </summary>
            /// <remarks>
            /// Supports <c>{{ .Values.name }}</c> and generic &lt;T&gt; references.
            /// </remarks>
            /// <typeparam name="TKey">Non-null lookup key.</typeparam>
            /// <typeparam name="TValue">Reference value type.</typeparam>
            public class Repository<TKey, TValue>
                where TKey : notnull
                where TValue : class, IComparable<TValue>, new()
            {
                /// <summary>
                /// Default capacity limit.
                /// </summary>
                public const int DefaultLimit = 64;

                /// <summary>
                /// Initializes a repository with an optional name.
                /// </summary>
                /// <param name="name">Optional display name.</param>
                public Repository(string? name = null) { }

                /// <summary>
                /// Current count of stored entries.
                /// </summary>
                /// <value>Always non-negative.</value>
                public int Count => 0;

                public string? UndocumentedTag { get; set; }

                /// <summary>
                /// Resolves an item by key.
                /// </summary>
                /// <param name="key">Key to locate.</param>
                /// <param name="fallback">Optional fallback value.</param>
                /// <returns>The resolved value, or <see langword="null"/> when absent.</returns>
                /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> is null.</exception>
                /// <exception cref="InvalidOperationException">Thrown when the repository is closed.</exception>
                public TValue? Find(TKey key, TValue? fallback = null) => fallback;

                /// <summary>
                /// Resolves an item asynchronously.
                /// </summary>
                /// <param name="key">Key to locate.</param>
                /// <param name="cancellationToken">Token to cancel the lookup.</param>
                /// <returns>A task returning the resolved value or null.</returns>
                public Task<TValue?> Find(TKey key, CancellationToken cancellationToken = default)
                    => Task.FromResult<TValue?>(null);

                public TResult Transform<TResult>(TKey key, Func<TValue?, TResult> selector)
                    where TResult : notnull
                    => selector(default);
            }
            """);

        var fileAlpha = NormalizeLf("""
            using System;
            using System.Collections.Generic;

            namespace Sample.Alpha;

            /// <summary>
            /// Covariant read-only projection.
            /// </summary>
            /// <typeparam name="T">Element type.</typeparam>
            public interface IProjection<out T>
            {
                IReadOnlyList<T?> Items { get; }
            }

            public static class ProjectionExtensions
            {
                /// <summary>
                /// Counts non-null items in the projection.
                /// </summary>
                /// <typeparam name="T">Reference element type.</typeparam>
                /// <param name="source">Projection to inspect.</param>
                /// <returns>Number of non-null entries.</returns>
                public static int CountNonNull<T>(this IProjection<T> source)
                    where T : class
                    => source.Items.Count;
            }
            """);

        // Deliberately pass files in reverse namespace order to prove output ordering is deterministic.
        var compilation = FixtureCompilationHelper.CreateCompilation(
        [
            ("src/HelmSharp.Sample/Zeta/Repository.cs", fileBeta),
            ("src/HelmSharp.Sample/Alpha/Projection.cs", fileAlpha)
        ],
        assemblyName: "HelmSharp.Sample");

        var inventory = RoslynApiInventoryBuilder.BuildSingle(
            "HelmSharp.Sample",
            "src/HelmSharp.Sample/HelmSharp.Sample.csproj",
            "net10.0",
            compilation);

        var renderedEn = ApiIndexMarkdownRenderer.Render(
            inventory,
            new ApiIndexRenderOptions(ApiIndexLanguage.English, TestSourceBaseUrl));
        var renderedZh = ApiIndexMarkdownRenderer.Render(
            inventory,
            new ApiIndexRenderOptions(ApiIndexLanguage.Chinese, TestSourceBaseUrl));

        AssertMatchesSnapshot("RichLanguageConstructs.en.md", renderedEn);
        AssertMatchesSnapshot("RichLanguageConstructs.zh.md", renderedZh);
    }

    [Fact]
    public void HelmHookDeletePolicy_RenderedMarkdown_MatchesSnapshot()
    {
        var source = NormalizeLf("""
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
            }

            internal sealed class HelmHookExecutor
            {
                public (string RemainingManifest, List<HelmHook> Hooks) ExtractHooks(string manifest) => (manifest, new());
            }
            """);

        var inventory = FixtureCompilationHelper.BuildSingle(
            source,
            filePath: "src/HelmSharp.Action/HelmHookExecutor.cs");

        var rendered = ApiIndexMarkdownRenderer.Render(
            inventory,
            new ApiIndexRenderOptions(ApiIndexLanguage.English, TestSourceBaseUrl));

        AssertMatchesSnapshot("HelmHookDeletePolicy.en.md", rendered);
        Assert.DoesNotContain("## `HelmHook`", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("## `HelmHookExecutor`", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("ExtractHooks", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("Manifest", rendered, StringComparison.Ordinal);
    }

    [Fact]
    public void MultiTargetFramework_ConditionalSurface_MatchesSnapshot_RegardlessOfInputOrder()
    {
        var source = NormalizeLf("""
            using System;

            namespace Sample.MultiTarget;

            /// <summary>
            /// Type with target-framework-dependent base interface and member.
            /// </summary>
            #if NET10_0_OR_GREATER
            public sealed class RuntimeBridge : IDisposable
            #else
            public sealed class RuntimeBridge
            #endif
            {
                public string Name { get; } = string.Empty;

            #if NET9_0_OR_GREATER
                /// <summary>
                /// Available on .NET 9 and newer.
                /// </summary>
                public ReadOnlySpan<char> AsSpan() => Name.AsSpan();
            #endif

            #if NET10_0_OR_GREATER
                public void Dispose() { }
            #endif
            }

            #if NET10_0_OR_GREATER
            public sealed class Net10OnlyFeature
            {
                public int Version => 10;
            }
            #endif
            """);

        var net8 = FixtureCompilationHelper.CreateCompilation(
            source,
            assemblyName: "HelmSharp.Multi",
            filePath: "src/HelmSharp.Multi/RuntimeBridge.cs",
            preprocessorSymbols: ["NET8_0", "NET8_0_OR_GREATER"]);

        var net9 = FixtureCompilationHelper.CreateCompilation(
            source,
            assemblyName: "HelmSharp.Multi",
            filePath: "src/HelmSharp.Multi/RuntimeBridge.cs",
            preprocessorSymbols: ["NET9_0", "NET8_0_OR_GREATER", "NET9_0_OR_GREATER"]);

        var net10 = FixtureCompilationHelper.CreateCompilation(
            source,
            assemblyName: "HelmSharp.Multi",
            filePath: "src/HelmSharp.Multi/RuntimeBridge.cs",
            preprocessorSymbols: ["NET10_0", "NET8_0_OR_GREATER", "NET9_0_OR_GREATER", "NET10_0_OR_GREATER"]);

        var forward = RoslynApiInventoryBuilder.Build(
            "HelmSharp.Multi",
            "src/HelmSharp.Multi/HelmSharp.Multi.csproj",
            [
                new TargetCompilation("net8.0", net8),
                new TargetCompilation("net9.0", net9),
                new TargetCompilation("net10.0", net10)
            ]);

        var reversed = RoslynApiInventoryBuilder.Build(
            "HelmSharp.Multi",
            "src/HelmSharp.Multi/HelmSharp.Multi.csproj",
            [
                new TargetCompilation("net10.0", net10),
                new TargetCompilation("net8.0", net8),
                new TargetCompilation("net9.0", net9)
            ]);

        var options = new ApiIndexRenderOptions(ApiIndexLanguage.English, TestSourceBaseUrl);
        var renderedForward = ApiIndexMarkdownRenderer.Render(forward, options);
        var renderedReversed = ApiIndexMarkdownRenderer.Render(reversed, options);

        Assert.Equal(renderedForward, renderedReversed);
        AssertMatchesSnapshot("MultiTargetFramework.en.md", renderedForward);
    }

    [Fact]
    public void UndocumentedSymbols_DoNotInventPlaceholderDocumentation()
    {
        var source = NormalizeLf("""
            namespace Sample.Undocumented;

            public sealed class PlainService
            {
                public string? Title { get; set; }
                public int Compute(string input) => input.Length;
            }
            """);

        var inventory = FixtureCompilationHelper.BuildSingle(
            source,
            filePath: "src/HelmSharp.Plain/PlainService.cs");

        var rendered = ApiIndexMarkdownRenderer.Render(
            inventory,
            new ApiIndexRenderOptions(ApiIndexLanguage.English, TestSourceBaseUrl));

        Assert.DoesNotContain("**Remarks:**", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("**Parameters:**", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("**Type parameters:**", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("**Returns:**", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("**Value:**", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("**Exceptions:**", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("No documentation", rendered, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("No summary", rendered, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TBD", rendered, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EscapeMarkdownProse_EscapesVueAndHtmlDelimiters_WhilePreservingInlineCodeSpans()
    {
        var escaped = ApiIndexMarkdownRenderer.EscapeMarkdownProse(
            "Renders {{ .Values.name }} and <revision> while keeping `{{ raw }}` and `<tag>` intact.");

        Assert.Equal(
            "Renders &#123;&#123; .Values.name &#125;&#125; and &lt;revision&gt; while keeping `{{ raw }}` and `<tag>` intact.",
            escaped);
    }

    [Theory]
    [InlineData("HelmSharp.Action", "action")]
    [InlineData("HelmSharp.Chart", "chart")]
    [InlineData("HelmSharp.Engine", "engine")]
    [InlineData("HelmSharp.Kube", "kube")]
    [InlineData("HelmSharp.PostRenderer", "postrenderer")]
    [InlineData("HelmSharp.Registry", "registry")]
    [InlineData("HelmSharp.Release", "release")]
    [InlineData("HelmSharp.Repo", "repo")]
    [InlineData("HelmSharp.Storage", "storage")]
    public void GetPackageSlug_MatchesExpectedDocsSlugs(string projectName, string expectedSlug)
    {
        Assert.Equal(expectedSlug, ApiIndexMarkdownRenderer.GetPackageSlug(projectName));
    }

    [Fact]
    public void GenerateApiReferenceScript_InvokesSemanticGenerator_WithoutLegacyRegexParser()
    {
        var repoRoot = FixtureCompilationHelper.FindRepositoryRoot();
        var scriptPath = Path.Combine(repoRoot, "docs", "scripts", "generate-api-reference.ps1");
        Assert.True(File.Exists(scriptPath), $"Expected script at {scriptPath}");

        var content = File.ReadAllText(scriptPath);
        Assert.Contains("tools/HelmSharp.ApiIndex/HelmSharp.ApiIndex.csproj", content, StringComparison.Ordinal);
        Assert.DoesNotContain("-match", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Get-PublicApi", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cli_HelpAndInvalidArguments_ReturnExpectedExitCodes()
    {
        using var helpOut = new StringWriter();
        using var helpErr = new StringWriter();
        var helpCode = await Program.RunAsync(["--help"], helpOut, helpErr);
        Assert.Equal(0, helpCode);
        Assert.Contains("--repo-root", helpOut.ToString(), StringComparison.Ordinal);
        Assert.Equal(string.Empty, helpErr.ToString());

        using var badOut = new StringWriter();
        using var badErr = new StringWriter();
        var badCode = await Program.RunAsync(["--unknown-flag"], badOut, badErr);
        Assert.Equal(2, badCode);
        Assert.Contains("Unknown argument", badErr.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void WritePages_CreatesUtf8NoBomLfFiles_AndPrunesStalePagesWhenEnabled()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"helmsharp-api-index-{Guid.NewGuid():N}");
        var enDir = Path.Combine(tempRoot, "en");
        var zhDir = Path.Combine(tempRoot, "zh");

        try
        {
            Directory.CreateDirectory(enDir);
            Directory.CreateDirectory(zhDir);
            var staleEn = Path.Combine(enDir, "stale.md");
            var staleZh = Path.Combine(zhDir, "stale.md");
            File.WriteAllText(staleEn, "stale");
            File.WriteAllText(staleZh, "stale");

            var inventory = FixtureCompilationHelper.BuildSingle(
                "namespace HelmSharp.Demo;\npublic sealed class DemoType { }",
                filePath: "src/HelmSharp.Demo/DemoType.cs");
            inventory = inventory with { ProjectName = "HelmSharp.Demo" };

            var result = ApiIndexGenerator.WritePages(
                [inventory],
                enDir,
                zhDir,
                TestSourceBaseUrl,
                pruneStaleFiles: true);

            Assert.Equal(2, result.WrittenFiles.Count);
            Assert.Equal(2, result.RemovedFiles.Count);
            Assert.False(File.Exists(staleEn));
            Assert.False(File.Exists(staleZh));

            var enPath = Path.Combine(enDir, "demo.md");
            var zhPath = Path.Combine(zhDir, "demo.md");
            Assert.True(File.Exists(enPath));
            Assert.True(File.Exists(zhPath));

            var bytes = File.ReadAllBytes(enPath);
            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
            var text = Encoding.UTF8.GetString(bytes);
            Assert.DoesNotContain("\r", text, StringComparison.Ordinal);
            Assert.EndsWith("\n", text, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private static void AssertMatchesSnapshot(string snapshotFileName, string actual)
    {
        var snapshotPath = Path.Combine(AppContext.BaseDirectory, "Snapshots", snapshotFileName);
        if (string.Equals(Environment.GetEnvironmentVariable("UPDATE_API_INDEX_SNAPSHOTS"), "1", StringComparison.Ordinal))
        {
            var repoRoot = FixtureCompilationHelper.FindRepositoryRoot();
            var sourceSnapshotPath = Path.Combine(repoRoot, "tests", "HelmSharp.ApiIndex.Tests", "Snapshots", snapshotFileName);
            Directory.CreateDirectory(Path.GetDirectoryName(sourceSnapshotPath)!);
            File.WriteAllText(sourceSnapshotPath, actual, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return;
        }

        Assert.True(
            File.Exists(snapshotPath),
            $"Snapshot file '{snapshotPath}' was not found.");

        var expected = NormalizeLf(File.ReadAllText(snapshotPath));
        Assert.Equal(expected, actual);
    }

    private static string NormalizeLf(string text)
    {
        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }
}

[Collection("MsBuildProjectInventory")]
public sealed class RealProjectApiIndexRenderingTests
{
    [MsBuildProjectFact]
    public async Task RealHelmSharpActionProject_RenderedMarkdown_IsDeterministic_AndFixesHelmHookDeletePolicy()
    {
        var repoRoot = FixtureCompilationHelper.FindRepositoryRoot();
        var actionProjectPath = Path.Combine(repoRoot, "src", "HelmSharp.Action", "HelmSharp.Action.csproj");

        var inventory = await MsBuildProjectInventoryLoader.LoadProjectAsync(
            actionProjectPath,
            new ProjectInventoryLoadOptions(Configuration: "Release", RepositoryRoot: repoRoot));

        var firstRender = ApiIndexMarkdownRenderer.Render(inventory, new ApiIndexRenderOptions(ApiIndexLanguage.English));
        var secondRender = ApiIndexMarkdownRenderer.Render(inventory, new ApiIndexRenderOptions(ApiIndexLanguage.English));

        Assert.Equal(firstRender, secondRender);
        Assert.DoesNotContain("\r", firstRender, StringComparison.Ordinal);

        // Extract the rendered HelmHookDeletePolicy section and verify ownership & source anchors.
        var startMarker = "## `HelmHookDeletePolicy`\n";
        var startIndex = firstRender.IndexOf(startMarker, StringComparison.Ordinal);
        Assert.True(startIndex >= 0, "Expected HelmHookDeletePolicy section in rendered HelmSharp.Action index.");

        var nextSectionIndex = firstRender.IndexOf("\n## `", startIndex + startMarker.Length, StringComparison.Ordinal);
        var section = nextSectionIndex >= 0
            ? firstRender[startIndex..nextSectionIndex]
            : firstRender[startIndex..];

        Assert.Contains("BeforeHookCreation = 0", section, StringComparison.Ordinal);
        Assert.Contains("HookFailed = 2", section, StringComparison.Ordinal);
        Assert.Contains("HookSucceeded = 1", section, StringComparison.Ordinal);
        Assert.Contains("https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L", section, StringComparison.Ordinal);
        Assert.DoesNotContain("DeletePolicies", section, StringComparison.Ordinal);
        Assert.DoesNotContain("ExecuteHooksAsync", section, StringComparison.Ordinal);
        Assert.DoesNotContain("## `HelmHook`", firstRender, StringComparison.Ordinal);
        Assert.DoesNotContain("## `HelmHookExecutor`", firstRender, StringComparison.Ordinal);
    }
}
