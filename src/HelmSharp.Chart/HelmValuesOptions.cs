using System.Globalization;

namespace HelmSharp.Chart;

/// <summary>
/// Mutable inputs for building chart values. Each call snapshots the collections, not the file contents.
/// Reuse between calls is supported; do not mutate the inputs while they are being copied.
/// Override keys use dotted names and optional list indices, for example <c>servers[0].port</c>.
/// </summary>
public sealed class HelmValuesOptions
{
    /// <summary>First YAML path, read at build time. Blank paths are ignored.</summary>
    public string? ValuesFile { get; set; }

    /// <summary>Additional YAML paths in order, later files winning. Exact repeats of ValuesFile are skipped; other duplicates are read again.</summary>
    public List<string>? ValuesFiles { get; set; }

    /// <summary>Inline YAML applied after the files. Maps merge recursively; scalars and lists replace earlier values.</summary>
    public string? ValuesContent { get; set; }

    /// <summary>Raw contents for --set-file. Read the file first; passing a file name stores the name itself. Whitespace is preserved.</summary>
    public Dictionary<string, string>? SetFileValues { get; set; }

    /// <summary>Literal --set-string overrides, applied after SetFileValues. Use for tags such as <c>001</c> that must keep leading zeroes.</summary>
    public Dictionary<string, string>? SetStringValues { get; set; }

    /// <summary>YAML-coerced --set overrides, applied after SetStringValues. For example, <c>2</c> becomes an integer.</summary>
    public Dictionary<string, string>? SetValues { get; set; }

    /// <summary>Highest-precedence --set-json overrides. Objects and arrays become structured values; malformed JSON remains text.</summary>
    public Dictionary<string, string>? SetJsonValues { get; set; }

    internal HelmValuesOptions Snapshot() => new()
    {
        ValuesFile = ValuesFile,
        ValuesFiles = ValuesFiles?.ToList(),
        ValuesContent = ValuesContent,
        SetFileValues = CopyOverrides(SetFileValues, nameof(SetFileValues)),
        SetStringValues = CopyOverrides(SetStringValues, nameof(SetStringValues)),
        SetValues = CopyOverrides(SetValues, nameof(SetValues)),
        SetJsonValues = CopyOverrides(SetJsonValues, nameof(SetJsonValues))
    };

    private static Dictionary<string, string>? CopyOverrides(Dictionary<string, string>? entries, string source)
    {
        if (entries is null)
            return null;

        var copy = new Dictionary<string, string>(entries.Count, entries.Comparer);
        foreach (var (key, value) in entries)
        {
            if (!IsValidPath(key))
                throw new ArgumentException($"Invalid values path '{key}'.", source);
            if (value is null)
                throw new ArgumentException($"The override for '{key}' cannot be null.", source);
            copy.Add(key, value);
        }

        return copy;
    }

    private static bool IsValidPath(string path)
    {
        // Validate the entire path, not just the tokens the legacy path writer recognizes.
        foreach (var segment in path.Split('.'))
        {
            var bracket = segment.IndexOf('[');
            var name = bracket < 0 ? segment : segment[..bracket];
            if (string.IsNullOrWhiteSpace(name) || name.Contains(']'))
                return false;

            if (bracket >= 0)
            {
                if (!segment.EndsWith(']'))
                    return false;

                var index = segment.AsSpan(bracket + 1, segment.Length - bracket - 2);
                if (index.ContainsAnyExceptInRange('0', '9') ||
                    !int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out _))
                    return false;
            }
        }

        return true;
    }
}
