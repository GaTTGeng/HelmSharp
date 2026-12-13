using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace HelmSharp.Engine;

/// <summary>
/// A decoded URL field that contains at least one invalid UTF-8 byte.
/// The byte representation stays local to the field, never in a global cache
/// or a reserved Unicode character that could collide with a valid input.
/// </summary>
[JsonConverter(typeof(UrlByteString.StringConverter))]
internal sealed class UrlByteString(byte[] bytes) : IYamlConvertible
{
    private enum Output { Bare, Quoted, Serialized }

    internal ReadOnlySpan<byte> Bytes => bytes;

    // Render() returns text, so retain unreadable bytes as %HH in unquoted
    // output. Sprig quote instead emits a lowercase \xHH for each bad byte.
    public override string ToString() => Format(Output.Bare);
    internal string Quote() => Format(Output.Quoted);

    private string Format(Output mode)
    {
        var quoted = mode == Output.Quoted;
        var output = new StringBuilder();
        if (quoted) output.Append('"');
        var remaining = Bytes;
        while (!remaining.IsEmpty)
        {
            if (Rune.DecodeFromUtf8(remaining, out var rune, out var consumed) != OperationStatus.Done)
            {
                if (mode == Output.Serialized) output.Append('\uFFFD');
                else output.Append(quoted ? "\\x" : "%").Append(remaining[0].ToString(quoted ? "x2" : "X2"));
                remaining = remaining[1..];
                continue;
            }
            remaining = remaining[consumed..];
            if (!quoted || (rune.Value is >= 32 and < 127 and not '"' and not '\\'))
            {
                if (rune.IsAscii) output.Append((char)rune.Value);
                else output.Append(rune.ToString());
                continue;
            }
            output.Append(rune.Value switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\a' => "\\a",
                '\b' => "\\b",
                '\t' => "\\t",
                '\n' => "\\n",
                '\v' => "\\v",
                '\f' => "\\f",
                '\r' => "\\r",
                < 32 or 127 => $"\\x{rune.Value:x2}",
                _ when !IsPrintable(rune) => rune.IsBmp ? $"\\u{rune.Value:x4}" : $"\\U{rune.Value:x8}",
                _ => rune.ToString()
            });
        }
        if (quoted) output.Append('"');
        return output.ToString();
    }

    // Helm's toYaml uses the same U+FFFD projection as JSON. Reuse the
    // existing scalar emitter for quoting, even in nested maps and lists.
    void IYamlConvertible.Write(IEmitter emitter, ObjectSerializer nestedObjectSerializer)
        => nestedObjectSerializer(Format(Output.Serialized), typeof(string));

    void IYamlConvertible.Read(IParser parser, Type expectedType, ObjectDeserializer nestedObjectDeserializer)
        => throw new NotSupportedException("Only urlParse can produce an invalid UTF-8 field.");

    internal sealed class StringConverter : JsonConverter<UrlByteString>
    {
        public override void Write(Utf8JsonWriter writer, UrlByteString value, JsonSerializerOptions options)
            => writer.WriteStringValue(value.Format(Output.Serialized));

        public override UrlByteString Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => throw new NotSupportedException("Only urlParse can produce an invalid UTF-8 field.");
    }

    // Go's %q leaves letters, marks, numbers, punctuation, symbols and ASCII space visible.
    private static bool IsPrintable(Rune rune) => Rune.GetUnicodeCategory(rune) is not (
        UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.OtherNotAssigned or
        UnicodeCategory.PrivateUse or UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator or
        UnicodeCategory.ParagraphSeparator);
}
