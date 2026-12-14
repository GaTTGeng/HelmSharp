using System.Text;
using HelmSharp.Chart;
using HelmSharp.Engine;
using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Inspect or render a chart without authoring files or opening a release session.</summary>
internal sealed class ChartInspectionOperation(OperationContextFactory contexts, ChartResolver charts)
{
    public async Task<CommandResult> LintAsync(
        string chartPath,
        string? valuesContent = null,
        Dictionary<string, string>? setValues = null,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        var errors = new List<string>();

        try
        {
            await CheckAsync(chartPath, valuesContent, setValues, cancellationToken, null, warnings, errors);
        }
        catch (Exception ex)
        {
            // The command surface reports load failures, including cancellation, as text.
            errors.Add($"Failed to load chart: {ex.Message}");
        }

        return Lint(warnings, errors);
    }

    internal async Task<HelmLintReport> CheckAsync(string chartPath, string? valuesContent,
        Dictionary<string, string>? setValues, CancellationToken cancellationToken, RenderAttempt? attempt,
        List<string>? warnings = null, List<string>? errors = null)
    {
        var chart = await charts.LoadAsync(chartPath, cancellationToken, attempt);
        var warningCount = 0;
        if (string.IsNullOrWhiteSpace(chart.Name))
        {
            errors?.Add("Chart.yaml: name is required");
            attempt?.Report("chart.invalid", HelmOperationPhase.Validate);
        }
        if (string.IsNullOrWhiteSpace(chart.Version))
        {
            errors?.Add("Chart.yaml: version is required");
            attempt?.Report("chart.invalid", HelmOperationPhase.Validate);
        }
        if (chart.Templates.Count == 0)
        {
            warnings?.Add("No templates found in chart");
            attempt?.Report("lint.no_templates", HelmOperationPhase.Validate);
            warningCount++;
        }

        attempt?.Enter(RenderStep.Values);
        var values = await HelmValues.BuildAsync(chart, (IEnumerable<string>?)null, valuesContent, setValues, null, null, null, cancellationToken);
        attempt?.Enter(RenderStep.Render);
        var renderer = new HelmTemplateRenderer(chart, "lint-test", "default", values);
        try
        {
            if (string.IsNullOrWhiteSpace(renderer.Render()))
            {
                warnings?.Add("Chart renders to empty manifest");
                attempt?.Report("lint.empty_manifest", HelmOperationPhase.Render);
                warningCount++;
            }
        }
        catch (Exception ex) when (attempt is null || RenderAttempt.IsRenderError(ex))
        {
            errors?.Add($"Template rendering failed: {ex.Message}");
            attempt?.Report("render.failed", HelmOperationPhase.Render);
        }

        foreach (var (path, content) in chart.Templates)
        {
            if (content.Contains("{{", StringComparison.Ordinal) && !content.Contains("}}", StringComparison.Ordinal))
            {
                warnings?.Add($"{path}: unclosed template expression");
                attempt?.Report("lint.unclosed_expression", HelmOperationPhase.Validate);
                warningCount++;
            }
        }

        return new HelmLintReport(chart.Name, chart.Version, chart.Templates.Count, warningCount);
    }

    // Only show manifest resolves remote references before loading.
    public async Task<CommandResult> ShowManifestAsync(
        string chartPath,
        string? version = null,
        string? valuesContent = null,
        Dictionary<string, string>? setValues = null,
        CancellationToken cancellationToken = default)
        => Ok(await RenderManifestAsync(chartPath, version, valuesContent, setValues, cancellationToken));

    internal async Task<string> RenderManifestAsync(string chartPath, string? version, string? valuesContent,
        Dictionary<string, string>? setValues, CancellationToken cancellationToken, RenderAttempt? attempt = null)
    {
        var chart = await charts.ResolveAndLoadAsync(chartPath, version,
            await contexts.GetOptionsAsync(cancellationToken), cancellationToken, attempt);
        attempt?.Enter(RenderStep.Values);
        var values = await HelmValues.BuildAsync(chart, (IEnumerable<string>?)null, valuesContent, setValues, null, null, null, cancellationToken);
        attempt?.Enter(RenderStep.Render);
        var renderer = new HelmTemplateRenderer(chart, "show", "default", values);
        return renderer.Render();
    }

