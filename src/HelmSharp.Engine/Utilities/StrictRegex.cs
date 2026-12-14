using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HelmSharp.Engine;

/// <summary>Sprig's strict regexp helpers. Keep the legacy regex and literal forms independent.</summary>
internal static class StrictRegex
{
    private const RegexOptions Options = RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    internal static object Evaluate(
        IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue,
        string? pipelineSource, IEvaluationContext eval)
    {
        if (pipelineSource == "nil") throw new InvalidOperationException("nil is not a command");
        var function = tokens[0];
        var expected = function switch { "regexQuoteMeta" => 1, "mustRegexFind" or "mustRegexMatch" => 2, _ => 3 };
        var count = tokens.Count - 1 + (pipelineSource is null ? 0 : 1);
        if (count != expected)
            throw new InvalidOperationException($"wrong number of args for {function}: want {expected} got {count}");

        // The pipeline always supplies the last argument, including a limit or replacement.
        object? Argument(int index) => index == tokens.Count ? pipelineValue : eval.EvaluateToken(tokens[index], context);

        InvalidOperationException WrongType(int index, string type)
        {
            var token = index < tokens.Count ? tokens[index] : null;
            var literal = type == "int" ? "integer" : type;
            return new InvalidOperationException(token switch
            {
                "nil" => $"cannot assign nil to {type}",
                null when pipelineValue is null => $"invalid value; expected {type}",
                null or ['.' or '(' or '$', ..] => $"wrong type for value; expected {type}",
                _ => $"expected {literal}; found {token}"
            });
        }

        string Text(int index) => Argument(index) switch
        {
            string text => text,
            UrlByteString raw => Encoding.UTF8.GetString(raw.Bytes),
            _ => throw WrongType(index, "string")
        };

        long Limit()
        {
            var value = Argument(3);
            if (value is int i) return i;
            if (value is long n && context.IntegerLiterals.TryGetValue(value, out _)) return n;
            // Only a direct integral constant can be converted implicitly, not a typed pipeline result.
            if (tokens.Count > 3 && value is double &&
                decimal.TryParse(tokens[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var d) &&
                d == decimal.Truncate(d) && d is >= long.MinValue and <= long.MaxValue)
                return (long)d;
            throw WrongType(3, "int");
        }

        var pattern = Text(1);
        if (function == "regexQuoteMeta") return QuoteMeta(pattern);
        var input = Text(2);
        var limit = function is "mustRegexFindAll" or "mustRegexSplit" ? Limit() : -1;
        var replacement = function == "mustRegexReplaceAll" ? Text(3) : null;

        // Do not compile until all arguments have evaluated, even for a zero limit.
        Regex regex;
        List<string?> names;
        try
        {
            regex = new Regex(NormalizePattern(pattern, out names), Options, Timeout);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            var detail = ex switch
            {
                RegexParseException { Error: RegexParseError.UnterminatedBracket } => "missing closing ]",
                RegexParseException { Error: RegexParseError.InsufficientClosingParentheses } => "missing closing )",
                NotSupportedException => "unsupported expression",
                _ => "invalid expression"
            };
            throw new InvalidOperationException($"error calling {function}: error parsing regexp: {detail}", ex);
        }

        try
        {
            return function switch
            {
                "mustRegexMatch" => regex.IsMatch(input),
                "mustRegexFind" => regex.Match(input).Value,
                "mustRegexFindAll" => FindAll(regex, input, limit),
                "mustRegexSplit" => Split(regex, input, limit),
                _ => Replace(regex, input, replacement!, names)
            };
        }
        catch (RegexMatchTimeoutException ex)
        {
            throw new InvalidOperationException($"error calling {function}: regexp match timed out", ex);
        }
    }

    // Go's QuoteMeta leaves whitespace and '#' alone and escapes both closing delimiters.
    private static string QuoteMeta(string input)
    {
        var output = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (@"\.+*?()|[]{}^$".Contains(ch)) output.Append('\\');
            output.Append(ch);
        }
        return output.ToString();
    }

