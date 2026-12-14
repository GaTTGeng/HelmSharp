using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HelmSharp.Engine;

/// <summary>Decoders for the string-only Helm helpers and Sprig's strict JSON parser.</summary>
internal static class TemplateData
{
    public static object? Decode(string function, object? value)
    {
        var input = value switch
        {
            string text => text,
            UrlByteString bytes => Encoding.UTF8.GetString(bytes.Bytes),
            _ => throw new InvalidOperationException("wrong type for value; expected string")
        };

        if (function == "fromToml")
            return TemplateToml.Decode(input);
        if (function == "fromYamlArray")
            return TemplateYamlArray.Decode(input);

        var array = function == "fromJsonArray";
        try
        {
            using var document = JsonDocument.Parse(input);
            var result = ReadJson(document.RootElement);
            if (!array) return result;
            // JSON null sets the slice to nil. It still has kind slice and length 0,
            // but downstream JSON serialization must distinguish it from [].
            return result is null ? new NilSlice() : RequireArray(result);
        }
        catch (JsonException ex)
        {
            var message = JsonDiagnostic(input, ex);
            if (array) return new Slice { message };
            throw new InvalidOperationException($"error calling {function}: {message}", ex);
        }
    }

    internal static Slice RequireArray(object? result, string prefix = "")
    {
        if (result is Slice list) return list;
        var kind = result switch
        {
            string => "string",
            bool => "bool",
            Map => "object",
            _ => "number"
        };
        return new Slice { $"{prefix}json: cannot unmarshal {kind} into Go value of type []interface {{}}" };
    }

    // Go unmarshals interface numbers as float64. Object keys are case-sensitive
    // and the last occurrence of a repeated key wins.
    private static object? ReadJson(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var map = new Map();
                foreach (var property in element.EnumerateObject())
                    map[property.Name] = ReadJson(property.Value);
                return map;
            case JsonValueKind.Array:
                var list = new Slice();
                foreach (var child in element.EnumerateArray())
                    list.Add(ReadJson(child));
                return list;
            case JsonValueKind.String:
                return element.GetString();
            case JsonValueKind.Number:
                var number = element.GetDouble();
                return double.IsFinite(number) ? number : throw new JsonException(
                    $"json: cannot unmarshal number {element.GetRawText()} into Go value of type float64");
            case JsonValueKind.True:
            case JsonValueKind.False:
                return element.GetBoolean();
            default:
                return null;
        }
    }

    // JSON syntax errors are data for fromJsonArray. Use the reader's position,
    // not the localized .NET exception or the complete input, for common failures.
    private static string JsonDiagnostic(string json, JsonException error)
    {
        if (error.BytePositionInLine is not { } column || error.LineNumber is not { } line)
            return error.Message;
        var bytes = Encoding.UTF8.GetBytes(json);
        var pos = 0;
        while (line > 0 && pos < bytes.Length)
            if (bytes[pos++] == '\n') line--;
        pos += (int)column;
        if (pos >= bytes.Length || bytes[pos] == ',' && pos == bytes.Length - 1)
            return "unexpected end of JSON input";

        var prefix = Encoding.UTF8.GetString(bytes, 0, pos).TrimEnd();
        var invalid = $"invalid character '{(char)bytes[pos]}'";
        foreach (var literal in new[] { "null", "false", "true" })
        {
            for (var i = 1; i < literal.Length; i++)
                if (prefix.EndsWith(literal[..i], StringComparison.Ordinal))
                    return $"{invalid} in literal {literal} (expecting '{literal[i]}')";
        }
        if (prefix.EndsWith('{')) return $"{invalid} looking for beginning of object key string";
        if (prefix.Length == 0 || prefix[^1] is '[' or ',' or ':')
            return $"{invalid} looking for beginning of value";
        return $"{invalid} after top-level value";
    }

    internal class Slice : List<object?>
    {
        public override string ToString() => Display(this, 0);
    }

    internal sealed class Map : Dictionary<string, object?>
    {
        public override string ToString() => Display(this, 0);
    }

    private static string Display(object? value, int depth)
    {
        if (depth > 64) throw new InvalidOperationException("Exceeded the template value nesting limit.");
        return value switch
        {
            null => "<nil>",
            Slice list => "[" + string.Join(" ", list.Select(item => Display(item, depth + 1))) + "]",
            Map map => "map[" + string.Join(" ", map.OrderBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => p.Key + ":" + Display(p.Value, depth + 1))) + "]",
            _ => TypeConverters.ToTemplateString(value)
        };
    }

    [JsonConverter(typeof(NilSliceConverter))]
    internal sealed class NilSlice : Slice { }

    private sealed class NilSliceConverter : JsonConverter<NilSlice>
    {
        public override void Write(Utf8JsonWriter writer, NilSlice value, JsonSerializerOptions options)
            => writer.WriteNullValue();

        public override NilSlice Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
    }
}
