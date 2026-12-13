using System.Text;
using System.Text.Unicode;

namespace HelmSharp.Engine;

/// <summary>Lexical path operations for Sprig's os-prefixed helpers. Never consult the filesystem.</summary>
internal readonly struct OsPath(bool windows)
{
    private char Separator => windows ? '\\' : '/';

    internal static object Evaluate(
        IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue,
        string? pipelineSource, IEvaluationContext eval)
    {
        if (pipelineSource == "nil") throw new InvalidOperationException("nil is not a command");
        var count = tokens.Count - 1 + (pipelineSource is null ? 0 : 1);
        if (count != 1)
            throw new InvalidOperationException($"wrong number of args for {tokens[0]}: want 1 got {count}");

        var token = pipelineSource is null ? tokens[1] : null;
        var value = token is null ? pipelineValue : eval.EvaluateToken(token, context);
        var host = new OsPath(OperatingSystem.IsWindows());
        // A Go single-quoted literal is a rune (integer), not a one-character string.
        if (value is string path && (token ?? pipelineSource) is not ['\'', ..])
            return host.Apply(tokens[0], path);
        if (value is UrlByteString raw)
        {
            // Path punctuation is ASCII. Map each byte to a distinct character so
            // urlParse fields retain their original bytes through quote or b64enc.
            var result = host.Apply(tokens[0], Encoding.Latin1.GetString(raw.Bytes));
            if (result is not string field) return result;
            var bytes = Encoding.Latin1.GetBytes(field);
            return Utf8.IsValid(bytes) ? Encoding.UTF8.GetString(bytes) : new UrlByteString(bytes);
        }

        throw new InvalidOperationException(token switch
        {
            "nil" => "cannot assign nil to string",
            null when value is null => "invalid value; expected string",
            null or ['.' or '(' or '$', ..] => "wrong type for value; expected string",
            _ => $"expected string; found {token}"
        });
    }

    internal object Apply(string function, string path)
    {
        // Both separators are valid on Windows. On Unix a backslash is just data.
        if (windows) path = path.Replace('/', '\\');
        return function switch
        {
            "osBase" => Base(path),
            "osClean" => Clean(path),
            "osDir" => DirectoryPart(path),
            "osExt" => Extension(path),
            "osIsAbs" => windows ? IsAbsoluteWindows(path) : path.StartsWith('/'),
            _ => throw new ArgumentOutOfRangeException(nameof(function))
        };
    }

    private string Base(string path)
    {
        if (path.Length == 0) return ".";
        var trimmed = path.TrimEnd(Separator);
        var start = Math.Max(VolumeLength(trimmed), trimmed.LastIndexOf(Separator) + 1);
        return start == trimmed.Length ? Separator.ToString() : trimmed[start..];
    }

    private string Extension(string path)
    {
        // The last dot counts even for a dotfile or a trailing dot.
        var dot = path.LastIndexOf('.');
        return dot > path.LastIndexOf(Separator) ? path[dot..] : "";
    }

    private string DirectoryPart(string path)
    {
        var volume = VolumeLength(path);
        var end = Math.Max(volume, path.LastIndexOf(Separator) + 1);
        var directory = Clean(path[volume..end]);
        return volume > 2 && directory == "." ? path[..volume] : path[..volume] + directory;
    }

    private string Clean(string path)
    {
        var volume = VolumeLength(path);
        var tail = path[volume..];
        if (tail.Length == 0)
            return windows && path.StartsWith(@"\\", StringComparison.Ordinal) ? path : path + ".";
        var rooted = tail.StartsWith(Separator);
        var parts = new List<string>();
        foreach (var part in tail.Split(Separator, StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".") continue;
            if (part == "..")
            {
                if (parts.Count > 0 && parts[^1] != "..")
                {
                    parts.RemoveAt(parts.Count - 1);
                    continue;
                }
                if (rooted) continue;
            }
            parts.Add(part);
        }

        var result = string.Join(Separator, parts);
        if (rooted) result = Separator + result;
        if (result.Length == 0) result = ".";

        // Removing an initial component must not introduce a Windows volume.
        if (windows && volume == 0 && !path.StartsWith(result, StringComparison.Ordinal))
        {
            if (!rooted && parts.Count != 0 && parts[0].Contains(':')) result = @".\" + result;
            if (result.StartsWith(@"\??", StringComparison.Ordinal)) result = @"\." + result;
        }
        return path[..volume] + result;
    }

    private bool IsAbsoluteWindows(string path)
    {
        var volume = VolumeLength(path);
        return volume != 0 && (path.StartsWith(@"\\", StringComparison.Ordinal) ||
                               volume < path.Length && path[volume] == '\\');
    }

    // Go filepath treats a drive or the server and share of a UNC path as a volume.
    // These components are not ordinary directories and cannot be popped by "..".
    private int VolumeLength(string path)
    {
        if (!windows || path.Length < 2) return 0;
        if (char.IsAscii(path[0]) && path[1] == ':') return 2;
        if (path[0] != '\\') return 0;

        bool Prefix(string prefix) => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
            (path.Length == prefix.Length || path[prefix.Length] == '\\');

        var start = 2;
        if (Prefix(@"\\.\UNC")) start = @"\\.\UNC\".Length;
        else if (Prefix(@"\\.") || Prefix(@"\\?") || Prefix(@"\??"))
        {
            var device = path.Length > 4 ? path.IndexOf('\\', 4) : -1;
            return device < 0 ? path.Length : device;
        }
        else if (path[1] != '\\') return 0;

        var server = start < path.Length ? path.IndexOf('\\', start) : -1;
        var share = server < 0 ? -1 : path.IndexOf('\\', server + 1);
        return share < 0 ? path.Length : share;
    }
}
