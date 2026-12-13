using System.Diagnostics;

namespace HelmSharp.Repo;

internal static class RepoActivities
{
    private static readonly ActivitySource Source = new("HelmSharp.Repo");

    internal static Activity? StartVersionResolution()
        => Source.StartActivity("helmsharp.chart.version.resolve", ActivityKind.Internal);
}
