using System.Text;
using System.Text.Json;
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
            var chart = await charts.LoadAsync(chartPath, cancellationToken);

            // Validate Chart.yaml
            if (string.IsNullOrWhiteSpace(chart.Name))
                errors.Add("Chart.yaml: name is required");
            if (string.IsNullOrWhiteSpace(chart.Version))
                errors.Add("Chart.yaml: version is required");

            // Validate templates render
            if (chart.Templates.Count == 0)
                warnings.Add("No templates found in chart");

            var values = await HelmValues.BuildAsync(chart, (IEnumerable<string>?)null, valuesContent, setValues, null, null, null, cancellationToken);
            var renderer = new HelmTemplateRenderer(chart, "lint-test", "default", values);

            try
            {
                var manifest = renderer.Render();
                if (string.IsNullOrWhiteSpace(manifest))
                    warnings.Add("Chart renders to empty manifest");
            }
            catch (Exception ex)
            {
                errors.Add($"Template rendering failed: {ex.Message}");
            }

            // Check for common issues
            foreach (var (path, content) in chart.Templates)
            {
                if (content.Contains("{{", StringComparison.Ordinal) && !content.Contains("}}", StringComparison.Ordinal))
                    warnings.Add($"{path}: unclosed template expression");
            }
        }
        catch (Exception ex)
        {
            // Lint reports load failures, including cancellation, as diagnostics. Show propagates them.
            errors.Add($"Failed to load chart: {ex.Message}");
        }

        var output = new StringBuilder();
        if (warnings.Count > 0)
        {
            output.AppendLine("[WARNING]");
            foreach (var w in warnings)
                output.AppendLine($"  {w}");
        }
        if (errors.Count > 0)
        {
            output.AppendLine("[ERROR]");
            foreach (var e in errors)
                output.AppendLine($"  {e}");
        }
        if (warnings.Count == 0 && errors.Count == 0)
            output.AppendLine("Lint OK: no issues found");

        return errors.Count > 0 ? Fail(output.ToString()) : Ok(output.ToString());
    }

    // Only show manifest resolves remote references before loading.
    public async Task<CommandResult> ShowManifestAsync(
        string chartPath,
        string? version = null,
        string? valuesContent = null,
        Dictionary<string, string>? setValues = null,
        CancellationToken cancellationToken = default)
    {
        var chart = await charts.ResolveAndLoadAsync(chartPath, version,
            await contexts.GetOptionsAsync(cancellationToken), cancellationToken);
        var values = await HelmValues.BuildAsync(chart, (IEnumerable<string>?)null, valuesContent, setValues, null, null, null, cancellationToken);
        var renderer = new HelmTemplateRenderer(chart, "show", "default", values);
        return Ok(renderer.Render());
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
        return Ok(JsonSerializer.Serialize(info, JsonDefaults));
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
    {
        var chart = await charts.LoadAsync(chartPath, cancellationToken);

        foreach (var (path, content) in chart.Templates)
        {
            var fileName = Path.GetFileName(path);
            if (fileName.Equals("README.md", StringComparison.OrdinalIgnoreCase))
                return Ok(content);
        }

        // Check for README.md in chart root
        var readmePath = Path.Combine(chartPath, "README.md");
        if (File.Exists(readmePath))
            return Ok(await File.ReadAllTextAsync(readmePath, Encoding.UTF8, cancellationToken));

        return Ok("No README found for this chart.");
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
        var renderer = new HelmTemplateRenderer(chart, "show-all", "default", new Dictionary<string, object?>());
        var notes = renderer.RenderNotes();
        if (!string.IsNullOrWhiteSpace(notes))
        {
            output.AppendLine();
            output.AppendLine("---");
            output.AppendLine("# NOTES.txt");
            output.AppendLine(notes);
        }

        return Ok(output.ToString());
    }
}
