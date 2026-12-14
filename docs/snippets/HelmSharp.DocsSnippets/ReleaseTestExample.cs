using HelmSharp.Action;

namespace HelmSharp.DocsSnippets;

public static class ReleaseTestExample
{
    // #region test
    public static async Task<bool> RunTestsAsync(
        IHelmOptionsProvider options, string name, string ns, CancellationToken ct)
    {
        var tests = new HelmReleaseTestOperations(options);
        var result = await tests.TestResultAsync(name, ns, timeoutSeconds: 120, cancellationToken: ct);
        foreach (var step in result.Evidence?.Steps ?? [])
            Console.WriteLine($"{step.Phase} {step.ItemIndex}: {step.Outcome}");
        foreach (var diagnostic in result.Diagnostics)
            Console.WriteLine(diagnostic.Code);

        return result.Succeeded;
    }
    // #endregion test
}
