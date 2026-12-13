using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Format chart creation output while the creator owns scaffold and starter writes.</summary>
internal static class ChartAuthoringOperation
{
    public static async Task<CommandResult> CreateAsync(
        string chartName,
        string? destination = null,
        string? starter = null,
        CancellationToken cancellationToken = default)
    {
        var path = await HelmChartCreator.CreateAsync(chartName, destination, starter, cancellationToken);
        return Ok($"Created chart: {path}");
    }
}
