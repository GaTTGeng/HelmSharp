using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace HelmSharp.Engine;

/// <summary>Helm's toYamlPretty uses a two-space block encoder, not the normal toYaml marshaler.</summary>
internal static class PrettyYaml
{
    private static readonly EmitterSettings Settings = new EmitterSettings()
        .WithBestIndent(2).WithIndentedSequences().WithNewLine("\n");

    // Keep scalars that a YAML reader could resolve as another type as strings.
    private static readonly Regex Ambiguous = new(
        @"^(?:~|null|Null|NULL|true|True|TRUE|false|False|FALSE|[yYnN]|yes|Yes|YES|no|No|NO|on|On|ON|off|Off|OFF|" +
        @"[-+]?(?:\.inf|\.Inf|\.INF|\.nan|\.NaN|\.NAN|0[xX][\da-fA-F_]+|0[bB][01_]+|0[oO][0-7_]+|" +
        @"(?:[0-9][0-9_]*(?:\.[0-9_]*)?|\.[0-9][0-9_]*)(?:[eE][-+]?[0-9]+)?|[0-9]+(?::[0-5]?[0-9])+)|" +
        @"[0-9]{4}-[0-9]{1,2}-[0-9]{1,2}(?:[Tt ].+)?)\z", RegexOptions.NonBacktracking);

    // go-yaml compares numeric runs by value: item2, item02, item10. Compare
    // digits rather than parsing an integer so long field names don't overflow.
    private static readonly IComparer<string> KeyOrder = Comparer<string>.Create((left, right) =>
    {
        for (var i = 0; i < Math.Min(left.Length, right.Length); i++)
        {
            if (char.IsAsciiDigit(left[i]) && char.IsAsciiDigit(right[i]))
            {
                var a = Digits(left.AsSpan(i));
                var b = Digits(right.AsSpan(i));
                var x = a.TrimStart('0');
                var y = b.TrimStart('0');
                if (x.Length != y.Length) return x.Length.CompareTo(y.Length);
                var order = x.SequenceCompareTo(y);
                if (order != 0) return order;
                if (a.Length != b.Length) return a.Length.CompareTo(b.Length);
                i += a.Length - 1;
            }
            else if (left[i] != right[i])
            {
                return left[i].CompareTo(right[i]);
            }
        }
        return left.Length.CompareTo(right.Length);

        static ReadOnlySpan<char> Digits(ReadOnlySpan<char> text)
        {
            var count = 0;
            while (count < text.Length && char.IsAsciiDigit(text[count]))
                count++;
            return text[..count];
        }
    });

    public static string Serialize(object? value)
    {
        // At the document root YamlDotNet adds a "---" marker for "" and
        // clips a lone newline. Helm emits these two scalars without either change.
        if (value is "") return "\"\"";
        if (value is "\n") return "|2+\n";

        try
        {
            using var output = new StringWriter(CultureInfo.InvariantCulture);
            var emitter = new Emitter(output, Settings);
            emitter.Emit(new StreamStart());
            emitter.Emit(new DocumentStart());
            Write(emitter, value, 0);
            emitter.Emit(new DocumentEnd(true));
            emitter.Emit(new StreamEnd());
            var yaml = output.ToString();
            // Remove the encoder's LF only. A literal block can own earlier trailing newlines.
            return yaml.EndsWith('\n') ? yaml[..^1] : yaml;
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            // Helm returns an empty string on encoding failure. Argument evaluation happens
            // outside this boundary, so template errors still reach the caller.
            return string.Empty;
        }
    }

    private static void Write(IEmitter emitter, object? value, int depth)
    {
        if (depth > 128)
            throw new InvalidOperationException("Exceeded the YAML nesting limit.");

        switch (value)
        {
            case null:
                emitter.Emit(new Scalar("null"));
                break;
            case bool flag:
                emitter.Emit(new Scalar(flag ? "true" : "false"));
                break;
            case string text:
                var style = text.Length == 0 || text.Contains('\r') || text.Contains('\t') || Ambiguous.IsMatch(text)
                    ? ScalarStyle.DoubleQuoted
                    : text.Contains('\n') ? ScalarStyle.Literal : ScalarStyle.Any;
                emitter.Emit(new Scalar(null, null, text, style, true, true));
                break;
            case IDictionary map:
                emitter.Emit(new MappingStart());
                foreach (var key in map.Keys.Cast<string>().Order(KeyOrder))
                {
                    Write(emitter, key, depth + 1);
                    Write(emitter, map[key], depth + 1);
                }
                emitter.Emit(new MappingEnd());
                break;
            case IEnumerable sequence:
                emitter.Emit(new SequenceStart(null, null, true, SequenceStyle.Block));
                foreach (var item in sequence)
                    Write(emitter, item, depth + 1);
                emitter.Emit(new SequenceEnd());
                break;
            case DateTimeOffset instant:
                var format = instant.Offset == TimeSpan.Zero
                    ? "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"
                    : "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz";
                emitter.Emit(new Scalar(instant.ToString(format, CultureInfo.InvariantCulture)));
                break;
            case TemplateDate date:
                // Pretty YAML uses a timestamp, unlike the quoted string in regular toYaml.
                emitter.Emit(new Scalar(date.Format("2006-01-02T15:04:05.999999999Z07:00")));
                break;
            case float.NaN or double.NaN:
                emitter.Emit(new Scalar(".nan"));
                break;
            case float.PositiveInfinity or double.PositiveInfinity:
                emitter.Emit(new Scalar(".inf"));
                break;
            case float.NegativeInfinity or double.NegativeInfinity:
                emitter.Emit(new Scalar("-.inf"));
                break;
            case IYamlConvertible convertible:
                convertible.Write(emitter, (item, _) => Write(emitter, item, depth + 1));
                break;
            case byte or sbyte or short or ushort or int or uint or long or ulong or decimal or float or double:
                emitter.Emit(new Scalar(Convert.ToString(value, CultureInfo.InvariantCulture)!));
                break;
            default:
                throw new NotSupportedException("Not a template YAML value.");
        }
    }
}
