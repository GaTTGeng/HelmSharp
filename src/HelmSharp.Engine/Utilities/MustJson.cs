using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace HelmSharp.Engine;

/// <summary>Sprig's strict JSON output, without changing the legacy to*Json helpers.</summary>
internal static class MustJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new NumberConverter<double>(), new NumberConverter<float>() }
    };

    public static string Encode(string function, object? value)
    {
        var pretty = function == "mustToPrettyJson";
        try
        {
            // Use the existing native value converters and the serializer's cycle/depth checks.
            var root = JsonSerializer.SerializeToElement(value, Options);
            var output = new ArrayBufferWriter<byte>();
            using (var writer = new Utf8JsonWriter(output, new JsonWriterOptions { Indented = pretty }))
                WriteSorted(writer, root);
            var json = Encoding.UTF8.GetString(output.WrittenSpan).ReplaceLineEndings("\n");
            return Escapes.Replace(json, match => GoEscape(match, pretty));
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or NotSupportedException)
        {
            throw new InvalidOperationException($"error calling {function}: {ex.Message}", ex);
        }
    }

    private static void WriteSorted(Utf8JsonWriter writer, JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var item in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                writer.WritePropertyName(item.Name);
                WriteSorted(writer, item.Value);
            }
            writer.WriteEndObject();
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in element.EnumerateArray())
                WriteSorted(writer, item);
            writer.WriteEndArray();
        }
        else element.WriteTo(writer);
    }

    // Consume escaped backslash pairs first: a literal "\\u003c" is not an encoded '<'.
    private static readonly Regex Escapes = new(@"\\\\|\\u([0-9A-Fa-f]{4})", RegexOptions.NonBacktracking);

    private static string GoEscape(Match match, bool escapeHtml)
    {
        if (!match.Groups[1].Success) return match.Value;
        var c = (char)int.Parse(match.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return c switch
        {
            '"' => "\\\"",
            '\\' => "\\\\",
            '<' or '>' or '&' when escapeHtml => $"\\u{(int)c:x4}",
            < ' ' or '\u2028' or '\u2029' => $"\\u{(int)c:x4}",
            _ => c.ToString()
        };
    }

    private sealed class NumberConverter<T> : JsonConverter<T> where T : IFloatingPointIeee754<T>
    {
        public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            if (!T.IsFinite(value))
            {
                var literal = T.IsNaN(value) ? "NaN" : T.IsNegative(value) ? "-Inf" : "+Inf";
                throw new JsonException($"json: unsupported value: {literal}");
            }
            var text = value.ToString("R", CultureInfo.InvariantCulture);
            // encoding/json uses fixed notation on [1e-6, 1e21) and unpadded exponents outside it.
            var exponent = text.IndexOf('E');
            if (exponent >= 0)
            {
                var power = int.Parse(text.AsSpan(exponent + 1), CultureInfo.InvariantCulture);
                var mantissa = text[..exponent];
                if (power is < -6 or >= 21)
                    text = mantissa + "e" + (power < 0 ? "" : "+") + power.ToString(CultureInfo.InvariantCulture);
                else
                {
                    var digits = mantissa.TrimStart('-').Replace(".", "");
                    text = (T.IsNegative(value) ? "-" : "") + (power < 0
                        ? "0." + new string('0', -power - 1) + digits
                        : digits.PadRight(power + 1, '0'));
                }
            }
            writer.WriteRawValue(text);
        }
    }
}
