using System.Globalization;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using static HelmSharp.Engine.TemplateData;

namespace HelmSharp.Engine;

/// <summary>Helm decodes just the first YAML document, via JSON, into a non-nil slice.</summary>
internal sealed class TemplateYamlArray
{
    private readonly Dictionary<AnchorName, object?> _anchors = [];
    private int _remainingAliases = 100_000;

    public static Slice Decode(string source)
    {
        try
        {
            var parser = new Parser(new StringReader(source));
            parser.Consume<StreamStart>();
            if (!parser.TryConsume<DocumentStart>(out _)) return [];
            var value = new TemplateYamlArray().ReadNode(parser, 0);
            parser.Consume<DocumentEnd>();
            return value is null ? [] : RequireArray(value, "error unmarshaling JSON: while decoding JSON: ");
        }
        catch (YamlException ex)
        {
            // YamlDotNet points past the end of an incomplete flow collection.
            var line = Math.Max(1, Math.Min(ex.Start.Line, source.Count(c => c == '\n') + 1));
            var detail = ex.Message.TrimEnd('.');
            var split = detail.IndexOf(", ", StringComparison.Ordinal);
            if (split >= 0 && detail.StartsWith("While ", StringComparison.Ordinal))
                detail = detail[(split + 2)..];
            return new Slice { $"error converting YAML to JSON: yaml: line {line}: {detail}" };
        }
        catch (FormatException ex)
        {
            return new Slice { $"error converting YAML to JSON: {ex.Message}" };
        }
    }

    private object? ReadNode(Parser parser, int depth)
    {
        if (depth > 64) throw new YamlException("Exceeded the template value nesting limit.");
        if (parser.TryConsume<AnchorAlias>(out var alias))
            return _anchors.TryGetValue(alias.Value, out var target)
                ? CopyAlias(target, depth)
                : throw new YamlException($"Unknown anchor '{alias.Value}'");

        var node = parser.Consume<NodeEvent>();
        object? value;
        if (node is SequenceStart)
        {
            var list = new Slice();
            while (!parser.TryConsume<SequenceEnd>(out _))
                list.Add(ReadNode(parser, depth + 1));
            value = list;
        }
        else if (node is MappingStart)
        {
            var map = new Map();
            while (!parser.TryConsume<MappingEnd>(out _))
            {
                var key = parser.Consume<Scalar>();
                var item = ReadNode(parser, depth + 1);
                if (key is { Style: ScalarStyle.Plain, Value: "<<" })
                {
                    // Explicit keys take precedence over merged mappings in either order.
                    foreach (var source in item as Slice ?? new Slice { item })
                    {
                        if (source is not Map fields) throw new YamlException("map merge requires map or sequence of maps");
                        foreach (var pair in fields) map.TryAdd(pair.Key, pair.Value);
                    }
                }
                else map[TypeConverters.ToTemplateString(ScalarValue(key))] = item;
            }
            value = map;
        }
        else value = ScalarValue((Scalar)node);
        if (!node.Anchor.IsEmpty) _anchors[node.Anchor] = value;
        return value;
    }

    // The YAML-to-JSON conversion unshares aliases. Do not expose mutable shared maps
    // or allow references to expand without a bound.
    private object? CopyAlias(object? value, int depth)
    {
        if (depth > 64 || --_remainingAliases < 0) throw new YamlException("Exceeded the YAML alias limit.");
        if (value is Map map)
        {
            var copy = new Map();
            foreach (var pair in map) copy[pair.Key] = CopyAlias(pair.Value, depth + 1);
            return copy;
        }
        if (value is not Slice list) return value;
        var result = new Slice();
        foreach (var item in list) result.Add(CopyAlias(item, depth + 1));
        return result;
    }

    private static object? ScalarValue(Scalar scalar)
    {
        var text = scalar.Value;
        if (scalar.Style != ScalarStyle.Plain || scalar.Tag == "tag:yaml.org,2002:str")
            return text;
        switch (text)
        {
            case "" or "~" or "null" or "Null" or "NULL": return null;
            case "y" or "Y" or "yes" or "Yes" or "YES" or "true" or "True" or "TRUE" or "on" or "On" or "ON": return true;
            case "n" or "N" or "no" or "No" or "NO" or "false" or "False" or "FALSE" or "off" or "Off" or "OFF": return false;
            case ".nan" or ".NaN" or ".NAN": throw new FormatException("json: unsupported value: NaN");
            case ".inf" or ".Inf" or ".INF" or "+.inf" or "+.Inf" or "+.INF": throw new FormatException("json: unsupported value: +Inf");
            case "-.inf" or "-.Inf" or "-.INF": throw new FormatException("json: unsupported value: -Inf");
        }
        if (text[0] is not (>= '0' and <= '9' or '-' or '+' or '.')) return text;
        var digits = text.Replace("_", "");
        if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
            ulong.TryParse(digits.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
            return (double)hex;
        if (digits.StartsWith("0b", StringComparison.OrdinalIgnoreCase) &&
            ulong.TryParse(digits.AsSpan(2), NumberStyles.BinaryNumber, CultureInfo.InvariantCulture, out var binary))
            return (double)binary;
        var octal = digits.StartsWith("0o", StringComparison.OrdinalIgnoreCase) ? digits[2..] : digits;
        if (digits.Length > 1 && digits[0] == '0' && octal.Length > 0 && octal.All(c => c is >= '0' and <= '7'))
        {
            double result = 0;
            foreach (var c in octal) result = result * 8 + (c - '0');
            if (double.IsFinite(result)) return result;
        }
        if (double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number))
            return number;
        return text;
    }
}
