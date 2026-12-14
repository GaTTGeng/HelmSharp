using Tomlyn;
using Tomlyn.Model;
using Tomlyn.Parsing;

namespace HelmSharp.Engine;

/// <summary>Decode in-memory TOML into the same case-sensitive maps and slices as the JSON helpers.</summary>
internal static class TemplateToml
{
    internal const int MaxDepth = 32;
    private const int MaxInput = 64 * 1024;
    private static readonly TomlSerializerOptions Options = new()
    {
        MaxDepth = MaxDepth,
        DuplicateKeyHandling = TomlDuplicateKeyHandling.Error
    };

    // BurntSushi/toml uses a fixed offset captured at startup for its three local kinds.
    private static readonly TimeSpan LocalOffset = DateTimeOffset.Now.Offset;

    public static TemplateData.Map Decode(string input)
    {
        if (input.Length > MaxInput) return Error("document too large");
        try
        {
            // The dynamic table loader alone can overwrite duplicate keys. Validate
            // the complete document before projecting any data into the template.
            SyntaxParser.ParseStrict(input, Options, validate: true);
            var table = TomlSerializer.Deserialize<TomlTable>(input, Options);
            return table is null ? new() : (TemplateData.Map)Project(table, 0);
        }
        catch (Exception ex) when (ex is TomlException or InvalidDataException)
        {
            // Never quote the source line or the parser's diagnostic in rendered data.
            return Error("invalid document");
        }
    }

    private static TemplateData.Map Error(string message) => new() { ["Error"] = "toml: " + message };

    private static object Project(object value, int depth)
    {
        if (depth > MaxDepth) throw new InvalidDataException();
        switch (value)
        {
            case TomlTable table:
                var map = new TemplateData.Map();
                foreach (var entry in table) map.Add(entry.Key, Project(entry.Value, depth + 1));
                return map;
            case TomlArray or TomlTableArray:
                var items = new TemplateData.Slice();
                foreach (var item in (System.Collections.IEnumerable)value) items.Add(Project(item, depth + 1));
                return items;
            case TomlDateTime date:
                return ToDate(date);
            case string or bool or long or double:
                return value;
            default:
                throw new InvalidDataException();
        }
    }

    private static TemplateDate ToDate(TomlDateTime date)
    {
        var clock = date.DateTime.DateTime;
        var fraction = clock.Ticks % TimeSpan.TicksPerSecond;
        clock = clock.AddTicks(-fraction);
        var nanos = (int)fraction * 100;
        return date.Kind switch
        {
            TomlDateTimeKind.LocalDate => new(clock, clock.Year, 0, LocalOffset, "date-local"),
            TomlDateTimeKind.LocalDateTime => new(clock, clock.Year, nanos, LocalOffset, "datetime-local"),
            // Go's time-only representation has year zero. Use a surrogate leap year for DateTime.
            TomlDateTimeKind.LocalTime => new(new DateTime(400, 1, 1) + clock.TimeOfDay, 0, nanos, LocalOffset, "time-local"),
            _ => TemplateDate.FromClock(clock, clock.Year, nanos, date.DateTime.Offset,
                date.Kind == TomlDateTimeKind.OffsetDateTimeByZ ? "UTC" : null)
        };
    }
}
