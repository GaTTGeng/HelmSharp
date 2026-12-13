using System.Globalization;
using System.Text.RegularExpressions;

namespace HelmSharp.Engine;

/// <summary>Parse the reference-date tokens in a Go layout without treating the layout as a .NET pattern.</summary>
internal static class GoDateLayout
{
    // Match longer tokens before their prefixes. Everything else is literal text.
    internal static readonly Regex Tokens = new(
        @"January|Jan(?![a-z])|Monday|Mon(?![a-z])|2006|__2|_2|002|0[1-6]|15|[1-5]|PM|pm|MST|[Z-]07(?::00:00|0000|:00|00)?|[.,](?:0+|9+)(?!\d)| +|.",
        RegexOptions.CultureInvariant | RegexOptions.Singleline);

    public static TemplateDate Parse(string layout, string value, bool strict)
    {
        try
        {
            return ParseCore(layout, value);
        }
        catch (Exception e) when (e is FormatException or ArgumentOutOfRangeException)
        {
            if (strict)
                throw new InvalidOperationException("error calling mustToDate: parsing time failed for the supplied layout", e);
            return TemplateDate.Zero;
        }
    }

    private static TemplateDate ParseCore(string layout, string value)
    {
        var input = new Reader(value);
        var year = 0;
        int? month = null, day = null, ordinal = null;
        int hour = 0, minute = 0, second = 0, fraction = 0;
        bool? pm = null;
        TimeSpan? offset = null;
        string? zone = null;
        var names = DateTimeFormatInfo.InvariantInfo;

        foreach (Match token in Tokens.Matches(layout))
        {
            var part = token.Value;
            switch (part)
            {
                case "2006": year = input.Digits(4); break;
                case "06":
                    var shortYear = input.Digits(2);
                    year = shortYear + (shortYear >= 69 ? 1900 : 2000);
                    break;
                case "January": month = input.Name(names.MonthNames) + 1; break;
                case "Jan": month = input.Name(names.AbbreviatedMonthNames) + 1; break;
                case "Monday": input.Name(names.DayNames); break;
                case "Mon": input.Name(names.AbbreviatedDayNames); break;
                case "01": case "1": month = input.Digits(part.Length, 2); break;
                case "_2": input.Take(' '); day = input.Digits(1, 2); break;
                case "02": case "2": day = input.Digits(part.Length, 2); break;
                case "__2": input.Take(' '); input.Take(' '); ordinal = input.Digits(1, 3); break;
                case "002": ordinal = input.Digits(3); break;
                case "15": hour = input.Digits(1, 2); break;
                case "03": case "3":
                    hour = input.Digits(part.Length, 2);
                    if (hour > 12) throw new FormatException();
                    break;
                case "04": case "4": minute = input.Digits(part.Length, 2); break;
                case "05": case "5":
                    second = input.Digits(part.Length, 2);
                    // Go accepts a fractional second even when the layout omits it.
                    var following = layout.AsSpan(token.Index + token.Length);
                    if (!(following.Length >= 2 && following[0] is '.' or ',' && following[1] is '0' or '9'))
                        fraction = input.Fraction(0);
                    break;
                case "PM": pm = input.Name(["AM", "PM"], false) == 1; break;
                case "pm": pm = input.Name(["am", "pm"], false) == 1; break;
                case "MST": zone = input.ZoneName(); break;
                case "Z07": case "Z0700": case "Z07:00": case "Z070000": case "Z07:00:00":
                    if (input.Take('Z')) { zone = "UTC"; offset = TimeSpan.Zero; break; }
                    goto case "-07";
                case "-07": case "-0700": case "-07:00": case "-070000": case "-07:00:00":
                    offset = input.Offset(part);
                    break;
                default:
                    if (part[0] is '.' or ',' && part.Length > 1)
                        fraction = input.Fraction(part[1] == '0' ? part.Length - 1 : 0);
                    else if (part[0] == ' ')
                    {
                        input.Require(' ');
                        while (input.Take(' ')) { }
                    }
                    else input.Require(part[0]);
                    break;
            }
        }
        if (!input.AtEnd) throw new FormatException();
        if (pm is true && hour < 12) hour += 12;
        if (pm is false && hour == 12) hour = 0;

        // Go defaults an omitted year to zero. Gregorian years repeat every 400 years.
        var calendarYear = year == 0 ? 400 : year;
        if (ordinal.HasValue)
        {
            var date = new DateTime(calendarYear, 1, 1).AddDays(ordinal.Value - 1);
            if (date.Year != calendarYear || (month ?? date.Month) != date.Month || (day ?? date.Day) != date.Day)
                throw new FormatException();
            month = date.Month;
            day = date.Day;
        }
        var clock = new DateTime(calendarYear, month ?? 1, day ?? 1, hour, minute, second);
        return TemplateDate.FromClock(clock, year, fraction, offset, zone);
    }

    private ref struct Reader(ReadOnlySpan<char> input)
    {
        private ReadOnlySpan<char> _rest = input;
        public readonly bool AtEnd => _rest.IsEmpty;

        public bool Take(char c)
        {
            if (_rest.IsEmpty || _rest[0] != c) return false;
            _rest = _rest[1..];
            return true;
        }

        public void Require(char c)
        {
            if (!Take(c)) throw new FormatException();
        }

        public int Digits(int min, int max = 0)
        {
            int count = 0, result = 0;
            while (count < (max == 0 ? min : max) && count < _rest.Length && char.IsAsciiDigit(_rest[count]))
                result = result * 10 + _rest[count++] - '0';
            if (count < min) throw new FormatException();
            _rest = _rest[count..];
            return result;
        }

        public int Name(string[] names, bool ignoreCase = true)
        {
            for (var i = 0; i < names.Length; i++)
            {
                var name = names[i];
                if (name.Length == 0 || !_rest.StartsWith(name, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) continue;
                _rest = _rest[name.Length..];
                return i;
            }
            throw new FormatException();
        }

        public int Fraction(int width)
        {
            if (_rest.Length < 2 || _rest[0] is not ('.' or ',') || !char.IsAsciiDigit(_rest[1]))
                return width == 0 ? 0 : throw new FormatException();
            _rest = _rest[1..];
            int count = 0, nanos = 0;
            while ((width == 0 || count < width) && count < _rest.Length && char.IsAsciiDigit(_rest[count]))
            {
                if (count < 9) nanos = nanos * 10 + _rest[count] - '0';
                count++;
            }
            if (width != 0 && count != width) throw new FormatException();
            _rest = _rest[count..];
            for (; count < 9; count++) nanos *= 10;
            return nanos;
        }

        public TimeSpan Offset(string part)
        {
            var sign = Take('-') ? -1 : 1;
            if (sign == 1) Require('+');
            var hours = Digits(2);
            int minutes = 0, seconds = 0;
            if (part.Length > 3)
            {
                if (part[3] == ':') Require(':');
                minutes = Digits(2);
            }
            if (part.Length > 6)
            {
                if (part[3] == ':') Require(':');
                seconds = Digits(2);
            }
            if (hours > 24 || minutes > 60 || seconds > 60) throw new FormatException();
            return new TimeSpan(sign * hours, sign * minutes, sign * seconds);
        }

        public string ZoneName()
        {
            var length = 0;
            while (length < _rest.Length && char.IsAsciiLetterUpper(_rest[length])) length++;
            if (length is < 3 or > 5 || (length > 3 && _rest[length - 1] != 'T' && !_rest[..length].SequenceEqual("WITA")))
                throw new FormatException();
            var zone = _rest[..length].ToString();
            _rest = _rest[length..];
            return zone;
        }
    }
}
