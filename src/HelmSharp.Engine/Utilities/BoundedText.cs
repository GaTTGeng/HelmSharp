using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Unicode;

namespace HelmSharp.Engine;

/// <summary>Sprig's three-argument text helpers: bounds are not allocation hints.</summary>
internal static class BoundedText
{
    internal static object Evaluate(
        IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue,
        bool hasPipelineValue, IEvaluationContext eval)
    {
        var count = tokens.Count - 1 + (hasPipelineValue ? 1 : 0);
        if (count != 3)
            throw new InvalidOperationException($"wrong number of args for {tokens[0]}: want 3 got {count}");

        object? Argument(int index) => index == tokens.Count ? pipelineValue : eval.EvaluateToken(tokens[index], context);

        InvalidOperationException WrongType(int index, string expected)
        {
            var token = index < tokens.Count ? tokens[index] : null;
            var type = expected == "integer" ? "int" : "string";
            if (token is null && pipelineValue is null)
                return new InvalidOperationException($"invalid value; expected {type}");
            if (token == "nil") return new InvalidOperationException($"cannot assign nil to {type}");
            return new InvalidOperationException(token is null || token[0] is '.' or '$' or '('
                ? $"wrong type for value; expected {type}"
                : $"expected {expected}; found {token}");
        }

        long Number(int index)
        {
            var value = Argument(index);
            // Integer literals are boxed as Int64 by the renderer. Go also accepts
            // integral numeric constants, but not numeric strings or fractional counts.
            if (value is int i) return i;
            var token = tokens[index].AsSpan();
            if (value is long n)
            {
                // A parenthesized literal remains a Go int. A computed Int64
                // (for example, int64 or add) must first be converted with int.
                if (token[0] != '(' || long.TryParse(token.TrimStart('(').TrimEnd(')'),
                    NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                    return n;
            }
            if (value is double && decimal.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
                && d == decimal.Truncate(d) && d is >= long.MinValue and <= long.MaxValue)
                return (long)d;
            throw WrongType(index, "integer");
        }

        object Text(int index)
        {
            var value = Argument(index);
            return value is string or UrlByteString ? value : throw WrongType(index, "string");
        }

        return tokens[0] == "abbrevboth"
            ? Abbreviate(Number(1), Number(2), Text(3))
            : Split(Text(1), Number(2), Text(3));
    }

    private static ReadOnlySpan<byte> Bytes(object text) =>
        text is UrlByteString raw ? raw.Bytes : Encoding.UTF8.GetBytes((string)text);

    // Byte offsets can bisect a UTF-8 scalar. Preserve the bytes for quote, b64enc
    // and JSON rather than silently re-encoding them as one replacement character.
    private static object Decode(ReadOnlySpan<byte> bytes) =>
        Utf8.IsValid(bytes) ? Encoding.UTF8.GetString(bytes) : new UrlByteString(bytes.ToArray());

    private static object Abbreviate(long offset, long width, object text)
    {
        if (width < 4 || (offset > 0 && width < 7)) return text;
        var input = Bytes(text);
        if (width >= input.Length) return text;

        // Clamp to the last full suffix before deciding which ellipses fit.
        var size = (int)width;
        var last = input.Length - (size - 3);
        var start = (int)Math.Clamp(offset, 0, last);
        var output = new byte[size];
        if (start <= 4)
        {
            input[..(size - 3)].CopyTo(output);
            "..."u8.CopyTo(output.AsSpan(size - 3));
        }
        else
        {
            "..."u8.CopyTo(output);
            var trailing = start < last;
            input.Slice(start, size - (trailing ? 6 : 3)).CopyTo(output.AsSpan(3));
            if (trailing) "..."u8.CopyTo(output.AsSpan(size - 3));
        }
        return Decode(output);
    }

    private static Dictionary<string, object?> Split(object separator, long count, object text)
    {
        var fields = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (count == 0) return fields;
        var delimiter = Bytes(separator);
        var rest = Bytes(text);
        void Add(object value) => fields.Add("_" + fields.Count.ToString(CultureInfo.InvariantCulture), value);

        while (count < 0 || fields.Count < count - 1)
        {
            if (delimiter.IsEmpty)
            {
                if (rest.IsEmpty) break;
                if (Rune.DecodeFromUtf8(rest, out _, out var size) != OperationStatus.Done)
                    size = 1;
                Add(Decode(rest[..size]));
                rest = rest[size..];
            }
            else
            {
                var end = rest.IndexOf(delimiter);
                if (end < 0) break;
                Add(Decode(rest[..end]));
                rest = rest[(end + delimiter.Length)..];
            }
        }

        if (!delimiter.IsEmpty || !rest.IsEmpty)
            Add(Decode(rest));
        return fields;
    }
}
