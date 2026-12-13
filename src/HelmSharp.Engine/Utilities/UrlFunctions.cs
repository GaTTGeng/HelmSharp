using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Unicode;

// Feature folders share the stable HelmSharp.Engine namespace.
// ReSharper disable once CheckNamespace
namespace HelmSharp.Engine;

/// <summary>Sprig URL dictionary conversion using Go's URL escaping rules.</summary>
internal static class UrlFunctions
{
    private enum EscapeMode { Path, Fragment, User, Host }

    public static object Parse(object? value)
    {
        if (value is UrlByteString raw) value = raw.ToString();
        if (value is not string input)
            throw new InvalidOperationException("urlParse requires a string");

        try
        {
            return ParseUrl(input);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException($"unable to parse url: {ex.Message}", ex);
        }
    }

    private static Dictionary<string, object?> ParseUrl(string input)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["scheme"] = "", ["host"] = "", ["hostname"] = "", ["path"] = "",
            ["query"] = "", ["opaque"] = "", ["fragment"] = "", ["userinfo"] = ""
        };
        var rest = input;
        var hash = rest.IndexOf('#');
        var fragment = "";
        if (hash >= 0)
        {
            fragment = rest[(hash + 1)..];
            rest = rest[..hash];
        }
        // Go checks the URL before the fragment for literal control characters.
        if (rest.Any(c => c < 32 || c == 127))
            throw new FormatException("net/url: invalid control character in URL");

        var scheme = Regex.Match(rest, "^([A-Za-z][A-Za-z0-9+.-]*):");
        if (scheme.Success)
        {
            result["scheme"] = scheme.Groups[1].Value.ToLowerInvariant();
            rest = rest[scheme.Length..];
        }
        var question = rest.IndexOf('?');
        if (question >= 0)
        {
            result["query"] = rest[(question + 1)..];
            rest = rest[..question];
        }

        if (!rest.StartsWith('/') && scheme.Success)
        {
            result["opaque"] = rest;
            result["fragment"] = Unescape(fragment);
            return result;
        }
        if (!scheme.Success && !rest.StartsWith('/') && rest.Split('/')[0].Contains(':'))
            throw new FormatException("first path segment in URL cannot contain colon");

        if (rest.StartsWith("//", StringComparison.Ordinal) &&
            (scheme.Success || !rest.StartsWith("///", StringComparison.Ordinal)))
        {
            var slash = rest.IndexOf('/', 2);
            var authority = slash < 0 ? rest[2..] : rest[2..slash];
            rest = slash < 0 ? "" : rest[slash..];
            var at = authority.LastIndexOf('@');
            var host = at < 0 ? authority : authority[(at + 1)..];
            if (at >= 0)
                result["userinfo"] = NormalizeUserinfo(authority[..at]);
            (result["host"], result["hostname"]) = ParseHost(host);
        }
        result["path"] = Unescape(rest);
        result["fragment"] = Unescape(fragment);
        return result;
    }

    public static object Join(object? value)
    {
        if (value is not IDictionary<string, object?> dict)
            throw new InvalidOperationException("urlJoin requires a dictionary");
        string Get(string key, EscapeMode? mode = null)
        {
            if (!dict.TryGetValue(key, out var item)) return "";
            if (item is UrlByteString raw)
                return mode.HasValue ? Escape(raw.Bytes, mode.Value) : raw.ToString();
            if (item is not string text)
                throw new InvalidOperationException($"unable to parse {key} key, must be of type string");
            // Go preserves the request-target asterisk as a complete path.
            if (mode is null || (mode == EscapeMode.Path && text == "*")) return text;
            return Escape(Encoding.UTF8.GetBytes(text), mode.Value);
        }

        var scheme = Get("scheme");
        var host = Get("host", EscapeMode.Host);
        var path = Get("path", EscapeMode.Path);
        var query = Get("query");
        var opaque = Get("opaque");
        var fragment = Get("fragment", EscapeMode.Fragment);
        var userinfo = Get("userinfo");
        var normalizedUserinfo = "";
        if (userinfo.Length > 0)
        {
            try
            {
                // Sprig parses userinfo through a temporary URL; delimiters may
                // terminate its authority before the appended @host.
                normalizedUserinfo = (string)ParseUrl($"proto://{userinfo}@host")["userinfo"]!;
            }
            catch (FormatException ex) { throw new InvalidOperationException($"unable to parse userinfo in dict: {ex.Message}", ex); }
        }
        var result = new StringBuilder();
        if (scheme.Length > 0) result.Append(scheme).Append(':');
        if (opaque.Length > 0) result.Append(opaque);
        else
        {
            if ((scheme.Length > 0 || host.Length > 0 || normalizedUserinfo.Length > 0) &&
                (host.Length > 0 || path.Length > 0 || normalizedUserinfo.Length > 0))
            {
                result.Append("//");
                if (normalizedUserinfo.Length > 0) result.Append(normalizedUserinfo).Append('@');
                result.Append(host);
            }
            if (host.Length > 0 && path.Length > 0 && path[0] != '/') result.Append('/');
            if (result.Length == 0 && path.Split('/')[0].Contains(':')) result.Append("./");
            result.Append(path);
        }
        if (query.Length > 0) result.Append('?').Append(query);
        if (fragment.Length > 0) result.Append('#').Append(fragment);
        return result.ToString();
    }

    private static (object Host, object Hostname) ParseHost(string host)
    {
        var open = host.LastIndexOf('[');
        if (open >= 0)
        {
            if (open != 0) throw new FormatException("invalid IP-literal");
            var close = host.LastIndexOf(']');
            if (close < open) throw new FormatException("missing ']' in host");
            if (!IsPort(host[(close + 1)..])) throw new FormatException("invalid port after host");
            var encodedAddress = host[1..close];
            var zone = encodedAddress.IndexOf("%25", StringComparison.Ordinal);
            // Go uses different escape restrictions for the address and its zone.
            ValidateHost(zone < 0 ? encodedAddress : encodedAddress[..zone], isZone: false);
            if (zone >= 0) ValidateHost(encodedAddress[zone..], isZone: true);
            if (Unescape(encodedAddress) is not string address ||
                !IPAddress.TryParse(address, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
                throw new FormatException("invalid IP-literal");
            return ("[" + address + "]" + host[(close + 1)..], address);
        }
        var colon = host.LastIndexOf(':');
        if (colon >= 0 && !IsPort(host[colon..])) throw new FormatException("invalid port after host");
        ValidateHost(host, isZone: false);
        var decoded = Unescape(host);
        return (decoded, colon < 0 ? decoded : Unescape(host[..colon]));
    }

    private static void ValidateHost(string host, bool isZone)
    {
        for (var i = 0; i < host.Length; i++)
        {
            var c = host[i];
            if (c == '%')
            {
                if (i + 2 >= host.Length || !Uri.IsHexDigit(host[i + 1]) || !Uri.IsHexDigit(host[i + 2]))
                    throw new FormatException("invalid URL escape");
                var b = Convert.ToByte(host.Substring(i + 1, 2), 16);
                if (isZone ? b != 37 && b != 32 && !Allowed(b, EscapeMode.Host) : b < 128 && b != 37)
                    throw new FormatException("invalid URL escape");
                i += 2;
            }
            else if (c < 128 && !Allowed((byte)c, EscapeMode.Host))
                throw new FormatException("invalid character in host name");
        }
    }

    private static bool IsPort(string port) => port.Length == 0 || port[0] == ':' && port.Skip(1).All(char.IsAsciiDigit);

    private static string NormalizeUserinfo(string input)
    {
        if (input.Any(c => !char.IsAsciiLetterOrDigit(c) && !"-._:~!$&'()*+,;=%@".Contains(c)))
            throw new FormatException("net/url: invalid userinfo");
        var colon = input.IndexOf(':');
        if (colon < 0) return Escape(UnescapeBytes(input), EscapeMode.User);
        return Escape(UnescapeBytes(input[..colon]), EscapeMode.User) + ":" + Escape(UnescapeBytes(input[(colon + 1)..]), EscapeMode.User);
    }

    // Decode percent triplets before interpreting UTF-8. A literal %25FF and
    // an invalid byte %FF must remain distinct, including in copied dictionaries.
    private static object Unescape(string input)
    {
        if (!input.Contains('%')) return input;
        var bytes = UnescapeBytes(input);
        return Utf8.IsValid(bytes) ? Encoding.UTF8.GetString(bytes) : new UrlByteString(bytes);
    }

    private static byte[] UnescapeBytes(string input)
    {
        var bytes = Encoding.UTF8.GetBytes(input);
        var length = 0;
        for (var i = 0; i < bytes.Length; i++)
        {
            var b = bytes[i];
            if (b == '%')
            {
                if (i + 2 >= bytes.Length || !Uri.IsHexDigit((char)bytes[i + 1]) || !Uri.IsHexDigit((char)bytes[i + 2]))
                    throw new FormatException("invalid URL escape");
                b = (byte)((Uri.FromHex((char)bytes[i + 1]) << 4) | Uri.FromHex((char)bytes[i + 2]));
                i += 2;
            }
            bytes[length++] = b;
        }
        return length == bytes.Length ? bytes : bytes[..length];
    }

    private static string Escape(ReadOnlySpan<byte> input, EscapeMode mode)
    {
        var result = new StringBuilder();
        foreach (var b in input)
        {
            if (Allowed(b, mode)) result.Append((char)b);
            else result.Append('%').Append(b.ToString("X2"));
        }
        return result.ToString();
    }

    private static bool Allowed(byte b, EscapeMode mode)
    {
        if (b is >= (byte)'a' and <= (byte)'z' or >= (byte)'A' and <= (byte)'Z' or >= (byte)'0' and <= (byte)'9') return true;
        var c = (char)b;
        if ("-_.~".Contains(c)) return true;
        if (mode == EscapeMode.Host && "!$&'()*+,;=:[]<>\"".Contains(c)) return true;
        if (mode == EscapeMode.Path && "$&+,/:;=@".Contains(c)) return true;
        if (mode == EscapeMode.User && "$&+,;=".Contains(c)) return true;
        return mode == EscapeMode.Fragment && "$&+,/:;=?@!()*".Contains(c);
    }
}
