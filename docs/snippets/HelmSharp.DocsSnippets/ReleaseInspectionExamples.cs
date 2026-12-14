using HelmSharp.Action;

namespace HelmSharp.DocsSnippets;

public static class ReleaseInspectionExamples
{
    // #region status
    public static async Task<(int HttpStatus, int? Revision, string? State)> ReadStatusAsync(
        HelmReleaseInspection releases, string name, string ns, CancellationToken ct)
    {
        var result = await releases.StatusResultAsync(name, ns, cancellationToken: ct);
        if (result.Value is { } status)
            return (200, status.Revision, status.Status);

        return result.Diagnostics[0].Code switch
        {
            "validation.invalid_option" => (400, null, null),
            "release.not_found" => (404, null, null),
            _ => (502, null, null)
        };
    }
    // #endregion status

    // #region values
    public static async Task<HelmOperationResult<HelmReleaseValues>> ReadComputedAsync(
        HelmReleaseInspection releases, string name, string ns, int revision,
        Action<string> reportWarning, CancellationToken ct)
    {
        var result = await releases.GetValuesResultAsync(
            name, ns, allValues: true, revision: revision, cancellationToken: ct);
        foreach (var diagnostic in result.Diagnostics)
            if (diagnostic.Severity == HelmDiagnosticSeverity.Warning)
                reportWarning(diagnostic.Code);

        return result;
    }
    // #endregion values
}
