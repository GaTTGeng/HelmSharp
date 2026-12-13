namespace HelmSharp.Action;

internal static class ValuesFileOrder
{
    /// <summary>
    /// Combines a single values file path and a list of values file paths into one enumerable.
    /// Ordering matches Helm's precedence: <paramref name="valuesFile"/> comes first (lower
    /// precedence), <paramref name="valuesFiles"/> are applied after (higher precedence on
    /// conflict, since later files override earlier ones).
    /// Skip exact matches of the single path in the list, keeping other repetitions.
    /// </summary>
    internal static IEnumerable<string>? Combine(string? valuesFile, List<string>? valuesFiles)
    {
        var result = new List<string>();
        if (!string.IsNullOrWhiteSpace(valuesFile))
            result.Add(valuesFile);
        if (valuesFiles is { Count: > 0 })
            result.AddRange(valuesFiles.Where(f => f != valuesFile));
        return result.Count > 0 ? result : null;
    }
}
