using System.Collections;
using System.Globalization;
using System.Text;

namespace HelmSharp.Engine;

/// <summary>Sprig's string sequence and element-wise conversion, distinct from until and untilStep.</summary>
internal static class SequenceFunctions
{
    private const int MaxItems = 100_000;

    internal static object Evaluate(
        IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue,
        string? pipelineSource, IEvaluationContext eval)
    {
        var count = tokens.Count - 1 + (pipelineSource is null ? 0 : 1);
        if (pipelineSource == "nil")
            throw new InvalidOperationException("nil is not a command");

        object? Argument(int i) => i == tokens.Count ? pipelineValue
            : SprigFloat.IsLiteral(tokens[i]) ? Literal(tokens[i])
            : eval.EvaluateToken(tokens[i], context);

        if (tokens[0] == "toStrings")
        {
            if (count != 1)
                throw new InvalidOperationException($"wrong number of args for toStrings: want 1 got {count}");
            if (pipelineSource is null && tokens[1] is "list" or "tuple") return new TemplateData.Slice();
            return ToStrings(Argument(1));
        }

        // Go checks every operand, even when the variadic call ultimately returns "".
        Span<long> args = stackalloc long[3];
        for (var i = 1; i <= count; i++)
        {
            var piped = i == tokens.Count;
            var n = Integer(Argument(i), piped ? pipelineSource! : tokens[i], piped, context);
            if (i <= args.Length) args[i - 1] = n;
        }
        if (count is 0 or > 3) return string.Empty;

        var start = count == 1 ? 1 : args[0];
        var end = args[count - 1];
        var step = count == 3 ? args[1] : end < start ? -1 : 1;
        if (step == 0 || (step < 0) != (end < start)) return string.Empty;

        // Count before allocation and don't compute an exclusive end or a final
        // out-of-range value in signed 64-bit arithmetic.
        var length = Int128.Abs((Int128)end - start) / Int128.Abs(step) + 1;
        if (length > MaxItems)
            throw new InvalidOperationException($"seq exceeds the {MaxItems} element limit.");
        var output = new StringBuilder();
        for (var i = 0; i < (int)length; i++)
        {
            if (i > 0) output.Append(' ');
            output.Append(start.ToString(CultureInfo.InvariantCulture));
            if (i + 1 < (int)length) start += step;
        }
        return output.ToString();
    }

    // Keep integer literals exact beyond 2^53. Use the existing numeric literal
    // validator for floats and to distinguish zero from a failed base-zero parse.
    internal static object Literal(string token)
    {
        while (token.Length > 1 && token[0] == '(' && token[^1] == ')')
            token = token[1..^1].Trim();
        var digits = token.AsSpan().TrimStart("+-");
        if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? digits.ContainsAny('p', 'P') : digits.ContainsAny('.', 'e', 'E'))
            return SprigFloat.Literal(token);

        var integer = SprigInteger.ToInt64(token);
        if (integer == 0) _ = SprigFloat.Literal(token);
        return integer;
    }

    private static long Integer(object? value, string source, bool piped, TemplateContext context)
    {
        if (value is int i) return i;
        if (value is long n)
        {
            // A wide int cast and a typed int64 can share the same CLR storage.
            var intCast = source == "int" || (source.StartsWith("(int ", StringComparison.Ordinal) && !source.Contains('|'));
            if (intCast || SprigFloat.IsLiteral(source) || context.IntegerLiterals.TryGetValue(value, out _)) return n;
        }
        // Go accepts an integral floating-point constant in an int argument slot,
        // but not a computed float64 (including one arriving through a pipeline).
        if (!piped && value is double d && source[0] != '(' && SprigFloat.IsLiteral(source) &&
            double.IsInteger(d) && d >= long.MinValue && d < -(double)long.MinValue)
            return (long)d;
        if (source == "nil") throw new InvalidOperationException("cannot assign nil to int");
        if (piped && value is null) throw new InvalidOperationException("invalid value; expected int");
        var computed = source[0] is '$' or '(' || source[0] == '.' && !SprigFloat.IsLiteral(source);
        throw new InvalidOperationException(piped || computed
            ? "wrong type for value; expected int" : $"expected integer; found {source}");
    }

    private static TemplateData.Slice ToStrings(object? value)
    {
        var result = new TemplateData.Slice();
        var remaining = MaxItems;
        if (value is IEnumerable items and not string and not IDictionary)
        {
            foreach (var item in items) Add(item);
        }
        else Add(value);
        return result;

        void Add(object? item)
        {
            if (item is null or UrlByteString)
            {
                CountItem();
                if (item is not null) result.Add(item);
                return;
            }
            result.Add(Display(item, 0));
        }

        void CountItem()
        {
            if (--remaining < 0)
                throw new InvalidOperationException($"toStrings exceeds the {MaxItems} element limit.");
        }

        // Omit nil only at the top level. Nested slices and maps are single
        // strings, not flattened output or CLR collection type names.
        string Display(object? item, int depth)
        {
            CountItem();
            if (depth > 64) throw new InvalidOperationException("Exceeded the template value nesting limit.");
            return item switch
            {
                null => "<nil>",
                string text => text,
                byte[] bytes when depth == 0 => Encoding.UTF8.GetString(bytes),
                IDictionary map when map.Count > remaining => throw new InvalidOperationException(
                    $"toStrings exceeds the {MaxItems} element limit."),
                IDictionary map => "map[" + string.Join(" ", map.Keys.Cast<object>()
                    .OrderBy(TypeConverters.ToTemplateString, StringComparer.Ordinal)
                    .Select(key => TypeConverters.ToTemplateString(key) + ":" + Display(map[key], depth + 1))) + "]",
                IEnumerable list => "[" + string.Join(" ", list.Cast<object?>()
                    .Select(child => Display(child, depth + 1))) + "]",
                double number when SprigFloat.SpecialSpelling(number) is { } spelling => spelling,
                _ => TypeConverters.ToTemplateString(item)
            };
        }
    }
}
