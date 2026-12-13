using System.Net;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.PostRenderer;
using HelmSharp.Release;

namespace HelmSharp.Tests;

public sealed class HelmRenderOperationsTests : IDisposable
{
    private const string Marker = "SYNTHETIC_RENDER_MARKER";
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("helmsharp-render-");
    private readonly Options _options = new();
    private HelmRenderOperations Operations => new(_options);
    private string ChartPath => _root.FullName;

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task Template_KeepsSeparatorLikeContentAndRunsPostRendererOnce()
    {
        const string transformed = "transformed\n---\n# NOTES.txt:\nnot notes";
        var calls = 0;
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("notes"), ReleaseName = "demo",
            ValuesContent = "service: { port: 8080 }",
            PostRenderer = new PostRenderer((manifest, _) =>
            {
                calls++;
                Assert.Contains("port: \"8080\"", manifest);
                return transformed;
            })
        };

        var notes = Success(await Operations.TemplateWithNotesResultAsync(request));
        Assert.Equal(1, calls);
        Assert.Equal(transformed, notes.Manifest);
        Assert.Contains("Release: demo", notes.Notes);
        Assert.Contains("Service port: 8080", notes.Notes);
        Assert.Equal(transformed, Success(await Operations.TemplateResultAsync(request)).Manifest);
        Assert.Equal(2, calls);
        Assert.Equal(4, _options.Reads);
    }

    [Fact]
    public async Task DirectoryExport_RemainsCommandOnlyAndNotesStillIgnoreIt()
    {
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("minimal"), ReleaseName = "demo",
            OutputDir = Path.Combine(ChartPath, "out")
        };
        var error = Failure(await Operations.TemplateResultAsync(request), "validation.unsupported");
        Assert.Equal("OutputDir", error.Field);
        Assert.Equal(0, _options.Reads);
        Assert.Null(Success(await Operations.TemplateWithNotesResultAsync(request)).Notes);
        Assert.False(Directory.Exists(request.OutputDir));

        var command = await new HelmClient(_options).TemplateAsync(request);
        Assert.Equal($"Templates written to: {request.OutputDir}", command.StandardOutput);
        Assert.NotEmpty(Directory.GetFiles(request.OutputDir));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Diff_UsesOnlyDeployedManifestAndRendersNextRevisionWithoutParsingHeaders(bool deployed)
    {
        const string current = "=== New Manifest ===\n\n";
        var reader = new Reader([
            new() { Status = "failed", Revision = 7, Manifest = "ignored" },
            new() { Status = deployed ? "deployed" : "uninstalled", Revision = 2, Manifest = current }
        ]);
        var operations = WithReader(reader);
        var request = new HelmUpgradeInstallRequest { Chart = TestFixtures.ChartPath("builtins"), ReleaseName = "ignored" };
        var comparison = Success(await operations.DiffResultAsync("demo", request));
        Assert.Equal(deployed ? current : null, comparison.CurrentManifest);
        Assert.Contains("release-name: \"demo\"", comparison.ProposedManifest);
        Assert.Contains("release-revision: \"8\"", comparison.ProposedManifest);
        Assert.Equal(1, reader.Reads);
        Assert.Equal(1, reader.Disposals);
    }

    [Fact]
    public async Task Diff_ReportsReadFailuresWithoutOpeningTheChart()
    {
        var reader = new Reader([]) { Failure = new HttpRequestException(Marker, null, HttpStatusCode.Forbidden) };
        var result = await WithReader(reader).DiffResultAsync("demo", new HelmUpgradeInstallRequest { Chart = Marker });
        var diagnostic = Failure(result, "kube.forbidden");
        Assert.Equal(403, diagnostic.HttpStatus);
        Assert.Equal(1, _options.Reads);
        Assert.Equal(1, reader.Disposals);
    }

    [Theory]
    [InlineData("not a label", "team", "ReleaseName")]
    [InlineData("demo", "  ", "Namespace")]
    public async Task Diff_InvalidReadScopeCannotOpenAReader(string name, string ns, string field)
    {
        var request = new HelmUpgradeInstallRequest { Chart = Marker, Namespace = ns };
        var operations = new HelmRenderOperations(_options, (_, _, _, _) =>
            throw new InvalidOperationException("Unexpected reader."));
        var result = await operations.DiffResultAsync(name, request);
        Assert.Equal(field, Failure(result, "validation.invalid_option").Field);
    }

    [Fact]
    public async Task Diff_DecodingFailureDoesNotReportStoredDetails()
    {
        var reader = new Reader([]) { Failure = new HelmReleaseStoreException(Marker, Marker, Marker, Marker) };
        var result = await WithReader(reader).DiffResultAsync("demo", new HelmUpgradeInstallRequest { Chart = Marker });
        Failure(result, "storage.read");
        Assert.Equal(1, reader.Disposals);
    }

    [Fact]
    public async Task Inspection_TakesOneSnapshotWithMetadataOrderedTemplatesAndSeparateDocuments()
    {
        await Write("Chart.yaml", """
            apiVersion: v2
            name: sample
            version: 1.2.3
            appVersion: v7
            keywords: [one, two]
            maintainers:
              - name: team
            dependencies:
              - name: sub
                version: 3.2.1
                condition: sub.enabled
            """);
        await Write("values.yaml", "port: 80\n");
        await Write("templates/z.yaml", "# values.yaml\n");
        await Write("templates/NOTES.txt", "Release: {{ .Release.Name }}");
        await Write("crds/widget.yaml", "kind: CustomResourceDefinition\nmetadata: { name: widgets.example }\n");
        var all = Success(await Operations.ShowAllResultAsync(ChartPath));
        Assert.Equal(1, _options.Reads);
        Assert.Equal("sample", all.Metadata.Name);
        Assert.Equal("1.2.3", all.Metadata.Version);
        Assert.Equal("v7", all.Metadata.AppVersion);
        Assert.Equal("application", all.Metadata.Type);
        Assert.Equal<string>(["one", "two"], all.Metadata.Keywords);
        Assert.Equal("team", Assert.Single(all.Metadata.Maintainers).Name);
        Assert.Equal("sub.enabled", Assert.Single(all.Metadata.Dependencies).Condition);
        Assert.Equal(["templates/NOTES.txt", "templates/z.yaml"], all.Templates.Keys);
        Assert.Equal("# values.yaml\n", all.Templates["templates/z.yaml"]);
        Assert.Equal("Release: show-all", all.Notes);
        Assert.Contains("widgets.example", Assert.Single(all.Crds));
        Assert.Equal("port: 80\n", all.ValuesYaml);
        Assert.Equal(all.ValuesYaml, Success(await Operations.ShowValuesResultAsync(ChartPath)).ValuesYaml);
        Assert.Equal(all.Templates.Keys, Success(await Operations.ShowChartResultAsync(ChartPath)).TemplatePaths);
        Assert.Equal(all.Crds.AsEnumerable(), Success(await Operations.ShowCrdsResultAsync(ChartPath)).Documents);
    }

    [Fact]
    public async Task Inspection_DistinguishesAbsenceFromRealPlaceholderText()
    {
        await Write("Chart.yaml", "name: sample\nversion: 1.0.0");
        Assert.Null(Success(await Operations.ShowReadmeResultAsync(ChartPath)).Content);
        Assert.Empty(Success(await Operations.ShowCrdsResultAsync(ChartPath)).Documents);
        Assert.Null(Success(await Operations.ShowAllResultAsync(ChartPath)).Notes);
        const string placeholder = "No README found for this chart.";
        await Write("README.md", placeholder);
        Assert.Equal(placeholder, Success(await Operations.ShowReadmeResultAsync(ChartPath)).Content);
        await Write("templates/readme.md", "template");
        Assert.Equal("template", Success(await Operations.ShowReadmeResultAsync(ChartPath)).Content);
    }

    [Fact]
    public async Task Readme_CanUseLoadedArchiveContentWithoutChangingLegacyFallback()
    {
        await Write("sample/Chart.yaml", "apiVersion: v2\nname: sample\nversion: 1.0.0");
        await Write("sample/README.md", "Documentation\n");
        var archive = await HelmChartPackager.PackageAsync(Path.Combine(ChartPath, "sample"), ChartPath);

        Assert.Equal("Documentation\n", Success(await Operations.ShowReadmeResultAsync(archive)).Content);
        Assert.Equal("No README found for this chart.", (await new HelmClient(_options).ShowReadmeAsync(archive)).StandardOutput);
    }

    [Fact]
    public async Task UnclassifiedCancellationAndUnexpectedPostRendererFaultsPropagate()
    {
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("minimal"), ReleaseName = "demo",
            PostRenderer = new PostRenderer((_, _) => throw new OperationCanceledException())
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Operations.TemplateWithNotesResultAsync(request));
        request.PostRenderer = new PostRenderer((_, _) => throw new ApplicationException());
        await Assert.ThrowsAsync<ApplicationException>(() => Operations.TemplateResultAsync(request));
    }

    [Fact]
    public async Task Lint_ReturnsOrderedWarningsAndCountsOrErrorsWithoutPayload()
    {
        await Write("Chart.yaml", "name: sample\nversion: 1.0.0");
        var result = await Operations.LintResultAsync(ChartPath);
        var report = Success(result);
        Assert.Equal("sample", report.Name);
        Assert.Equal(4, report.CheckCount);
        Assert.Equal(0, report.TemplateCount);
        Assert.Equal(2, report.WarningCount);
        Assert.Equal(["lint.no_templates", "lint.empty_manifest"], result.Diagnostics.Select(d => d.Code));
        Assert.All(result.Diagnostics, d => Assert.Equal(HelmDiagnosticSeverity.Warning, d.Severity));

        await Write("Chart.yaml", "name: sample");
        Failure(await Operations.LintResultAsync(ChartPath), "chart.invalid");
    }

    [Fact]
    public async Task RenderErrorsAndInvalidValues_NeverCopyInputIntoDiagnostics()
    {
        await Write("Chart.yaml", "name: sample\nversion: 1.0.0");
        await Write($"templates/{Marker}.yaml", "{{ required \"" + Marker + "\" .Values.name }}");
        Failure(await Operations.LintResultAsync(ChartPath), "render.failed");
        Failure(await Operations.ShowManifestResultAsync(ChartPath), "render.failed");
        var request = new HelmTemplateRequest { Chart = ChartPath, ReleaseName = Marker };
        Failure(await Operations.TemplateResultAsync(request), "render.failed");
        request.ValuesContent = "name: [" + Marker;
        Failure(await Operations.TemplateWithNotesResultAsync(request), "validation.invalid_option");

        var manifest = Success(await Operations.ShowManifestResultAsync(ChartPath, valuesContent: "name: valid"));
        Assert.Contains("valid", manifest.Manifest);
        Assert.Equal((await new HelmClient(_options).ShowManifestAsync(ChartPath, valuesContent: "name: valid")).StandardOutput,
            manifest.Manifest);
    }

    [Fact]
    public async Task Lint_UnclosedExpressionDoesNotIdentifyItsSourcePath()
    {
        await Write("Chart.yaml", "name: sample\nversion: 1.0.0");
        await Write($"templates/{Marker}.yaml", "kind: {{");
        var result = await Operations.LintResultAsync(ChartPath);
        Assert.Contains(result.Diagnostics, finding => finding.Code == "lint.unclosed_expression");
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result.Diagnostics));
    }

    [Fact]
    public async Task Cancellation_TakesPrecedenceOverConcurrentTimeout()
    {
        using var caller = new CancellationTokenSource();
        var reader = new Reader([]) { Failure = new TimeoutException(), Cancel = caller };
        var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WithReader(reader)
            .DiffResultAsync("demo", new HelmUpgradeInstallRequest { Chart = Marker }, caller.Token));
        Assert.Equal(caller.Token, canceled.CancellationToken);
        Assert.Equal(1, reader.Disposals);
    }

    [Fact]
    public async Task Validation_PrecedesReadsAndUnexpectedProviderFaultsStillThrow()
    {
        var blank = await Operations.TemplateResultAsync(new HelmTemplateRequest());
        Assert.Equal("Chart", Failure(blank, "validation.invalid_option").Field);
        var reader = new Reader([]);
        var request = new HelmUpgradeInstallRequest { Chart = Marker };
        var diff = await WithReader(reader).DiffResultAsync(" ", request);
        Assert.Equal("ReleaseName", Failure(diff, "validation.invalid_option").Field);
        Assert.Equal(0, _options.Reads);
        Assert.Equal(0, reader.Reads);
        Failure(await Operations.ShowChartResultAsync(ChartPath), "chart.invalid");
        Failure(await Operations.ShowValuesResultAsync(Path.Combine(ChartPath, Marker)), "operation.io");
        _options.Fail = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Operations.LintResultAsync(ChartPath));
    }

    [Fact]
    public async Task Cancellation_WinsBeforeValidationAndAfterPostRenderingOrHistory()
    {
        using var caller = new CancellationTokenSource();
        var token = new CancellationToken(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Operations.LintResultAsync("", cancellationToken: token));
        Assert.Equal(0, _options.Reads);
        var reader = new Reader([]) { Cancel = caller };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WithReader(reader).DiffResultAsync(
            "demo", new HelmUpgradeInstallRequest { Chart = Marker }, caller.Token));
        Assert.Equal(1, reader.Disposals);
        Assert.Equal(1, _options.Reads);

        using var during = new CancellationTokenSource();
        var request = new HelmTemplateRequest
        {
            Chart = TestFixtures.ChartPath("minimal"), ReleaseName = "demo",
            PostRenderer = new PostRenderer((_, _) => { during.Cancel(); return "discard"; })
        };
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Operations.TemplateResultAsync(request, during.Token));
        Assert.Equal(during.Token, error.CancellationToken);
    }

    private HelmRenderOperations WithReader(Reader reader)
        => new(_options, (_, _, _, _) => Task.FromResult<IReleaseReader>(reader));

    private async Task Write(string name, string content)
    {
        var path = Path.Combine(ChartPath, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, content);
    }

    private static T Success<T>(HelmOperationResult<T> result) where T : class
    {
        Assert.True(result.Succeeded);
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        return Assert.IsType<T>(result.Value);
    }

    private static HelmDiagnostic Failure<T>(HelmOperationResult<T> result, string code) where T : class
    {
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
        var diagnostic = Assert.Single(result.Diagnostics, d => d.Severity == HelmDiagnosticSeverity.Error);
        Assert.Equal(code, diagnostic.Code);
        return diagnostic;
    }

    private sealed class Options : IHelmOptionsProvider
    {
        public int Reads { get; private set; }
        public bool Fail { get; set; }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        {
            Reads++;
            if (Fail) throw new InvalidOperationException();
            return ValueTask.FromResult(new HelmExecutionOptions { DefaultNamespace = "team" });
        }
    }

    private sealed class Reader(IReadOnlyList<HelmReleaseRecord> records) : IReleaseReader
    {
        internal int Reads { get; private set; }
        internal int Disposals { get; private set; }
        internal Exception? Failure { get; init; }
        internal CancellationTokenSource? Cancel { get; init; }

        public Task<IReadOnlyList<HelmReleaseRecord>> HistoryAsync(string name, string ns, CancellationToken token)
        {
            Reads++;
            Cancel?.Cancel();
            if (Failure is not null) throw Failure;
            return Task.FromResult(records);
        }

        public Task<IReadOnlyList<HelmReleaseRecord>> ListAsync(string? ns, bool all, CancellationToken token)
            => throw new InvalidOperationException();

        public void Dispose() => Disposals++;
    }

    private sealed class PostRenderer(Func<string, CancellationToken, string> run) : IPostRenderer
    {
        public Task<string> RunAsync(string renderedManifest, CancellationToken cancellationToken = default)
            => Task.FromResult(run(renderedManifest, cancellationToken));
    }
}
