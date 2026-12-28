using System.Globalization;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;
using YamlDotNet.RepresentationModel;

namespace HelmSharp.Chart;

/// <summary>
/// YAML parse/serialize helpers tuned for Helm parity: go-yaml v3 scalar typing,
/// merge keys, deterministic key ordering, and Go-style null marshaling.
/// </summary>
public static class HelmYaml
{
    private static readonly ISerializer Serializer = new SerializerBuilder()
        .WithTypeConverter(new QuotedYamlStringConverter())
        .Build();

    /// <summary>
    /// Deserializes a YAML mapping into a case-insensitive dictionary.
    /// Returns an empty map for null, empty, or non-mapping documents.
    /// </summary>
    public static Dictionary<string, object?> DeserializeDictionary(string? yaml)
        => DeserializeDictionary(yaml, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Deserializes a YAML mapping using the supplied key comparer for every mapping level.
    /// </summary>
    /// <param name="yaml">YAML document to parse.</param>
    /// <param name="keyComparer">Comparer used to identify mapping keys.</param>
    /// <returns>An empty map for null, empty, or non-mapping documents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="keyComparer"/> is null.</exception>
    public static Dictionary<string, object?> DeserializeDictionary(string? yaml, StringComparer keyComparer)
    {
        ArgumentNullException.ThrowIfNull(keyComparer);
        if (string.IsNullOrWhiteSpace(yaml))
            return new Dictionary<string, object?>(keyComparer);

        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        if (stream.Documents.Count == 0)
            return new Dictionary<string, object?>(keyComparer);

        return ConvertYamlNode(stream.Documents[0].RootNode, keyComparer) as Dictionary<string, object?>
               ?? new Dictionary<string, object?>(keyComparer);
    }

    internal static IEnumerable<Dictionary<string, object?>> DeserializeNonEmptyMappings(string yaml)
    {
        if (string.IsNullOrWhiteSpace(yaml))
            yield break;

        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        foreach (var document in stream.Documents)
        {
            if (document.RootNode is YamlMappingNode mapping &&
                ConvertMappingNode(mapping, StringComparer.OrdinalIgnoreCase) is { Count: > 0 } values)
            {
                yield return values;
            }
        }
    }

    /// <summary>
    /// Deserializes any YAML value (scalar, list, or mapping) into its native .NET type.
    /// Returns null for YAML null / ~, string for quoted scalars, bool/long/double for
    /// typed scalars. Used by --set value coercion to match Helm's YAML-based parsing.
    /// </summary>
    public static object? DeserializeAny(string yaml)
    {
        if (string.IsNullOrEmpty(yaml))
            return string.Empty;

        return Normalize(DeserializeYamlNode(yaml));
    }

    private static object? DeserializeYamlNode(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        if (stream.Documents.Count == 0)
            return null;

        return ConvertYamlNode(stream.Documents[0].RootNode);
    }

    private static object? ConvertYamlNode(YamlNode node)
        => ConvertYamlNode(node, StringComparer.OrdinalIgnoreCase);

    private static object? ConvertYamlNode(YamlNode node, StringComparer keyComparer)
    {
        return node switch
        {
            YamlScalarNode scalar => ConvertScalarNode(scalar),
            YamlSequenceNode sequence => sequence.Children.Select(child => ConvertYamlNode(child, keyComparer)).ToList(),
            YamlMappingNode mapping => ConvertMappingNode(mapping, keyComparer),
            _ => null
        };
    }

    private static Dictionary<string, object?> ConvertMappingNode(YamlMappingNode mapping, StringComparer keyComparer)
    {
        var result = new Dictionary<string, object?>(keyComparer);

        // Collect merge keys first — they contribute entries that explicit keys override
        var merges = new List<Dictionary<string, object?>>();
        foreach (var (keyNode, valueNode) in mapping.Children)
        {
            if (keyNode is YamlScalarNode { Value: "<<" })
            {
                // YAML merge key: << : *anchor  or  << : [ *a, *b ]
                if (valueNode is YamlMappingNode mergeMapping)
                    merges.Add(ConvertMappingNode(mergeMapping, keyComparer));
                else if (valueNode is YamlSequenceNode mergeSeq)
                {
                    foreach (var item in mergeSeq.Children)
                    {
                        if (item is YamlMappingNode itemMapping)
                            merges.Add(ConvertMappingNode(itemMapping, keyComparer));
                    }
                }
            }
        }

        // Apply merges first (lower precedence — explicit keys win). When a merge
        // sequence supplies the same key more than once, the later source map
        // overwrites the earlier one within this merge layer.
        foreach (var merged in merges)
        {
            foreach (var (k, v) in merged)
                result[k] = v;
        }

        // Apply explicit keys (highest precedence)
        foreach (var (keyNode, valueNode) in mapping.Children)
        {
            if (keyNode is YamlScalarNode { Value: "<<" })
                continue; // already handled above

            var key = keyNode is YamlScalarNode sk
                ? sk.Value ?? string.Empty
                : Convert.ToString(ConvertYamlNode(keyNode, keyComparer)) ?? string.Empty;
            result[key] = ConvertYamlNode(valueNode, keyComparer);
        }

        return result;
    }

    /// <summary>
    /// Parses YAML octal literals matching Helm/go-yaml v3 behavior:
    /// <c>0o400</c> (YAML 1.2 explicit) and <c>0400</c> (YAML 1.1 implicit, digits 0–7 only).
    /// Values like <c>08</c> are not valid octal and return false.
    /// </summary>
    private static bool TryParseOctal(string value, out long result)
    {
        result = 0;
        if (value.Length < 2 || value[0] != '0')
            return false;

        var digits = value;
        if (digits.StartsWith("0o", StringComparison.OrdinalIgnoreCase))
        {
            digits = digits[2..];
            if (digits.Length == 0)
                return false;
        }
        else if (value[1] is 'x' or 'X')
        {
            return false; // hex, not octal
        }

        if (!digits.All(c => c is >= '0' and <= '7'))
            return false;

        try
        {
            result = Convert.ToInt64(digits, 8);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    private static object? ConvertScalarNode(YamlScalarNode scalar)
    {
        var value = scalar.Value;
        if (scalar.Style is ScalarStyle.SingleQuoted or ScalarStyle.DoubleQuoted
            or ScalarStyle.Literal or ScalarStyle.Folded)
            return value ?? string.Empty;
        // Honor explicit YAML tags (e.g. !!str forces string even for plain scalars
        // like `port: !!str 8080` or `flag: !!str false`)
        if (!scalar.Tag.IsEmpty)
            return value ?? string.Empty;
        if (string.IsNullOrEmpty(value))
            return null;

        if (value.Equals("null", StringComparison.OrdinalIgnoreCase) || value.Equals("~", StringComparison.Ordinal))
            return null;
        if (bool.TryParse(value, out var boolean))
            return boolean;
        // Match Helm/go-yaml v3 YAML 1.1 octal: 0o400 (explicit) and 0400 (implicit).
        // Values like 08 or 09 are not valid octal and fall through to be returned as strings.
        if (TryParseOctal(value, out var octal))
            return octal;
        if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
            return integer;
        // Only treat as float when a fraction/exponent marker is present, so bare
        // numeric-looking tokens that failed the long parse stay strings.
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
            value.Any(c => c is '.' or 'e' or 'E'))
            return number;
        return value;
    }

    /// <summary>
    /// Serializes a value to YAML matching Helm/Go output shape: map keys sorted
    /// alphabetically, ambiguous strings quoted, and null emitted as <c>null</c>.
    /// </summary>
    public static string Serialize(object? value)
    {
        if (value is null)
            return "null\n"; // Match Helm/Go yaml.Marshal(nil) -> "null\n"
        return NormalizeNullMapScalars(Serializer.Serialize(SortKeys(value)));
    }

    /// <summary>
    /// Recursively sorts dictionary keys alphabetically to match
    /// Helm/Go YAML marshaling output (Go sorts map keys by default).
    /// Pattern matching uses the same interface shapes as Normalize() for consistency.
    /// </summary>
    private static object? SortKeys(object? value)
    {
        return value switch
        {
            IDictionary<string, object?> dict => new SortedDictionary<string, object?>(
                dict.ToDictionary(kvp => kvp.Key, kvp => SortKeys(kvp.Value)),
                StringComparer.Ordinal),
            // Dictionary<object, object> is already normalized by Normalize()
            // before Serialize is called — skip it to avoid key-collision crash.
            System.Collections.IDictionary dict => new SortedDictionary<string, object?>(
                dict.Keys.Cast<object>().ToDictionary(
                    key => Convert.ToString(key) ?? string.Empty,
                    key => SortKeys(dict[key])),
                StringComparer.Ordinal),
            System.Collections.IEnumerable list when value is not string => list.Cast<object?>().Select(SortKeys).ToList(),
            string text when NeedsQuotedString(text) => new QuotedYamlString(text),
            _ => value
        };
    }

    // Strings that would re-parse as null/bool/number must be quoted on output so a
    // values round-trip preserves the original string type (Helm does the same).
    private static bool NeedsQuotedString(string value)
        => value.Equals("null", StringComparison.OrdinalIgnoreCase)
           || value.Equals("~", StringComparison.Ordinal)
           || value.Equals("true", StringComparison.OrdinalIgnoreCase)
           || value.Equals("false", StringComparison.OrdinalIgnoreCase)
           || Regex.IsMatch(value, @"^-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?$");

    // Go's yaml.Marshal emits empty map values as "key: null"; YamlDotNet emits bare
    // "key:". This rewrite restores the explicit " null" form byte-for-byte.
    private static string NormalizeNullMapScalars(string yaml)
    {
        var lines = yaml.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal)
            .Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (!Regex.IsMatch(line, @"^\s*[^:#][^:]*:\s*$"))
                continue;

            var indent = line.TakeWhile(char.IsWhiteSpace).Count();
            var next = string.Empty;
            for (var j = i + 1; j < lines.Length; j++)
            {
                if (lines[j].Length == 0)
                    continue;

                next = lines[j];
                break;
            }
            var nextIndent = next.TakeWhile(char.IsWhiteSpace).Count();
            var nextTrimmed = next.Trim();
            if (next.Length > 0 && nextIndent > indent)
                continue;
            if (nextTrimmed is "[]" or "{}" || nextTrimmed.StartsWith("- ", StringComparison.Ordinal))
                continue;

            lines[i] = line.TrimEnd() + " null";
        }

        return string.Join('\n', lines);
    }

