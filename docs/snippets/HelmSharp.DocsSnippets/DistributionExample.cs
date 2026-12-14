using HelmSharp.Action;

namespace HelmSharp.DocsSnippets;

public static class DistributionExample
{
    // #region package
    public static async Task<string?> PackageAsync(
        IHelmOptionsProvider options, string chartPath, string destination, CancellationToken ct)
    {
        var charts = new HelmDistributionOperations(options);
        var result = await charts.PackageResultAsync(chartPath, destination, cancellationToken: ct);
        foreach (var diagnostic in result.Diagnostics)
            Console.Error.WriteLine($"{diagnostic.Operation}: {diagnostic.Code}");

        return result.Value?.ArchivePath;
    }
    // #endregion package
}