    public async Task<CommandResult> ShowChartAsync(
        string chartPath,
        CancellationToken cancellationToken = default)
    {
        var chart = await charts.LoadAsync(chartPath, cancellationToken);
        var info = new
        {
            name = chart.Name,
            version = chart.Version,
            appVersion = chart.AppVersion,
            description = chart.Description,
            type = chart.Type ?? "application",
            deprecated = chart.Deprecated,
            home = chart.Home,
            sources = chart.Sources,
            keywords = chart.Keywords,
            maintainers = chart.Maintainers,
            dependencies = chart.Dependencies.Select(d => new { d.Name, d.Version, d.Repository, d.Condition, d.Enabled }),
            templates = chart.Templates.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList()
        };
        return Ok(FormatJson(info));
    }

    public async Task<CommandResult> ShowValuesAsync(
        string chartPath,
        CancellationToken cancellationToken = default)
    {
        var chart = await charts.LoadAsync(chartPath, cancellationToken);
        return Ok(chart.ValuesYaml);
    }

    public async Task<CommandResult> ShowReadmeAsync(
        string chartPath,
        CancellationToken cancellationToken = default)
        => Ok(await ReadReadmeAsync(chartPath, cancellationToken) ?? "No README found for this chart.");

    internal async Task<string?> ReadReadmeAsync(
        string chartPath, CancellationToken cancellationToken, RenderAttempt? attempt = null)
    {
        var chart = await charts.LoadAsync(chartPath, cancellationToken, attempt);
        foreach (var (path, content) in chart.Templates)
        {
            if (Path.GetFileName(path).Equals("README.md", StringComparison.OrdinalIgnoreCase))
                return content;
        }

        // The typed projection can also read the root README in a packaged chart.
        // Keep the original command's filesystem-only fallback unchanged.
        if (attempt is not null)
        {
            if (!chart.Files.TryGetValue("README.md", out var bytes))
                return null;
            using var reader = new StreamReader(new MemoryStream(bytes, writable: false), Encoding.UTF8);
            return await reader.ReadToEndAsync(cancellationToken);
        }

        var readmePath = Path.Combine(chartPath, "README.md");
        if (File.Exists(readmePath))
            return await File.ReadAllTextAsync(readmePath, Encoding.UTF8, cancellationToken);

        return null;
    }

    public async Task<CommandResult> ShowCrdsAsync(
        string chartPath,
        CancellationToken cancellationToken = default)
    {
        var chart = await charts.LoadAsync(chartPath, cancellationToken);
        if (chart.Crds.Count == 0)
            return Ok("No CRDs found in this chart.");

        var output = new StringBuilder();
        foreach (var crd in chart.Crds)
        {
            output.AppendLine("---");
            output.AppendLine(HelmYaml.Serialize(crd));
        }
        return Ok(output.ToString());
    }

    public async Task<CommandResult> ShowAllAsync(
        string chartPath,
        CancellationToken cancellationToken = default)
    {
        var chart = await charts.LoadAsync(chartPath, cancellationToken);

        var output = new StringBuilder();

        // Chart metadata
        output.AppendLine("---");
        output.AppendLine("# Chart.yaml");
        output.AppendLine("apiVersion: v2");
        output.AppendLine($"name: {chart.Name}");
        output.AppendLine($"version: {chart.Version}");
        if (chart.AppVersion is not null) output.AppendLine($"appVersion: {chart.AppVersion}");
        if (chart.Description is not null) output.AppendLine($"description: {chart.Description}");
        if (chart.Type is not null) output.AppendLine($"type: {chart.Type}");
        if (chart.Home is not null) output.AppendLine($"home: {chart.Home}");

        // Values
        output.AppendLine();
        output.AppendLine("---");
        output.AppendLine("# values.yaml");
        output.AppendLine(chart.ValuesYaml);

        // Templates
        output.AppendLine();
        output.AppendLine("---");
        output.AppendLine("# Templates");
        foreach (var (path, content) in chart.Templates.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            output.AppendLine($"# {path}");
            output.AppendLine(content);
        }

        // CRDs
        if (chart.Crds.Count > 0)
        {
            output.AppendLine();
            output.AppendLine("---");
            output.AppendLine("# CRDs");
            foreach (var crd in chart.Crds)
                output.AppendLine(HelmYaml.Serialize(crd));
        }

        // NOTES.txt
        var notes = RenderNotes(chart);
        if (!string.IsNullOrWhiteSpace(notes))
        {
            output.AppendLine();
            output.AppendLine("---");
            output.AppendLine("# NOTES.txt");
            output.AppendLine(notes);
        }

        return Ok(output.ToString());
    }

    internal static string RenderNotes(HelmChart chart)
        => new HelmTemplateRenderer(chart, "show-all", "default", new Dictionary<string, object?>()).RenderNotes();
}
