using System.Collections;
using System.Globalization;
using System.Text;
using Map = System.Collections.Generic.IDictionary<string, object?>;

namespace HelmSharp.Engine;

/// <summary>Helm's table order, indentation and scalar spelling differ from Tomlyn's default serializer.</summary>
internal sealed class TemplateTomlWriter
{
    private const int MaxOutput = 256 * 1024;
    private const int MaxItems = 16384;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private readonly StringBuilder _text = new();
    private int _items;

    public static string Encode(object? value)
    {
        if (value is null)
            throw new InvalidOperationException("error calling toToml: reflect: call of reflect.Value.Type on zero Value");
        var writer = new TemplateTomlWriter();
        try
        {
            if (value is Map map) writer.Table(map, "", 0);
            else if (IsTableArray(value)) return "toml: top-level values must be Go maps or structs";
            else writer.Inline(value, 0);
            return writer._text.ToString();
        }
        catch (EncodingError error)
        {
            // Unlike mustToToml, encoding failures are ordinary string results.
            return "toml: " + error.Message;
        }
    }

    private void Table(Map map, string path, int depth)
    {
        Check(depth, map.Count);
        var indent = new string(' ', 2 * depth);
        var children = new List<KeyValuePair<string, object>>();
        foreach (var (name, value) in map.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (value is null) continue;
            if (value is Map || IsTableArray(value))
            {
                if (value is IList rows) Check(depth + 1, rows.Count);
                children.Add(new(name, value));
                continue;
            }
            Append(indent);
            Append(Key(name));
            Append(" = ");
            Inline(value, depth + 1);
            Append("\n");
        }

        foreach (var (name, child) in children)
        {
            var key = path.Length == 0 ? Key(name) : path + "." + Key(name);
            if (child is Map section)
            {
                if (depth == 0 && _text.Length != 0) Append("\n");
                Append(indent + "[" + key + "]\n");
                Table(section, key, depth + 1);
            }
            else
            {
                foreach (Map row in (IList)child)
                {
                    if (_text.Length != 0) Append("\n");
                    Append(indent + "[[" + key + "]]\n");
                    Table(row, key, depth + 1);
                }
            }
        }
    }

    private static bool IsTableArray(object value)
    {
        if (value is not IList { Count: > 0 } list) return false;
        if (list.Count > MaxItems) throw new EncodingError("too many items");
        foreach (var item in list)
            if (item is not Map) return false;
        return true;
    }

    private void Inline(object? value, int depth)
    {
        switch (value)
        {
            case null:
                throw new EncodingError("cannot encode array with nil element");
            case Map map:
                Check(depth, map.Count);
                Append("{");
                var separator = "";
                foreach (var (name, item) in map.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    if (item is null) continue;
                    Append(separator + Key(name) + " = ");
                    Inline(item, depth + 1);
                    separator = ", ";
                }
                Append("}");
                return;
            case IList list:
                Check(depth, list.Count);
                Append("[");
                for (var i = 0; i < list.Count; i++)
                {
                    if (i > 0) Append(", ");
                    Inline(list[i], depth + 1);
                }
                Append("]");
                return;
        }

        Append(value switch
        {
            string text => Quote(text),
            UrlByteString bytes => Quote(Encoding.UTF8.GetString(bytes.Bytes)),
            bool flag => flag ? "true" : "false",
            byte or sbyte or short or ushort or int or uint or long or ulong => Convert.ToString(value, Invariant)!,
            double or float or decimal => Float(Convert.ToDouble(value, Invariant)),
            TemplateDate date => Timestamp(date),
            DateTimeOffset instant => Timestamp(instant),
            DateTime clock => Timestamp(new DateTimeOffset(clock)),
            _ => throw new EncodingError("unsupported value")
        });
    }

    private static string Float(double number)
    {
        if (double.IsNaN(number)) return "nan";
        if (double.IsInfinity(number)) return number < 0 ? "-inf" : "inf";
        if (SprigFloat.SpecialSpelling(number) is { } scientific) return scientific;
        var text = number.ToString("R", Invariant);
        return text.Contains('.') ? text : text + ".0";
    }

    private static string Timestamp(DateTimeOffset value)
        => Timestamp(new TemplateDate(value.DateTime, value.Year,
            (int)(value.Ticks % TimeSpan.TicksPerSecond) * 100, value.Offset, ""));

    private static string Timestamp(TemplateDate date)
    {
        var layout = date.Zone switch
        {
            "date-local" => "2006-01-02",
            "time-local" => "15:04:05.999999999",
            "datetime-local" => "2006-01-02T15:04:05.999999999",
            _ => null
        };
        return layout is null ? date.Format("2006-01-02T15:04:05.999999999Z07:00")
            : TemplateDate.InZone(date.UnixSeconds, date.Nanoseconds, "UTC").Format(layout);
    }

    private static string Key(string name)
    {
        if (name.Length > MaxOutput) throw new EncodingError("document too large");
        return name.Length > 0 && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? name : Quote(name);
    }

    private static string Quote(string value)
    {
        if (value.Length > MaxOutput) throw new EncodingError("document too large");
        // Basic TOML strings and JSON share these escapes, except DEL must also be escaped.
        return MustJson.Encode("mustToRawJson", value).Replace("\u007f", "\\u007f");
    }

    private void Append(string text)
    {
        if (text.Length > MaxOutput - _text.Length) throw new EncodingError("document too large");
        _text.Append(text);
    }

    private void Check(int depth, int count)
    {
        if (depth > TemplateToml.MaxDepth) throw new EncodingError("maximum depth exceeded");
        if (count > MaxItems - _items) throw new EncodingError("too many items");
        _items += count;
    }

    private sealed class EncodingError(string message) : Exception(message);
}
