using HelmSharp.Action;
using HelmSharp.PostRenderer;

namespace HelmSharp.Tests;

public sealed class TemplateOperationTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("helmsharp-template-");

    public void Dispose() => _temp.Delete(recursive: true);

    [Fact]
    public void ValuesFileOrder_SkipsOnlyExactMatchesOfTheSingleFile()
    {
        Assert.Null(ValuesFileOrder.Combine(" ", []));
        Assert.Equal(new[] { "a", "b", "./a", "b" }, ValuesFileOrder.Combine("a", ["b", "a", "./a", "b"]));
    }

    [Fact]
    public async Task Template_OrdersFilesAndOverridesBeforeRenderingNotes()
    {
        var first = Path.Combine(_temp.FullName, "first.yaml");
        var second = Path.Combine(_temp.FullName, "second.yaml");
        await File.WriteAllTextAsync(first, "service: { port: 1000 }");
        await File.WriteAllTextAsync(second, "service: { port: 2000 }");
        var provider = new Options();
        var operation = Create(provider);
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("notes"),
            ReleaseName = "demo",
            ValuesFile = first,
            ValuesFiles = [second, first]
        };

        var plain = await operation.TemplateAsync(request);
        Assert.Contains("port: \"2000\"", plain.StandardOutput);
        Assert.DoesNotContain("NOTES.txt", plain.StandardOutput);

        request.ValuesContent = "service: { port: 3000 }";
        request.SetValues = new() { ["service.port"] = "4000" };
        request.SetStringValues = new() { ["service.port"] = "5000" };
        request.SetJsonValues = new() { ["service.port"] = "6000" };
        request.OutputDir = Path.Combine(_temp.FullName, "unused");
        request.PostRenderer = new PostRenderer((manifest, _) =>
        {
            Assert.Contains("port: \"6000\"", manifest);
            Assert.DoesNotContain("NOTES.txt", manifest);
            return "transformed\n";
        });

        var notes = await operation.TemplateWithNotesAsync(request);
        var facade = new HelmClient(provider, (_, _, _, _) => throw new InvalidOperationException("Unexpected cluster access."));
        var forwarded = await facade.TemplateWithNotesAsync(request);

        Assert.Equal(0, notes.ExitCode);
        Assert.Empty(notes.StandardError);
        Assert.Equal(notes.StandardOutput, forwarded.StandardOutput);
        Assert.StartsWith("transformed\n\n---\n# NOTES.txt:\n", notes.StandardOutput);
        Assert.EndsWith("Release: demo\nNamespace: team\nService port: 6000", notes.StandardOutput.ReplaceLineEndings("\n"));
        Assert.False(Directory.Exists(request.OutputDir));
        Assert.Equal(6, provider.Reads);
    }

    [Fact]
    public async Task ShowNotes_ChangesOnlyCommandDisplay_AfterPostRendering()
    {
        var options = new Options();
        var client = new HelmClient(options);
        var typed = new HelmRenderOperations(options);
        const string manifest = "apiVersion: v1\nkind: ConfigMap\nmetadata: { name: changed }\n";
        var calls = 0;
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("notes"),
            ReleaseName = "demo",
            PostRenderer = new PostRenderer((input, _) =>
            {
                calls++;
                Assert.DoesNotContain("Thank you for installing", input);
                return manifest;
            })
        };

        Assert.Equal(manifest, (await client.TemplateAsync(request)).StandardOutput);
        request.ShowNotes = true;
        var separated = (await typed.TemplateWithNotesResultAsync(request)).Value!;
        Assert.Equal(manifest, separated.Manifest);
        Assert.Contains("Release: demo", separated.Notes);
        var expected = manifest + "\n---\n# NOTES.txt:\n" + separated.Notes;
        Assert.Equal(expected, (await client.TemplateAsync(request)).StandardOutput);
        Assert.Equal(manifest, (await typed.TemplateResultAsync(request)).Value!.Manifest);
        Assert.Equal(expected, (await client.TemplateWithNotesAsync(request)).StandardOutput);
        Assert.Equal(5, calls);

        request.OutputDir = _temp.FullName;
        var result = await client.TemplateAsync(request);
        Assert.Equal($"Templates written to: {_temp.FullName}\n---\n# NOTES.txt:\n" + separated.Notes,
            result.StandardOutput);
        var file = Assert.Single(Directory.GetFiles(_temp.FullName));
        Assert.Equal("configmap-changed.yaml", Path.GetFileName(file));
        Assert.Equal(manifest.Trim(), (await File.ReadAllTextAsync(file)).Trim());
        Assert.Equal(6, calls);
    }

    [Fact]
    public async Task ShowNotes_DoesNotAddAnEmptySectionWhenTheChartHasNoNotes()
    {
        var client = new HelmClient(new Options());
        var request = new HelmTemplateRequest { Chart = TestFixtures.ChartPath("minimal"), ReleaseName = "demo" };
        var plain = (await client.TemplateAsync(request)).StandardOutput;
        request.ShowNotes = true;
        Assert.Equal(plain, (await client.TemplateAsync(request)).StandardOutput);
        request.OutputDir = _temp.FullName;
        Assert.Equal($"Templates written to: {_temp.FullName}", (await client.TemplateAsync(request)).StandardOutput);
    }

    [Fact]
    public async Task Template_WritesPostRenderedDocumentsOnlyUnderTheRelease()
    {
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("minimal"),
            ReleaseName = "demo",
            OutputDir = _temp.FullName,
            UseReleaseName = true,
            PostRenderer = new PostRenderer((_, _) =>
                "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: changed\n---\nmessage: extra\n")
        };
        var result = await Create(new Options()).TemplateAsync(request);
        var dir = Path.Combine(_temp.FullName, request.ReleaseName);
        Assert.Equal($"Templates written to: {dir}", result.StandardOutput);
        Assert.Empty(Directory.GetFiles(_temp.FullName));
        Assert.Equal(2, Directory.GetFiles(dir).Length);
        Assert.Contains("name: changed", await File.ReadAllTextAsync(Path.Combine(dir, "configmap-changed.yaml")));
        Assert.Equal("message: extra", (await File.ReadAllTextAsync(Path.Combine(dir, "manifest-1.yaml"))).Trim());
    }

    [Fact]
    public async Task Template_DisambiguatesSameKindAndNameAcrossNamespaces()
    {
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("minimal"),
            ReleaseName = "demo",
            OutputDir = _temp.FullName,
            PostRenderer = new PostRenderer((_, _) =>
                "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: shared\n  namespace: alpha\n---\napiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: shared\n  namespace: beta\n")
        };

        var result = await Create(new Options()).TemplateAsync(request);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(2, Directory.GetFiles(_temp.FullName).Length);
        Assert.Contains("namespace: alpha", await File.ReadAllTextAsync(
            Path.Combine(_temp.FullName, "configmap-alpha-shared.yaml")));
        Assert.Contains("namespace: beta", await File.ReadAllTextAsync(
            Path.Combine(_temp.FullName, "configmap-beta-shared.yaml")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Template_ReservesUniqueAndPositionalNamesBeforeDisambiguation(bool useReleaseName)
    {
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("minimal"),
            ReleaseName = "demo",
            OutputDir = _temp.FullName,
            UseReleaseName = useReleaseName,
            PostRenderer = new PostRenderer((_, _) =>
                "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: shared\n  namespace: alpha\n---\n" +
                "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: shared\n  namespace: beta\n---\n" +
                "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: alpha-shared\n---\n" +
                "apiVersion: example.com/v1\nkind: Manifest\nmetadata:\n  name: '4'\n---\n" +
                "message: positional\n")
        };
        var dir = useReleaseName
            ? Path.Combine(_temp.FullName, request.ReleaseName)
            : _temp.FullName;

        var result = await Create(new Options()).TemplateAsync(request);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(5, Directory.GetFiles(dir).Length);
        Assert.Contains("namespace: alpha", await File.ReadAllTextAsync(
            Path.Combine(dir, "configmap-alpha-shared-2.yaml")));
        Assert.Contains("namespace: beta", await File.ReadAllTextAsync(
            Path.Combine(dir, "configmap-beta-shared.yaml")));
        Assert.Contains("name: alpha-shared", await File.ReadAllTextAsync(
            Path.Combine(dir, "configmap-alpha-shared.yaml")));
        Assert.Contains("kind: Manifest", await File.ReadAllTextAsync(
            Path.Combine(dir, "manifest-team-4.yaml")));
        Assert.Equal("message: positional", (await File.ReadAllTextAsync(
            Path.Combine(dir, "manifest-4.yaml"))).Trim());
    }

    [Fact]
    public async Task Template_UsesShortFallbackForLongDisambiguatedNames()
    {
        var name = string.Join(".", Enumerable.Repeat(new string('x', 50), 4));
        var firstNamespace = new string('a', 63);
        var secondNamespace = new string('b', 63);
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("minimal"),
            ReleaseName = "demo",
            OutputDir = _temp.FullName,
            PostRenderer = new PostRenderer((_, _) =>
                $"apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: {name}\n  namespace: {firstNamespace}\n---\n" +
                $"apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: {name}\n  namespace: {secondNamespace}\n")
        };

        var result = await Create(new Options()).TemplateAsync(request);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(2, Directory.GetFiles(_temp.FullName).Length);
        Assert.Contains($"namespace: {firstNamespace}", await File.ReadAllTextAsync(
            Path.Combine(_temp.FullName, "manifest-0.yaml")));
        Assert.Contains($"namespace: {secondNamespace}", await File.ReadAllTextAsync(
            Path.Combine(_temp.FullName, "manifest-1.yaml")));
    }

    [Fact]
    public async Task Template_PropagatesResolverFailureBeforeLoadingOrReadingValues()
    {
        var provider = new Options();
        var request = new HelmTemplateRequest
        {
            Chart = "https://repo.test/chart.tgz",
            ValuesFile = Path.Combine(_temp.FullName, "missing")
        };
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Create(provider).TemplateAsync(request));
        Assert.Equal("repository", error.Message);
        Assert.Equal(1, provider.Reads);
    }

    [Fact]
    public async Task Template_RenderFailurePrecedesPostRenderingAndDirectoryCreation()
    {
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("error-required"),
            ReleaseName = "demo",
            OutputDir = Path.Combine(_temp.FullName, "invalid"),
            PostRenderer = new PostRenderer((_, _) => throw new InvalidOperationException("Unexpected post-render."))
        };
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Create(new Options()).TemplateAsync(request));
        Assert.Contains("missing value for name", error.ToString());
        Assert.False(Directory.Exists(request.OutputDir));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PostRendererCancellation_PropagatesWithoutWritingFiles(bool notes)
    {
        using var caller = new CancellationTokenSource();
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("notes"),
            ReleaseName = "demo",
            OutputDir = Path.Combine(_temp.FullName, "canceled"),
            PostRenderer = new PostRenderer((_, token) =>
            {
                Assert.Equal(caller.Token, token);
                caller.Cancel();
                token.ThrowIfCancellationRequested();
                throw new InvalidOperationException("Expected caller cancellation.");
            })
        };
        var operation = Create(new Options());
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => notes
            ? operation.TemplateWithNotesAsync(request, caller.Token)
            : operation.TemplateAsync(request, caller.Token));
        Assert.Equal(caller.Token, error.CancellationToken);
        Assert.False(Directory.Exists(request.OutputDir));
    }

    [Fact]
    public async Task IncludeCrds_OptInPrependsActiveChartFilesAfterPostRendering()
    {
        var chart = await WriteChartWithCrds();
        var options = new Options();
        var client = new HelmClient(options);
        var typed = new HelmRenderOperations(options);
        var request = new HelmTemplateRequest { Chart = chart, ReleaseName = "demo" };
        const string changed = "# post-rendered\napiVersion: v1\nkind: ConfigMap\nmetadata: { name: changed }\n";
        var calls = 0;
        request.PostRenderer = new PostRenderer((manifest, _) =>
        {
            calls++;
            Assert.Contains("name: original", manifest);
            Assert.Contains("now-enabled: \"true\"", manifest);
            Assert.DoesNotContain("root.example.org", manifest);
            Assert.DoesNotContain("active.example.org", manifest);
            Assert.DoesNotContain("inactive.example.org", manifest);
            Assert.DoesNotContain("NOTES.txt", manifest);
            return changed;
        });

        Assert.Equal(changed, (await client.TemplateAsync(request)).StandardOutput);

        request.IncludeCRDs = true;
        var combined = (await client.TemplateAsync(request)).StandardOutput;
        Assert.StartsWith("---\n# Keep the CRD's original case, quotes and comments.\n", combined);
        Assert.Contains("Widget: { type: string }", combined);
        Assert.Contains("widget: { type: integer }", combined);
        Assert.DoesNotContain("inactive.example.org", combined);
        Assert.Contains("active.example.org", combined);
        Assert.True(combined.IndexOf("root.example.org", StringComparison.Ordinal) <
                    combined.IndexOf("active.example.org", StringComparison.Ordinal));
        Assert.EndsWith("---\n" + changed, combined);
        Assert.Equal(combined, (await typed.TemplateResultAsync(request)).Value!.Manifest);

        var notes = (await typed.TemplateWithNotesResultAsync(request)).Value!;
        Assert.Equal(combined, notes.Manifest);
        Assert.Equal("Release: demo", notes.Notes);
        Assert.Equal(combined + "\n---\n# NOTES.txt:\nRelease: demo",
            (await client.TemplateWithNotesAsync(request)).StandardOutput);
        Assert.Equal(5, calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IncludeCrds_ControlsDirectoryExportWithoutChangingNames(bool include)
    {
        var chart = await WriteChartWithCrds();
        var request = new HelmTemplateRequest
        {
            Chart = chart,
            ReleaseName = "demo",
            OutputDir = Path.Combine(_temp.FullName, "output"),
            UseReleaseName = true,
            IncludeCRDs = include
        };

        var result = await new HelmClient(new Options()).TemplateAsync(request);
        var dir = Path.Combine(request.OutputDir, request.ReleaseName);
        Assert.Equal($"Templates written to: {dir}", result.StandardOutput);
        var files = Directory.EnumerateFiles(dir).Select(Path.GetFileName).Order(StringComparer.Ordinal);
        string[] expected = include
            ? ["configmap-original.yaml", "customresourcedefinition-active.example.org.yaml",
                "customresourcedefinition-root.example.org.yaml"]
            : ["configmap-original.yaml"];
        Assert.Equal(expected, files);
        if (include)
            Assert.Equal(await File.ReadAllTextAsync(Path.Combine(chart, "crds", "root.yaml")),
                await File.ReadAllTextAsync(Path.Combine(dir, "customresourcedefinition-root.example.org.yaml")));
    }

    private async Task<string> WriteChartWithCrds()
    {
        var chart = Path.Combine(_temp.FullName, "chart");
        await Write("Chart.yaml", """
            apiVersion: v2
            name: demo
            version: 1.0.0
            dependencies:
              - name: active
                version: 1.0.0
              - name: inactive
                version: 1.0.0
                condition: inactive.enabled
            """);
        await Write("values.yaml", "inactive: { enabled: false }");
        // Changing values while executing a template must not reactivate a
        // dependency that was disabled when Helm selected the templates to render.
        await Write("templates/main.yaml", """
            {{ $_ := set .Values.inactive "enabled" true -}}
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: original
            data:
              now-enabled: {{ .Values.inactive.enabled | quote }}
            """);
        await Write("templates/NOTES.txt", "Release: {{ .Release.Name }}");
        await Write("crds/root.yaml", """
            # Keep the CRD's original case, quotes and comments.
            apiVersion: apiextensions.k8s.io/v1
            kind: CustomResourceDefinition
            metadata:
              name: root.example.org
            spec:
              group: example.org
              scope: Namespaced
              names: { kind: Root, plural: root, singular: root }
              versions:
                - name: v1
                  served: true
                  storage: true
                  schema:
                    openAPIV3Schema:
                      type: object
                      properties:
                        Widget: { type: string }
                        widget: { type: integer }
            """);

        foreach (var sub in new[] { "active", "inactive" })
        {
            await Write($"charts/{sub}/Chart.yaml", $"apiVersion: v2\nname: {sub}\nversion: 1.0.0\n");
            await Write($"charts/{sub}/crds/{sub}.yaml",
                $"apiVersion: apiextensions.k8s.io/v1\nkind: CustomResourceDefinition\nmetadata: {{ name: {sub}.example.org }}\n");
        }
        return chart;

        async Task Write(string relativePath, string content)
        {
            var path = Path.Combine(chart, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, content);
        }
    }

    private static TemplateOperation Create(Options provider)
    {
        var contexts = new OperationContextFactory(provider);
        return new TemplateOperation(contexts, new ChartResolver(contexts,
            _ => throw new InvalidOperationException("repository")));
    }

    private sealed class Options : IHelmOptionsProvider
    {
        public int Reads { get; private set; }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        {
            Reads++;
            return ValueTask.FromResult(new HelmExecutionOptions { DefaultNamespace = "team" });
        }
    }

    private sealed class PostRenderer(Func<string, CancellationToken, string> run) : IPostRenderer
    {
        public Task<string> RunAsync(string renderedManifest, CancellationToken cancellationToken = default)
            => Task.FromResult(run(renderedManifest, cancellationToken));
    }
}
