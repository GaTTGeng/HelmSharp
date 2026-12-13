using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.DocsSnippets;

public static class ValuesExamples
{
    // #region values-preview
    public static async Task<string> RenderPreviewAsync(
        string chartPath, CancellationToken cancellationToken = default)
    {
        var chart = await HelmChartLoader.LoadAsync(chartPath, cancellationToken);
        var values = await HelmValues.BuildAsync(chart, new HelmValuesOptions
        {
            SetValues = new() { ["replicaCount"] = "2" },
            SetStringValues = new() { ["image.tag"] = "001" }
        }, cancellationToken);

        return new HelmTemplateRenderer(chart, "demo", "default", values).Render();
    }
    // #endregion values-preview

    // #region values-layered
    public static async Task<Dictionary<string, object?>> BuildLayeredValuesAsync(
        HelmChart chart, string basePath, string environmentPath, string bannerPath,
        CancellationToken cancellationToken = default)
    {
        var banner = await File.ReadAllTextAsync(bannerPath, cancellationToken);
        var options = new HelmValuesOptions
        {
            ValuesFile = basePath,
            ValuesFiles = [environmentPath],
            ValuesContent = "replicaCount: 4",
            SetFileValues = new() { ["banner.text"] = banner },
            SetStringValues = new() { ["image.tag"] = "001" },
            SetValues = new() { ["replicaCount"] = "5" },
            SetJsonValues = new()
            {
                ["service.ports"] = """[{"name":"http","port":80}]"""
            }
        };

        return await HelmValues.BuildAsync(chart, options, cancellationToken);
    }
    // #endregion values-layered
}
