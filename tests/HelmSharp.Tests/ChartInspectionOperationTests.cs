using System.Text.Json;
using HelmSharp.Action;

namespace HelmSharp.Tests;

public sealed class ChartInspectionOperationTests : IDisposable
{
    private readonly DirectoryInfo _chart = Directory.CreateTempSubdirectory("helmsharp-inspect-");
    private readonly Options _options = new();
    private readonly ChartInspectionOperation _inspection;

    public ChartInspectionOperationTests()
    {
        var contexts = new OperationContextFactory(_options);
        var charts = new ChartResolver(contexts, _ => throw new InvalidOperationException("remote resolution"));
        _inspection = new ChartInspectionOperation(contexts, charts);
    }

    public void Dispose() => _chart.Delete(recursive: true);

    [Fact]
    public async Task MissingMetadata_IsALintDiagnosticButShowThrows()
    {
        var path = _chart.FullName;
        var message = $"Chart.yaml was not found in chart {path}.";
        var result = await _inspection.LintAsync(path);
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.StandardOutput);
        Assert.Equal(Lines("[ERROR]", $"  Failed to load chart: {message}"), result.StandardError);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _inspection.ShowChartAsync(path));
        Assert.Equal(message, error.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Lint_ListsWarningsBeforeErrorsAndOnlyFailsOnErrors(bool valid)
    {
        await WriteAsync("Chart.yaml", valid ? "name: demo\nversion: 1.2.3" : "name: ' '\n");
        var warnings = Lines("[WARNING]", "  No templates found in chart", "  Chart renders to empty manifest");
        var result = await _inspection.LintAsync(_chart.FullName);
        Assert.Equal(valid ? 0 : 1, result.ExitCode);
        Assert.Equal(valid ? warnings : "", result.StandardOutput);
        Assert.Equal(valid ? "" : warnings + Lines("[ERROR]", "  Chart.yaml: name is required",
            "  Chart.yaml: version is required"), result.StandardError);
    }

    [Fact]
    public async Task LintAndManifest_UseSuppliedValuesAndTheFixedShowIdentity()
    {
        await WriteAsync("Chart.yaml", "name: demo\nversion: 1.2.3");
        await WriteAsync("templates/config.yaml", """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: {{ .Release.Name }}-{{ required "name is missing" .Values.name }}
              namespace: {{ .Release.Namespace }}
            """);
        var path = _chart.FullName;
        var failure = await _inspection.LintAsync(path);
        Assert.Equal(1, failure.ExitCode);
        Assert.Contains("Template rendering failed:", failure.StandardError);
        Assert.Contains("name is missing", failure.StandardError);
        Assert.Equal(Lines("Lint OK: no issues found"),
            (await _inspection.LintAsync(path, "name: provided")).StandardOutput);

        var overrides = new Dictionary<string, string> { ["name"] = "override" };
        var direct = await _inspection.ShowManifestAsync(path, null, "name: inline", overrides);
        Assert.Equal(4, _options.Reads); // One read per lint, two for resolving and loading show manifest.
        Assert.Contains("name: show-override", direct.StandardOutput);
        Assert.Contains("namespace: default", direct.StandardOutput);
        var client = new HelmClient(_options, (_, _, _, _) => throw new InvalidOperationException("cluster access"));
        var forwarded = await client.ShowManifestAsync(path, null, "name: inline", overrides);
        Assert.Equal(direct.StandardOutput, forwarded.StandardOutput);
        Assert.Equal(0, forwarded.ExitCode);
        Assert.Empty(forwarded.StandardError);
    }

    [Fact]
    public async Task Show_UsesOriginalTextAndOrdinalTemplateOrderBeforeCrdsAndNotes()
    {
        const string values = "replicas: 2\n";
        await WriteAsync("Chart.yaml", "name: demo\nversion: 1.2.3");
        await WriteAsync("values.yaml", values);
        await WriteAsync("README.md", "root");
        var path = _chart.FullName;
        Assert.Equal("root", (await _inspection.ShowReadmeAsync(path)).StandardOutput);
        await WriteAsync("templates/readme.md", "template\n");
        await WriteAsync("templates/NOTES.txt", "Release: {{ .Release.Name }}");
        await WriteAsync("crds/web.yaml", "kind: CustomResourceDefinition\nmetadata:\n  name: web.example\n");

        Assert.Equal("template\n", (await _inspection.ShowReadmeAsync(path)).StandardOutput);
        Assert.Equal(values, (await _inspection.ShowValuesAsync(path)).StandardOutput);
        using var metadata = JsonDocument.Parse((await _inspection.ShowChartAsync(path)).StandardOutput);
        Assert.Equal("application", metadata.RootElement.GetProperty("type").GetString());
        Assert.Equal(new[] { "templates/NOTES.txt", "templates/readme.md" },
            metadata.RootElement.GetProperty("templates").EnumerateArray().Select(item => item.GetString()));
        var crds = (await _inspection.ShowCrdsAsync(path)).StandardOutput;
        Assert.StartsWith(Lines("---"), crds);
        Assert.Contains("web.example", crds);
        var all = (await _inspection.ShowAllAsync(path)).StandardOutput;
        Assert.StartsWith(Lines("---", "# Chart.yaml", "apiVersion: v2", "name: demo", "version: 1.2.3"), all);
        Assert.Contains(Lines("# values.yaml", values, "", "---", "# Templates", "# templates/NOTES.txt",
            "Release: {{ .Release.Name }}", "# templates/readme.md", "template\n", "", "---", "# CRDs"), all);
        Assert.EndsWith(Lines("---", "# NOTES.txt", "Release: show-all"), all);
    }

    [Fact]
    public async Task ShowManifest_PropagatesResolutionFailureBeforeReadingLoadOptions()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _inspection.ShowManifestAsync("https://charts.test/demo.tgz"));
        Assert.Equal("remote resolution", error.Message);
        Assert.Equal(1, _options.Reads);
    }

    [Fact]
    public async Task Cancellation_IsReportedByLintAndPropagatedByShow()
    {
        var token = new CancellationToken(canceled: true);
        var lint = await _inspection.LintAsync(_chart.FullName, cancellationToken: token);
        Assert.Equal(1, lint.ExitCode);
        Assert.Equal(Lines("[ERROR]", "  Failed to load chart: canceled inspection"), lint.StandardError);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _inspection.ShowValuesAsync(_chart.FullName, token));
        Assert.Equal(token, error.CancellationToken);
    }

    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines) + Environment.NewLine;

    private async Task WriteAsync(string relativePath, string content)
    {
        var path = Path.Combine(_chart.FullName, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, content);
    }

    private sealed class Options : IHelmOptionsProvider
    {
        public int Reads { get; private set; }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        {
            Reads++;
            if (cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException("canceled inspection", cancellationToken);
            return ValueTask.FromResult(new HelmExecutionOptions { DefaultNamespace = "ignored" });
        }
    }
}
