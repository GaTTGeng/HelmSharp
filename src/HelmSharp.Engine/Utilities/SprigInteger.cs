// Feature folders share the stable HelmSharp.Engine namespace.
// ReSharper disable once CheckNamespace
namespace HelmSharp.Engine;

/// <summary>String coercion for Sprig integer helpers, not general template or chart value parsing.</summary>
internal static class SprigInteger
{
    public static long ToInt64(object? value)
        => value is string text ? Parse(text) : TypeConverters.ToLong(value);

    public static object ToInt(object? value)
    {
        var number = ToInt64(value);
        // Helm's 64-bit int can hold wider strings. Preserve existing CLR types for
        // ordinary int results and the existing cast for non-string arguments.
        if (value is string && (number < int.MinValue || number > int.MaxValue))
            return number;
        return (int)number;
    }

    // The existing fold and extrema use double. Only change how they read strings.
    public static double ToArithmeticOperand(object? value)
        => value is string text ? Parse(text) : TypeConverters.ToDouble(value);

    // Sprig v3.3.0 uses cast v1.7.0: trimZeroDecimal, then signed base-zero
    // strconv.ParseInt. A failed conversion yields zero, not a saturated integer.
    private static long Parse(ReadOnlySpan<char> text)
    {
        var sawZero = false;
        for (var i = text.Length - 1; i >= 0; i--)
        {
            if (text[i] == '0')
            {
                sawZero = true;
                continue;
            }
            if (text[i] != '.') break;
            if (!sawZero) continue;
            text = text[..i];
            break;
        }

        if (text.IsEmpty) return 0;
        var negative = text[0] == '-';
        if (negative || text[0] == '+') text = text[1..];

        uint radix = 10;
        var canSeparate = false;
        if (text.Length > 1 && text[0] == '0')
        {
            (radix, int prefix) = text[1] switch
            {
                'b' or 'B' => (2u, 2),
                'o' or 'O' => (8u, 2),
                'x' or 'X' => (16u, 2),
                _ => (8u, 1)
            };
            // An underscore may follow a base prefix or separate two digits.
            text = text[prefix..];
            canSeparate = true;
        }

        var limit = negative ? 1UL << 63 : (ulong)long.MaxValue;
        ulong magnitude = 0;
        foreach (var c in text)
        {
            if (c == '_' && canSeparate)
            {
                canSeparate = false;
                continue;
            }
            var digit = c switch
            {
                >= '0' and <= '9' => (uint)(c - '0'),
                >= 'A' and <= 'F' => (uint)(c - 'A' + 10),
                >= 'a' and <= 'f' => (uint)(c - 'a' + 10),
                _ => uint.MaxValue
            };
            if (digit >= radix || magnitude > (limit - digit) / radix) return 0;
            magnitude = magnitude * radix + digit;
            canSeparate = true;
        }

        if (!canSeparate) return 0;
        return negative ? unchecked(-(long)magnitude) : (long)magnitude;
    }
}