    /// <summary>Reads a mapping entry as a string; returns null when the key is absent.</summary>
    public static string? GetString(IDictionary<string, object?> values, string key)
        => values.TryGetValue(key, out var value) ? Convert.ToString(value) : null;

    /// <summary>
    /// Converts parser-shaped graphs (object-keyed dictionaries, nested lists) into
    /// the string-keyed dictionary / list shapes the rest of the library consumes.
    /// </summary>
    // ReSharper disable once MemberCanBePrivate.Global // Normalize is part of the public YAML helper API.
    public static object? Normalize(object? value)
    {
        return value switch
        {
            Dictionary<object, object> dict => dict.ToDictionary(
                x => Convert.ToString(x.Key) ?? string.Empty,
                x => Normalize(x.Value),
                StringComparer.OrdinalIgnoreCase),
            IDictionary<string, object?> dict => dict.ToDictionary(
                x => x.Key,
                x => Normalize(x.Value),
                StringComparer.OrdinalIgnoreCase),
            IEnumerable<object> list => list.Select(Normalize).ToList(),
            _ => value
        };
    }

    // Wrapper that forces double-quoted style for strings with ambiguous scalar meaning.
    private sealed record QuotedYamlString(string Value);

    private sealed class QuotedYamlStringConverter : IYamlTypeConverter
    {
        public bool Accepts(Type type) => type == typeof(QuotedYamlString);

        public object ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
            => throw new NotSupportedException();

        public void WriteYaml(IEmitter emitter, object? value, Type type, ObjectSerializer serializer)
        {
            var quoted = (QuotedYamlString)value!;
            emitter.Emit(new Scalar(
                anchor: null,
                tag: null,
                value: quoted.Value,
                style: ScalarStyle.DoubleQuoted,
                isPlainImplicit: true,
                isQuotedImplicit: false));
        }
    }
}
