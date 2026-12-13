using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace HelmSharp.Engine;

/// <summary>A parsed Go time retains its original offset and nanoseconds until a function asks for another zone.</summary>
[JsonConverter(typeof(TemplateDate.TimeConverter))]
internal sealed record TemplateDate(DateTime Clock, long Year, int Nanoseconds, TimeSpan Offset, string Zone)
    : IYamlConvertible
{
    private const long CycleSeconds = 146097L * 86400; // 400 Gregorian years
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    internal static readonly TemplateDate Zero = new(DateTime.MinValue, 1, 0, TimeSpan.Zero, "UTC");

    // A fixed offset must not acquire DST when a duration is applied. Parsed
    // local times, in contrast, follow the location across clock changes.
    private TimeZoneInfo? Location { get; init; }

    internal long UnixSeconds => (Clock.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerSecond
        + (Year - Clock.Year) / 400 * CycleSeconds - (long)Offset.TotalSeconds;

    internal static TemplateDate FromClock(DateTime clock, int year, int nanos, TimeSpan? offset, string? zone,
        TimeZoneInfo? local = null)
    {
        local ??= TimeZoneInfo.Local;
        if (offset is { } numeric && zone is null)
        {
            var fixedTime = new TemplateDate(clock, year, nanos, numeric, NumericOffset(numeric, "-0700"));
            // At a fall-back overlap, the wall clock alone cannot distinguish
            // the two possible offsets. Check the parsed instant instead.
            var inLocal = InZone(fixedTime.UnixSeconds, nanos, local);
            return inLocal.Offset == numeric ? inLocal : fixedTime;
        }
        if (offset is null && zone is null && (local.IsAmbiguousTime(clock) || local.IsInvalidTime(clock)))
        {
            // Go's time.Date first probes the wall fields as UTC, then checks
            // the offset at the candidate instant. The two sides of a gap or
            // overlap are not always resolved to standard time as in .NET.
            var probe = new DateTimeOffset(DateTime.SpecifyKind(clock, DateTimeKind.Utc));
            var candidate = probe - local.GetUtcOffset(probe);
            var resolved = new TemplateDate(clock, year, nanos, local.GetUtcOffset(candidate), "");
            return InZone(resolved.UnixSeconds, nanos, local);
        }
        var localOffset = local.GetUtcOffset(clock);
        var daylight = local.IsDaylightSavingTime(clock);
        var name = ZoneLabel(local, daylight, localOffset);
        // Go first tries the active name, then a known local name from another
        // season. Resolve that instant and display it back in the actual zone.
        if (offset is null && zone is not null and not "UTC" && zone != name &&
            local.SupportsDaylightSavingTime && zone == ZoneLabel(local, !daylight, localOffset))
        {
            var rule = local.GetAdjustmentRules()
                .Where(r => r.DaylightDelta != TimeSpan.Zero)
                .MinBy(r => clock < r.DateStart ? r.DateStart - clock :
                    clock > r.DateEnd ? clock - r.DateEnd : TimeSpan.Zero);
            if (rule is not null)
            {
                var alternate = local.BaseUtcOffset + rule.BaseUtcOffsetDelta
                    + (daylight ? TimeSpan.Zero : rule.DaylightDelta);
                var parsed = new TemplateDate(clock, year, nanos, alternate, zone);
                return InZone(parsed.UnixSeconds, nanos, local);
            }
        }

        // ParseInLocation uses the local zone for an unspecified offset, but
        // treats unknown abbreviations as fixed zones with zero offset.
        offset ??= zone is null || zone == name ? localOffset : TimeSpan.Zero;
        zone ??= offset == localOffset ? name : NumericOffset(offset.Value, "-0700");
        return new TemplateDate(clock, year, nanos, offset.Value, zone)
        {
            Location = zone != "UTC" && zone == name && offset == localOffset ? local : null
        };
    }

    private static string ZoneLabel(TimeZoneInfo info, bool daylight, TimeSpan offset)
    {
        // TimeZoneInfo exposes display names, not IANA abbreviations. For example,
        // both Central European Standard Time and Central European Summer Time
        // have the initials CEST. Only name verified modern zones; the host
        // supplies offsets and transitions, not a historical abbreviation table.
        var id = info.Id;
        if (!info.HasIanaId && TimeZoneInfo.TryConvertWindowsIdToIanaId(id, out var iana)) id = iana;
        return id switch
        {
            "UTC" or "Etc/UTC" => "UTC",
            "GMT" or "Etc/GMT" => "GMT",
            "Europe/Berlin" or "Europe/Paris" or "Europe/Amsterdam" or "Europe/Rome" or
            "Europe/Vienna" or "Europe/Zurich" or "Europe/Madrid" or "Europe/Warsaw" or
            "Europe/Budapest" or "Europe/Prague" or "Europe/Stockholm" or "Europe/Brussels" or
            "Europe/Copenhagen" or "Europe/Oslo" => daylight ? "CEST" : "CET",
            "Europe/London" => daylight ? "BST" : "GMT",
            "America/New_York" or "America/Toronto" or "America/Detroit" => daylight ? "EDT" : "EST",
            "America/Chicago" or "America/Winnipeg" or "Asia/Shanghai" => daylight ? "CDT" : "CST",
            "America/Denver" or "America/Edmonton" => daylight ? "MDT" : "MST",
            "America/Los_Angeles" or "America/Vancouver" => daylight ? "PDT" : "PST",
            "Australia/Sydney" or "Australia/Melbourne" => daylight ? "AEDT" : "AEST",
            "Asia/Tokyo" when !daylight => "JST",
            "Asia/Kolkata" when !daylight => "IST",
            "Asia/Hong_Kong" when !daylight => "HKT",
            _ => NumericOffset(offset, "-0700")
        };
    }

    internal static string HtmlDate(object? value, string zone) => FormatInZone("2006-01-02", value, zone);

    internal static string FormatInZone(string layout, object? value, string zone)
    {
        var instant = value switch
        {
            TemplateDate parsed => InZone(parsed.UnixSeconds, parsed.Nanoseconds, zone),
            long or int => InZone(Convert.ToInt64(value, Invariant), 0, zone),
            DateTimeOffset dto => FromInstant(dto, zone),
            DateTime dt => FromInstant(new DateTimeOffset(dt), zone),
            _ => FromInstant(DateTimeOffset.UtcNow, zone)
        };
        return instant.Format(layout);
    }

    private static TemplateDate FromInstant(DateTimeOffset value, string zone)
        => InZone(value.ToUnixTimeSeconds(), (int)(value.UtcTicks % TimeSpan.TicksPerSecond) * 100, zone);

    internal static TemplateDate Modify(string function, string duration, object? value)
    {
        var date = value switch
        {
            TemplateDate parsed => parsed,
            DateTimeOffset dto => FromInstant(dto, "Local"),
            DateTime dt => FromInstant(new DateTimeOffset(dt), "Local"),
            _ => throw new InvalidOperationException("wrong type for value; expected time.Time")
        };
        if (!GoDuration.TryParse(duration, out var delta, out var error))
        {
            if (function is "mustDateModify" or "must_date_modify")
                throw new InvalidOperationException($"error calling {function}: time: {error}");
            return date;
        }
        if (delta == 0) return date;

        // Split first: adding the fractional part to a full Int64 duration can overflow.
        var seconds = date.UnixSeconds + Math.DivRem(delta, 1_000_000_000L, out var remainder);
        var nanos = date.Nanoseconds + (int)remainder;
        if (nanos < 0) { seconds--; nanos += 1_000_000_000; }
        if (nanos >= 1_000_000_000) { seconds++; nanos -= 1_000_000_000; }

        if (date.Location is not null) return InZone(seconds, nanos, date.Location);
        var wall = InZone(seconds + (long)date.Offset.TotalSeconds, nanos, TimeZoneInfo.Utc);
        return wall with { Offset = date.Offset, Zone = date.Zone, Location = null };
    }

    internal static TemplateDate InZone(long seconds, int nanos, string id)
    {
        var zone = id == "Local" ? TimeZoneInfo.Local
            : !string.IsNullOrEmpty(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var found) ? found
            : TimeZoneInfo.Utc;
        return InZone(seconds, nanos, zone);
    }

    private static TemplateDate InZone(long seconds, int nanos, TimeZoneInfo zone)
    {
        // A zone offset can push either end outside years 0001..9999. Shift
        // by whole calendar cycles only at the edges of DateTime's range.
        var cycles = seconds is < -62135510400 or > 253402127999 ? seconds / CycleSeconds : 0;
        var instant = DateTimeOffset.FromUnixTimeSeconds(seconds - cycles * CycleSeconds);
        var offset = zone.GetUtcOffset(instant);
        var clock = instant.UtcDateTime.Add(offset);
        return new TemplateDate(clock, clock.Year + cycles * 400, nanos, offset,
            ZoneLabel(zone, zone.IsDaylightSavingTime(instant), offset)) { Location = zone };
    }

    internal static string Ago(object? value, DateTimeOffset now)
    {
        decimal? seconds = value switch
        {
            TemplateDate parsed => parsed.UnixSeconds + parsed.Nanoseconds / 1_000_000_000m,
            long or int => Convert.ToInt64(value, Invariant),
            DateTimeOffset dto => (dto.UtcTicks - DateTime.UnixEpoch.Ticks) / (decimal)TimeSpan.TicksPerSecond,
            DateTime dt => (dt.ToUniversalTime().Ticks - DateTime.UnixEpoch.Ticks) / (decimal)TimeSpan.TicksPerSecond,
            _ => null
        };
        if (seconds is null) return "0s";
        var elapsed = (now.UtcTicks - DateTime.UnixEpoch.Ticks) / (decimal)TimeSpan.TicksPerSecond - seconds.Value;
        var rounded = decimal.Round(elapsed, MidpointRounding.AwayFromZero);
        // time.Since saturates at the signed 64-bit nanosecond limits.
        if (rounded > long.MaxValue / 1_000_000_000) return "2562047h47m16.854775807s";
        if (rounded < long.MinValue / 1_000_000_000) return "-2562047h47m16.854775808s";
        var n = Math.Abs((long)rounded);
        return (rounded < 0 ? "-" : "") + (n >= 3600 ? $"{n / 3600}h" : "")
            + (n >= 60 ? $"{n / 60 % 60}m" : "") + $"{n % 60}s";
    }

    private static string NumericOffset(TimeSpan offset, string token)
    {
        if (token[0] == 'Z' && offset == TimeSpan.Zero) return "Z";
        var pattern = token.Length switch
        {
            3 => "hh", 5 => "hhmm", 6 => @"hh\:mm", 7 => "hhmmss", _ => @"hh\:mm\:ss"
        };
        return (offset < TimeSpan.Zero ? "-" : "+") + offset.Duration().ToString(pattern, Invariant);
    }

    internal string Format(string layout) => GoDateLayout.Tokens.Replace(layout, match =>
    {
        var token = match.Value;
        if (token.Length > 1 && token[0] is '.' or ',')
        {
            var digits = Nanoseconds.ToString("D9", Invariant)[..Math.Min(9, token.Length - 1)];
            if (token[1] == '9') digits = digits.TrimEnd('0');
            return digits.Length == 0 ? "" : token[0] + digits;
        }
        if (token.Length >= 3 && token[0] is 'Z' or '-') return NumericOffset(Offset, token);
        return token switch
        {
            "2006" => Year.ToString("D4", Invariant),
            "06" => Math.Abs(Year % 100).ToString("D2", Invariant),
            "January" => Clock.ToString("MMMM", Invariant),
            "Jan" => Clock.ToString("MMM", Invariant),
            "Monday" => Clock.ToString("dddd", Invariant),
            "Mon" => Clock.ToString("ddd", Invariant),
            "01" => Clock.ToString("MM", Invariant), "1" => Clock.ToString("%M", Invariant),
            "02" => Clock.ToString("dd", Invariant), "2" => Clock.ToString("%d", Invariant),
            "_2" => Clock.Day.ToString(Invariant).PadLeft(2),
            "__2" => Clock.DayOfYear.ToString(Invariant).PadLeft(3),
            "002" => Clock.DayOfYear.ToString("D3", Invariant),
            "15" => Clock.ToString("HH", Invariant),
            "03" => Clock.ToString("hh", Invariant), "3" => Clock.ToString("%h", Invariant),
            "04" => Clock.ToString("mm", Invariant), "4" => Clock.ToString("%m", Invariant),
            "05" => Clock.ToString("ss", Invariant), "5" => Clock.ToString("%s", Invariant),
            "PM" => Clock.ToString("tt", Invariant), "pm" => Clock.ToString("tt", Invariant).ToLowerInvariant(),
            "MST" => Zone,
            _ => token
        };
    });

    public override string ToString() => Format("2006-01-02 15:04:05.999999999 -0700 MST");
    private string Timestamp => Format("2006-01-02T15:04:05.999999999Z07:00");

    internal sealed class TimeConverter : JsonConverter<TemplateDate>
    {
        public override void Write(Utf8JsonWriter writer, TemplateDate value, JsonSerializerOptions options)
            => writer.WriteStringValue(value.Timestamp);
        public override TemplateDate Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();
    }

    void IYamlConvertible.Write(IEmitter emitter, ObjectSerializer serializer)
        => emitter.Emit(new YamlDotNet.Core.Events.Scalar(null, null, Timestamp, ScalarStyle.DoubleQuoted, true, false));

    void IYamlConvertible.Read(IParser parser, Type type, ObjectDeserializer deserializer)
        => throw new NotSupportedException();
}
