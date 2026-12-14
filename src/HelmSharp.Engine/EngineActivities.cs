using System.Diagnostics;

namespace HelmSharp.Engine;

/// <summary>One process-lifetime source. Neither identifier depends on the chart or release.</summary>
internal static class EngineActivities
{
    private static readonly ActivitySource Source = new("HelmSharp.Engine");

    internal static Activity? StartRender()
        => Source.StartActivity("helmsharp.template.render", ActivityKind.Internal);
}
