namespace HelmSharp.Engine;

/// <summary>Signed elapsed durations for the Sprig date modification functions.</summary>
internal static class GoDuration
{
    public static bool TryParse(ReadOnlySpan<char> text, out long nanoseconds, out string error)
    {
        nanoseconds = 0;
        error = "invalid duration";
        var negative = text.StartsWith("-");
        if (negative || text.StartsWith("+")) text = text[1..];
        if (text.IsEmpty) return false;
        if (text.SequenceEqual("0")) return true;

        // The negative limit has one more nanosecond of magnitude than the positive limit.
        var limit = negative ? 1UL << 63 : (ulong)long.MaxValue;
        ulong total = 0;
        while (!text.IsEmpty)
        {
            var start = text.Length;
            ulong whole = 0;
            while (!text.IsEmpty && char.IsAsciiDigit(text[0]))
            {
                var digit = (uint)(text[0] - '0');
                if (whole > (limit - digit) / 10) return false;
                whole = whole * 10 + digit;
                text = text[1..];
            }

            var hasDigits = text.Length != start;
            ulong fraction = 0;
            double scale = 1;
            if (text.StartsWith("."))
            {
                text = text[1..];
                // Match Go's bounded fraction accumulation and truncate each component
                // to nanoseconds before adding it to the running total.
                var full = false;
                while (!text.IsEmpty && char.IsAsciiDigit(text[0]))
                {
                    hasDigits = true;
                    var digit = (uint)(text[0] - '0');
                    full |= fraction > ((ulong)long.MaxValue - digit) / 10;
                    if (!full)
                    {
                        fraction = fraction * 10 + digit;
                        scale *= 10;
                    }
                    text = text[1..];
                }
            }
            if (!hasDigits) return false;

            var length = 0;
            while (length < text.Length && text[length] != '.' && !char.IsAsciiDigit(text[length])) length++;
            ulong unit = text[..length] switch
            {
                "h" => 3_600_000_000_000,
                "m" => 60_000_000_000,
                "s" => 1_000_000_000,
                "ms" => 1_000_000,
                "us" or "µs" or "μs" => 1_000,
                "ns" => 1,
                _ => 0
            };
            if (unit == 0)
            {
                error = length == 0 ? "missing unit in duration" : "unknown unit in duration";
                return false;
            }

            if (whole > (limit - total) / unit) return false;
            total += whole * unit;
            var extra = (ulong)(fraction * (unit / scale));
            if (extra > limit - total) return false;
            total += extra;
            text = text[length..];
        }
        nanoseconds = negative ? unchecked(-(long)total) : (long)total;
        return true;
    }
}
