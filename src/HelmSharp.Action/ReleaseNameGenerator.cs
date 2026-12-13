namespace HelmSharp.Action;

internal static class ReleaseNameGenerator
{
    internal static string Generate(string chartName, string? nameTemplate, TimeProvider clock)
    {
        if (!string.IsNullOrWhiteSpace(nameTemplate))
        {
            // Helm's name template supports Go template functions; only the
            // %RELEASE-NAME% placeholder is expanded here.
            return nameTemplate.Replace("%RELEASE-NAME%", chartName, StringComparison.OrdinalIgnoreCase);
        }

        // Default: chart-name + timestamp
        var baseName = Path.GetFileNameWithoutExtension(chartName);
        if (baseName.Length > 20)
            baseName = baseName[..20];
        return $"{baseName}-{clock.GetUtcNow().ToUnixTimeSeconds()}";
    }
}