    // Go numbers ALL groups from left to right. Strip names before .NET assigns
    // named groups after unnamed ones, retaining the original slots for expansion.
    private static string NormalizePattern(string pattern, out List<string?> names)
    {
        names = [null]; // slot zero is the complete match
        var result = new StringBuilder(pattern.Length);
        var firstClassMember = -1;
        (bool Multiline, bool Singleline) flags = (false, false);
        var scopes = new Stack<(bool Multiline, bool Singleline)>();
        for (var i = 0; i < pattern.Length; i++)
        {
            var ch = pattern[i];
            var inClass = firstClassMember >= 0;
            if (ch == '\\' && i + 1 < pattern.Length)
            {
                // Go uses ASCII for Perl character classes; .NET defaults to Unicode.
                var escape = pattern[++i];
                var range = escape switch
                {
                    'd' or 'D' => "0-9",
                    'w' or 'W' => "0-9A-Za-z_",
                    's' or 'S' => @"\t\n\f\r ",
                    _ => null
                };
                if (range is null || inClass && char.IsUpper(escape)) result.Append(ch).Append(escape);
                else if (inClass) result.Append(range);
                else result.Append(char.IsUpper(escape) ? "[^" : "[").Append(range).Append(']');
                continue;
            }
            if (!inClass && ch == '$' && !flags.Multiline)
            {
                // Unlike .NET's default $, Go does not allow a final newline here.
                result.Append(@"\z");
                continue;
            }
            if (!inClass && ch == '.')
            {
                // A single dot consumes one scalar. Do not let two dots split a surrogate pair.
                result.Append(flags.Singleline
                    ? @"(?:[\uD800-\uDBFF][\uDC00-\uDFFF]|[^\uD800-\uDFFF])"
                    : @"(?:[\uD800-\uDBFF][\uDC00-\uDFFF]|[^\n\uD800-\uDFFF])");
                continue;
            }
            if (!inClass && ch == '(')
            {
                var restore = flags;
                var suffix = pattern.AsSpan(i + 1);
                var prefix = suffix.StartsWith("?P<") ? 3 : suffix.StartsWith("?<") ? 2 : 0;
                if (prefix != 0)
                {
                    var end = suffix.IndexOf('>');
                    if (end <= prefix || suffix[prefix..end].ContainsAnyExcept(
                        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_"))
                        throw new ArgumentException("Invalid capture name.");
                    names.Add(suffix[prefix..end].ToString());
                    i += end + 1;
                }
                else if (!suffix.StartsWith("?")) names.Add(null);
                else
                {
                    // (?m) changes the enclosing expression. (?m:...) changes only its group.
                    var enable = true;
                    var j = 1;
                    while (j < suffix.Length && "ims-".Contains(suffix[j]))
                    {
                        if (suffix[j] == '-') enable = false;
                        if (suffix[j] == 'm') flags.Multiline = enable;
                        if (suffix[j] == 's') flags.Singleline = enable;
                        j++;
                    }
                    if (j < suffix.Length && suffix[j] == ')') restore = flags;
                }
                scopes.Push(restore);
            }
            if (!inClass && ch == ')' && scopes.Count != 0) flags = scopes.Pop();
            if (!inClass && ch == '[')
                firstClassMember = i + (i + 1 < pattern.Length && pattern[i + 1] == '^' ? 2 : 1);
            // A closing bracket at the start of a class denotes a literal bracket.
            if (inClass && ch == ']' && i > firstClassMember) firstClassMember = -1;
            result.Append(ch);
        }
        return result.ToString();
    }

    private static IEnumerable<Match> Matches(Regex regex, string input)
    {
        var previousEnd = -1;
        for (var match = regex.Match(input); match.Success; match = match.NextMatch())
        {
            // Empty matches adjacent to a previous match or inside a scalar are not Go matches.
            if (match.Length == 0 && (match.Index == previousEnd ||
                (match.Index < input.Length && char.IsLowSurrogate(input[match.Index])))) continue;
            previousEnd = match.Index + match.Length;
            yield return match;
        }
    }

    private static TemplateData.Slice FindAll(Regex regex, string input, long limit)
    {
        if (limit == 0) return new TemplateData.NilSlice();
        var result = new TemplateData.Slice();
        foreach (var match in Matches(regex, input))
        {
            result.Add(match.Value);
            if (result.Count == limit) break;
        }
        return result.Count == 0 ? new TemplateData.NilSlice() : result;
    }

    private static TemplateData.Slice Split(Regex regex, string input, long limit)
    {
        if (limit == 0) return new TemplateData.NilSlice();
        if (input.Length == 0) return regex.ToString().Length == 0 ? [] : [""];
        if (limit == 1) return [input];
        var result = new TemplateData.Slice();
        var start = 0;
        // Capturing groups are delimiters, never additional fields as in Regex.Split.
        foreach (var match in Matches(regex, input))
        {
            if (match.Length == 0 && (match.Index == 0 || match.Index == input.Length)) continue;
            result.Add(input[start..match.Index]);
            start = match.Index + match.Length;
            if (limit > 0 && result.Count == limit - 1) break;
        }
        result.Add(input[start..]);
        return result;
    }

    // Go consumes the longest name: $1x is a single reference, unlike ${1}x.
    private static readonly Regex Reference = new(@"\$(?:\$|\{[\p{L}\p{Nd}_]+\}|[\p{L}\p{Nd}_]+)", Options, Timeout);

    private static string Replace(Regex regex, string input, string replacement, List<string?> names)
    {
        var result = new StringBuilder(input.Length);
        var start = 0;
        foreach (var match in Matches(regex, input))
        {
            result.Append(input, start, match.Index - start);
            result.Append(Reference.Replace(replacement, token =>
            {
                if (token.Value == "$$") return "$";
                var name = token.Value[1] == '{' ? token.Value[2..^1] : token.Value[1..];
                if ((name.Length == 1 || name[0] != '0') &&
                    int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var slot))
                    return slot < match.Groups.Count ? match.Groups[slot].Value : "";
                for (var i = 1; i < names.Count; i++)
                    if (names[i] == name && match.Groups[i].Success) return match.Groups[i].Value;
                return "";
            }));
            start = match.Index + match.Length;
        }
        return result.Append(input, start, input.Length - start).ToString();
    }
}
