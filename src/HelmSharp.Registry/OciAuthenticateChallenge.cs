using System.Text;

namespace HelmSharp.Registry;

/// <summary>Parses RFC 7235 / RFC 9110 <c>WWW-Authenticate</c> challenges returned by OCI registries.</summary>
internal sealed class OciAuthenticateChallenge
{
    internal OciAuthenticateChallenge(string scheme, IReadOnlyDictionary<string, string> parameters)
    {
        Scheme = scheme;
        Parameters = parameters;
    }

    internal string Scheme { get; }

    internal IReadOnlyDictionary<string, string> Parameters { get; }

    internal string? GetParameter(string name)
        => Parameters.TryGetValue(name, out var value) ? value : null;

    internal static bool TryParseAll(IEnumerable<string> headerValues, out List<OciAuthenticateChallenge> challenges)
    {
        challenges = [];
        foreach (var rawHeader in headerValues)
        {
            if (string.IsNullOrWhiteSpace(rawHeader))
                return false;

            if (!ParseHeaderValue(rawHeader, challenges))
                return false;
        }

        return challenges.Count > 0;
    }

    private static bool ParseHeaderValue(string input, List<OciAuthenticateChallenge> challenges)
    {
        var index = 0;
        var parsedAny = false;

        while (true)
        {
            SkipWhitespaceAndCommas(input, ref index);
            if (index >= input.Length)
                return parsedAny;

            var scheme = ReadToken(input, ref index);
            if (string.IsNullOrEmpty(scheme))
                return false;

            var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            SkipWhitespace(input, ref index);

            if (index < input.Length && input[index] != ',')
            {
                while (index < input.Length)
                {
                    var saveIndex = index;
                    var key = ReadToken(input, ref index);
                    if (string.IsNullOrEmpty(key))
                        return false;

                    SkipWhitespace(input, ref index);
                    if (index >= input.Length || input[index] != '=')
                    {
                        // A token not followed by '=' after a comma starts a new challenge scheme.
                        if (parameters.Count > 0)
                        {
                            index = saveIndex;
                            break;
                        }

                        return false;
                    }

                    index++; // consume '='
                    SkipWhitespace(input, ref index);

                    string? value;
                    if (index < input.Length && input[index] == '"')
                    {
                        if (!TryReadQuotedString(input, ref index, out value))
                            return false;
                    }
                    else
                    {
                        value = ReadToken(input, ref index);
                        if (string.IsNullOrEmpty(value))
                            return false;
                    }

                    if (!parameters.TryAdd(key, value))
                        return false;

                    SkipWhitespace(input, ref index);
                    if (index >= input.Length)
                        break;

                    if (input[index] != ',')
                        return false;

                    index++; // consume ','
                    SkipWhitespace(input, ref index);
                    if (index >= input.Length)
                        break;

                    // Peek ahead to see if the next item is another parameter (token '=') or a new challenge scheme.
                    var peek = index;
                    var nextToken = ReadToken(input, ref peek);
                    if (string.IsNullOrEmpty(nextToken))
                        return false;

                    SkipWhitespace(input, ref peek);
                    if (peek >= input.Length || input[peek] != '=')
                        break;
                }
            }

            challenges.Add(new OciAuthenticateChallenge(scheme, parameters));
            parsedAny = true;
        }
    }

    private static bool TryReadQuotedString(string input, ref int index, out string value)
    {
        value = string.Empty;
        if (index >= input.Length || input[index] != '"')
            return false;

        index++; // opening quote
        var builder = new StringBuilder();
        while (index < input.Length)
        {
            var ch = input[index++];
            if (ch == '"')
            {
                value = builder.ToString();
                return true;
            }

            if (ch == '\\')
            {
                if (index >= input.Length)
                    return false;

                builder.Append(input[index++]);
                continue;
            }

            if (char.IsControl(ch))
                return false;

            builder.Append(ch);
        }

        return false; // unclosed quote
    }

    private static string ReadToken(string input, ref int index)
    {
        var start = index;
        while (index < input.Length && IsTokenChar(input[index]))
            index++;
        return input[start..index];
    }

    private static void SkipWhitespace(string input, ref int index)
    {
        while (index < input.Length && (input[index] == ' ' || input[index] == '\t'))
            index++;
    }

    private static void SkipWhitespaceAndCommas(string input, ref int index)
    {
        while (index < input.Length && (input[index] == ' ' || input[index] == '\t' || input[index] == ','))
            index++;
    }

    private static bool IsTokenChar(char ch)
        => ch > 0x20 && ch < 0x7F &&
           ch is not ('(' or ')' or '<' or '>' or '@' or ',' or ';' or ':' or '\\' or '"' or '/' or '[' or ']' or '?' or '=' or '{' or '}');
}
