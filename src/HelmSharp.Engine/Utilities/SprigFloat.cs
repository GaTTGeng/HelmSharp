using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace HelmSharp.Engine;

/// <summary>Sprig v3.3.0 floating-point arithmetic, separate from the legacy numeric helpers.</summary>
internal static class SprigFloat
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    internal static bool IsHelper(string? name)
        => name is "add1f" or "addf" or "subf" or "mulf" or "divf" or "maxf" or "minf";

    internal static object Evaluate(
        IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue,
        string? pipelineSource, IEvaluationContext eval)
    {
        var name = tokens[0];
        var count = tokens.Count - 1 + (pipelineSource is null ? 0 : 1);
        if (pipelineSource == "nil")
            throw new InvalidOperationException("nil is not a command");
        if (name == "add1f" && count != 1)
            throw new InvalidOperationException($"wrong number of args for {name}: want 1 got {count}");
        if (count == 0)
            return name == "addf" ? 0d
                : throw new InvalidOperationException($"wrong number of args for {name}: want at least 1 got 0");

        // Evaluate all arguments before the operation, including any failing subexpression.
        // A missing key still supplies the final pipeline operand, with value zero.
        var numbers = new double[count];
        for (var i = 1; i < tokens.Count; i++)
            numbers[i - 1] = IsLiteral(tokens[i]) ? Literal(tokens[i]) : Number(eval.EvaluateToken(tokens[i], context));
        if (pipelineSource is not null)
            numbers[^1] = Number(pipelineValue);

        if (name is "maxf" or "minf")
        {
            var extreme = numbers[0];
            for (var i = 1; i < count; i++)
            {
                var next = numbers[i];
                // In Go, +Inf (max) or -Inf (min) wins even over NaN.
                if (name == "maxf")
                    extreme = double.IsPositiveInfinity(extreme) || double.IsPositiveInfinity(next)
                        ? double.PositiveInfinity : Math.Max(extreme, next);
                else
                    extreme = double.IsNegativeInfinity(extreme) || double.IsNegativeInfinity(next)
                        ? double.NegativeInfinity : Math.Min(extreme, next);
            }
            return Result(extreme);
        }

        var total = DecimalValue.From(numbers[0]);
        if (name == "add1f")
            total = total.Add(new DecimalValue(1, 0));
        for (var i = 1; i < count; i++)
        {
            var next = DecimalValue.From(numbers[i]);
            total = name switch
            {
                "addf" => total.Add(next),
                "subf" => total.Add(next, subtract: true),
                "mulf" => total.Multiply(next),
                _ => total.Divide(next)
            };
        }
        return Result(total.ToDouble());
    }

    // Do not reinterpret quoted numbers as Go literals. For example, 010 means
    // octal eight, while cast.ToFloat64("010") returns decimal ten.
    internal static bool IsLiteral(string token)
    {
        var digits = Unwrap(token).TrimStart("+-");
        return !digits.IsEmpty && !digits.ContainsAny('|', ' ', '\t') && (char.IsAsciiDigit(digits[0]) ||
            digits.Length > 1 && digits[0] == '.' && char.IsAsciiDigit(digits[1]));
    }

    private static ReadOnlySpan<char> Unwrap(string token)
    {
        var text = token.AsSpan();
        while (text.Length > 1 && text[0] == '(' && text[^1] == ')')
            text = text[1..^1].Trim();
        return text;
    }

    internal static double Literal(string token)
    {
        if (token[0] == '(') token = Unwrap(token).ToString();
        var digits = token.AsSpan().TrimStart("+-");
        var hex = digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        if (hex ? digits.ContainsAny('p', 'P') : digits.ContainsAny('.', 'e', 'E'))
        {
            if (TryFloat(token, out var number) && double.IsFinite(number)) return number;
            throw new InvalidOperationException($"invalid floating-point literal: {token}");
        }
        if (digits.EndsWith("_") || digits.Contains("__", StringComparison.Ordinal))
            throw new InvalidOperationException($"invalid integer literal: {token}");
        if (digits.Length > 1 && digits[0] == '0')
        {
            var number = SprigInteger.ToInt64(token);
            var start = digits[1] is 'x' or 'X' or 'b' or 'B' or 'o' or 'O' ? 2 : 1;
            if (number != 0 || digits.Length > start && digits[start..].IndexOfAnyExcept('0', '_') < 0)
                return number;
            throw new InvalidOperationException($"invalid integer literal: {token}");
        }
        if (long.TryParse(token.Replace("_", ""), NumberStyles.AllowLeadingSign, Invariant, out var integer))
            return integer;
        throw new InvalidOperationException($"{token} overflows int");
    }

    private static double Number(object? value) => value switch
    {
        string s => TryFloat(s, out var number) ? number : 0d,
        bool flag => flag ? 1d : 0d,
        byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal
            => Convert.ToDouble(value, Invariant),
        _ => 0d
    };

    private static bool TryFloat(string text, out double value)
    {
        value = 0;
        if (text.Length == 0 || text.Contains('\0')) return false;
        var magnitude = text.AsSpan(text[0] is '+' or '-' ? 1 : 0);
        if (magnitude.Equals("inf", StringComparison.OrdinalIgnoreCase) ||
            magnitude.Equals("infinity", StringComparison.OrdinalIgnoreCase))
        {
            value = text[0] == '-' ? double.NegativeInfinity : double.PositiveInfinity;
            return true;
        }
        if (text.Equals("NaN", StringComparison.OrdinalIgnoreCase))
        {
            value = double.NaN;
            return true;
        }
        if (magnitude.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return TryHexFloat(text, out value);

        if (text.Contains('_'))
        {
            for (var i = 0; i < text.Length; i++)
                if (text[i] == '_' && (i == 0 || i + 1 == text.Length ||
                    !char.IsAsciiDigit(text[i - 1]) || !char.IsAsciiDigit(text[i + 1]))) return false;
            text = text.Replace("_", "");
        }
        const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;
        return double.TryParse(text, style, Invariant, out value) && double.IsFinite(value);
    }

    // strconv.ParseFloat accepts hexadecimal fractions with a mandatory binary exponent.
    private const string HexFloat = @"\A[+-]?0x(?:_?[0-9a-f](?:_?[0-9a-f])*(?:\.(?:[0-9a-f](?:_?[0-9a-f])*)?)?|\.[0-9a-f](?:_?[0-9a-f])*)p[+-]?[0-9](?:_?[0-9])*\z";

    private static bool TryHexFloat(string text, out double value)
    {
        value = 0;
        const RegexOptions options = RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        if (!Regex.IsMatch(text, HexFloat, options)) return false;
        var digits = text.Replace("_", "").AsSpan().TrimStart("+-")[2..];
        var p = digits.IndexOfAny('p', 'P');
        // Bound the shift beyond what even a full-length string of hex digits could offset.
        const long limit = 1L << 36;
        if (!long.TryParse(digits[(p + 1)..], Invariant, out var power))
            power = digits[p + 1] == '-' ? -limit : limit;
        var exponent = Math.Clamp(power, -limit, limit);

        // Retain more than 53 bits and a sticky bit, regardless of input length.
        ulong significant = 0;
        var fractional = false;
        for (var i = 0; i < p; i++)
        {
            var ch = digits[i];
            if (ch == '.') { fractional = true; continue; }
            if (fractional) exponent -= 4;
            var digit = (uint)(ch <= '9' ? ch - '0' : char.ToLowerInvariant(ch) - 'a' + 10);
            if (significant < 1UL << 56) significant = (significant << 4) | digit;
            else
            {
                if (digit != 0) significant |= 1;
                exponent += 4;
            }
        }
        // Round once, including subnormals whose last bit is at 2^-1074.
        if (exponent < -1134 || significant == 0) value = 0;
        else if (exponent > 1023) return false;
        else
        {
            var discard = Math.Max(BitOperations.Log2(significant) - 52, -1074 - (int)exponent);
            if (discard > 0)
            {
                var half = 1UL << (discard - 1);
                var rest = significant & ((half << 1) - 1);
                significant >>= discard;
                if (rest > half || rest == half && (significant & 1) != 0) significant++;
                exponent += discard;
            }
            value = Math.ScaleB(significant, (int)exponent);
        }
        if (text[0] == '-') value = -value;
        return double.IsFinite(value);
    }

    // The other helpers and chart values retain their original double formatting.
    // Weak identity, rather than numeric equality, lets assignments and collections
    // keep the spelling without wrapping the result or changing JSON, casts or kindOf.
    private static readonly ConditionalWeakTable<object, string> Spellings = new();

    internal static bool TryFormat(object value, [NotNullWhen(true)] out string? text)
        => Spellings.TryGetValue(value, out text);

    private static object Result(double number)
    {
        object result = number;
        if (SpecialSpelling(number) is { } text) Spellings.Add(result, text);
        return result;
    }

    internal static string? SpecialSpelling(double number)
    {
        if (number == 0 || Math.Abs(number) is >= 1e-4 and < 1e6 || double.IsNaN(number)) return null;
        var text = number.ToString("R", Invariant);
        if (double.IsInfinity(number)) text = number < 0 ? "-Inf" : "+Inf";
        else if (text.Contains('E')) text = text.Replace('E', 'e');
        else
        {
            var magnitude = text.TrimStart('-');
            var point = magnitude.IndexOf('.');
            var length = point >= 0 ? point : magnitude.Length;
            var digits = magnitude.Replace(".", "").TrimEnd('0');
            var mantissa = digits.Length > 1 ? digits.Insert(1, ".") : digits;
            text = (number < 0 ? "-" : "") + mantissa + "e+" + (length - 1).ToString("D2", Invariant);
        }
        return text;
    }

    // shopspring/decimal v1.4.0 starts with the shortest round-trip decimal for
    // each float64. Keep exact decimal coefficients until the final conversion;
    // System.Decimal alone cannot cover e.g. 1e-40 or 1e300.
    private readonly record struct DecimalValue(BigInteger Coefficient, int Exponent)
    {
        internal static DecimalValue From(double value)
        {
            if (!double.IsFinite(value))
            {
                var label = double.IsNaN(value) ? "NaN" : value < 0 ? "-Inf" : "+Inf";
                throw new InvalidOperationException($"Cannot create a Decimal from {label}");
            }

            var text = value.ToString("R", Invariant);
            var e = text.IndexOf('E');
            var exponent = e < 0 ? 0 : int.Parse(text.AsSpan(e + 1), Invariant);
            if (e >= 0) text = text[..e];
            var point = text.IndexOf('.');
            if (point >= 0) exponent -= text.Length - point - 1;
            return new(BigInteger.Parse(text.Replace(".", ""), Invariant), exponent);
        }

        internal DecimalValue Add(DecimalValue other, bool subtract = false)
        {
            var exponent = Math.Min(Exponent, other.Exponent);
            var left = Coefficient * BigInteger.Pow(10, Exponent - exponent);
            var right = other.Coefficient * BigInteger.Pow(10, other.Exponent - exponent);
            return new(subtract ? left - right : left + right, exponent);
        }

        internal DecimalValue Multiply(DecimalValue other)
            => new(Coefficient * other.Coefficient, checked(Exponent + other.Exponent));

        internal DecimalValue Divide(DecimalValue divisor)
        {
            if (divisor.Coefficient.IsZero)
                throw new InvalidOperationException("decimal division by 0");

            // DivRound rounds each quotient to 16 fractional digits, ties away from zero.
            const int places = 16;
            var scale = Exponent - divisor.Exponent + places;
            var numerator = Coefficient * BigInteger.Pow(10, Math.Max(scale, 0));
            var denominator = divisor.Coefficient * BigInteger.Pow(10, Math.Max(-scale, 0));
            var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
            if (BigInteger.Abs(remainder) * 2 >= BigInteger.Abs(denominator))
                quotient += numerator.Sign * denominator.Sign;
            return new(quotient, -places);
        }

        internal double ToDouble()
            => double.Parse(Coefficient.ToString(Invariant) + "E" + Exponent.ToString(Invariant), Invariant);
    }
}
