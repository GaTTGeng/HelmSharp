using System.Globalization;

namespace HelmSharp.Chart;

/// <summary>
/// Mutable inputs for building chart values. Each build takes a snapshot before reading files.
/// Reuse between calls is supported; do not mutate the inputs while they are being copied.
/// </summary>
public sealed class HelmValuesOptions
{
    /// <summary>First YAML file to read. Blank paths are ignored.</summary>
    public string? ValuesFile { get; set; }

    /// <summary>Additional YAML files in precedence order. Exact repeats of ValuesFile are skipped.</summary>
    public List<string>? ValuesFiles { get; set; }

    /// <summary>Inline YAML applied after the files and before individual overrides.</summary>
    public string? ValuesContent { get; set; }

    /// <summary>Raw file contents by values path. These strings are not file names.</summary>
    public Dictionary<string, string>? SetFileValues { get; set; }

    /// <summary>Literal strings by values path, overriding SetFileValues without coercion.</summary>
    public Dictionary<string, string>? SetStringValues { get; set; }

    /// <summary>YAML-coerced overrides by values path, applied after SetStringValues.</summary>
    public Dictionary<string, string>? SetValues { get; set; }

    /// <summary>Highest-precedence JSON overrides by values path. Unparseable input remains text.</summary>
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
