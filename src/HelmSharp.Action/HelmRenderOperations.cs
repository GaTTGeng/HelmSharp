using HelmSharp.Chart;
using HelmSharp.Repo;

namespace HelmSharp.Action;

/// <summary>
/// Typed rendering and chart inspection. Only diff reads cluster history. No operation writes to the cluster.
/// Diagnostics use fixed catalog text. Authorize the payload separately: it can contain sensitive chart or release data.
/// Caller cancellation throws <see cref="OperationCanceledException"/>; unexpected faults propagate.
/// </summary>
public sealed class HelmRenderOperations
{
    private readonly ChartResolver _charts;
    private readonly TemplateOperation _template;
    private readonly DiffOperation _diff;
    private readonly ChartInspectionOperation _inspection;

    /// <summary>Uses the supplied options provider on demand, not a snapshot of its settings.</summary>
    public HelmRenderOperations(IHelmOptionsProvider optionsProvider)
        : this(optionsProvider, new ReleaseSessionFactory(KubernetesClientFactory.CreateAsync).OpenReaderAsync)
    {
    }

    internal HelmRenderOperations(IHelmOptionsProvider optionsProvider,
        Func<HelmExecutionOptions, string?, string?, CancellationToken, Task<IReleaseReader>> openReader)
    {
        ArgumentNullException.ThrowIfNull(optionsProvider);
        var contexts = new OperationContextFactory(optionsProvider);
        _charts = new ChartResolver(contexts, static options => new HelmChartRepository(options!));
        _template = new TemplateOperation(contexts, _charts);
        _diff = new DiffOperation(contexts, _charts, openReader);
        _inspection = new ChartInspectionOperation(contexts, _charts);
    }

    /// <summary>Returns the post-rendered manifest. Use the command API for directory export.</summary>
    public Task<HelmOperationResult<HelmRender>> TemplateResultAsync(
        HelmTemplateRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new RenderAttempt(nameof(IHelmClient.TemplateAsync), cancellationToken)
            .RunAsync(request.Chart, async attempt =>
            {
                var rendered = await _template.RenderAsync(request, cancellationToken, resolveReference: true, renderNotes: false, attempt: attempt);
                return new HelmRender(rendered.Manifest);
            }, request.ReleaseName ?? string.Empty, request.OutputDir);
    }

    /// <summary>Loads a chart path and returns manifest and optional notes separately. Does not export files.</summary>
    public Task<HelmOperationResult<HelmRenderWithNotes>> TemplateWithNotesResultAsync(
        HelmTemplateRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new RenderAttempt(nameof(IHelmClient.TemplateWithNotesAsync), cancellationToken)
            .RunAsync(request.Chart, async attempt =>
            {
                var rendered = await _template.RenderAsync(request, cancellationToken, resolveReference: false, renderNotes: true, attempt: attempt);
                return new HelmRenderWithNotes(rendered.Manifest, OptionalNotes(rendered.Notes));
            }, request.ReleaseName ?? string.Empty);
    }

    /// <summary>Reads history for the explicit release name and renders the proposal without applying it.</summary>
    public Task<HelmOperationResult<HelmManifestComparison>> DiffResultAsync(
        string releaseName, HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(releaseName);
        ArgumentNullException.ThrowIfNull(request);
        return new RenderAttempt(nameof(IHelmClient.DiffAsync), cancellationToken)
            .RunAsync(request.Chart, attempt => _diff.CompareAsync(releaseName, request, cancellationToken, attempt), releaseName);
    }

    /// <summary>Returns counts on success and ordered findings as diagnostics. Warnings alone do not fail lint.</summary>
    public Task<HelmOperationResult<HelmLintReport>> LintResultAsync(
        string chartPath, string? valuesContent = null, Dictionary<string, string>? setValues = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chartPath);
        return new RenderAttempt(nameof(IHelmClient.LintAsync), cancellationToken)
            .RunAsync(chartPath, attempt => _inspection.CheckAsync(
                chartPath, valuesContent, setValues, cancellationToken, attempt));
    }

    /// <summary>Renders a chart or resolved chart reference under the show identity.</summary>
    public Task<HelmOperationResult<HelmChartManifest>> ShowManifestResultAsync(
        string chartPath, string? version = null, string? valuesContent = null,
        Dictionary<string, string>? setValues = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chartPath);
        return new RenderAttempt(nameof(IHelmClient.ShowManifestAsync), cancellationToken)
            .RunAsync(chartPath, async attempt => new HelmChartManifest(await _inspection.RenderManifestAsync(
                chartPath, version, valuesContent, setValues, cancellationToken, attempt)));
    }

    /// <summary>Returns loaded chart metadata and ordered template paths without rendering.</summary>
    public Task<HelmOperationResult<HelmChartMetadata>> ShowChartResultAsync(
        string chartPath, CancellationToken cancellationToken = default)
        => InspectAsync(nameof(IHelmClient.ShowChartAsync), chartPath,
            chart => new HelmChartMetadata(chart), cancellationToken);

    /// <summary>Returns the chart's original values.yaml text, not computed release values.</summary>
    public Task<HelmOperationResult<HelmChartDefaults>> ShowValuesResultAsync(
        string chartPath, CancellationToken cancellationToken = default)
        => InspectAsync(nameof(IHelmClient.ShowValuesAsync), chartPath,
            chart => new HelmChartDefaults(chart.ValuesYaml), cancellationToken);

    /// <summary>Returns the README if present. Missing content is not a failure.</summary>
    public Task<HelmOperationResult<HelmChartReadme>> ShowReadmeResultAsync(
        string chartPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chartPath);
        return new RenderAttempt(nameof(IHelmClient.ShowReadmeAsync), cancellationToken)
            .RunAsync(chartPath, async attempt => new HelmChartReadme(
                await _inspection.ReadReadmeAsync(chartPath, cancellationToken, attempt)));
    }

    /// <summary>Returns ordered CRD documents. A chart with no CRDs returns an empty collection.</summary>
    public Task<HelmOperationResult<HelmChartCrds>> ShowCrdsResultAsync(
        string chartPath, CancellationToken cancellationToken = default)
        => InspectAsync(nameof(IHelmClient.ShowCrdsAsync), chartPath,
            chart => new HelmChartCrds([.. chart.Crds.Select(HelmYaml.Serialize)]), cancellationToken);

    /// <summary>Loads the chart once and returns its contents and rendered notes without CLI formatting.</summary>
    public Task<HelmOperationResult<HelmChartContents>> ShowAllResultAsync(
        string chartPath, CancellationToken cancellationToken = default)
        => InspectAsync(nameof(IHelmClient.ShowAllAsync), chartPath, chart =>
            new HelmChartContents(chart, OptionalNotes(ChartInspectionOperation.RenderNotes(chart))), cancellationToken);

    private Task<HelmOperationResult<T>> InspectAsync<T>(string operation, string chartPath,
        Func<HelmChart, T> project, CancellationToken cancellationToken) where T : class
    {
        ArgumentNullException.ThrowIfNull(chartPath);
        return new RenderAttempt(operation, cancellationToken).RunAsync(chartPath, async attempt =>
        {
            var chart = await _charts.LoadAsync(chartPath, cancellationToken, attempt);
            attempt.Enter(RenderStep.Render);
            return project(chart);
        });
    }

    private static string? OptionalNotes(string notes) => string.IsNullOrWhiteSpace(notes) ? null : notes;
}
