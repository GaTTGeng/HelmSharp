using System.Text.Json;
using System.Text.RegularExpressions;

namespace HelmSharp.Tests;

/// <summary>Text, regular expressions, paths, URLs, JSON, encodings and digests assigned to #359.</summary>
internal static class TextFunctionCases
{
    public static readonly FunctionCase[] All =
    [
        // Text, argument order and whitespace.
        .. Pair("abbrev", "\"blue-green\"", "7", both: Text("blue...", "blue-gr")),
        .. Pair("camelcase", "\"blue_green\""),
        .. Pair("cat", "\"green\"", "\"blue\"", pipeline: Text("blue green", "green blue")),
        .. Pair("contains", "\"blue-green\"", "\"ue-\""),
        .. Pair("hasPrefix", "\"blue-green\"", "\"blue\""),
        .. Pair("hasSuffix", "\"blue-green\"", "\"green\""),
        .. Pair("indent", "\"red\\nblue\"", "2", direct: Text("  red\n  blue", "")),
        .. Pair("initials", "\"Blue Green\""),
        .. Pair("join", "(list \"red\" \"blue\")", "\" + \""),
        .. Pair("kebabcase", "\"BlueGreen\""),
        .. Pair("lower", "\"CAFÉ\""),
        .. Pair("nindent", "\"red\\nblue\"", "1", direct: Text("\n red\n blue", "\n")),
        .. Pair("nospace", "\"a b c\""),
        .. Pair("plural", "2", "\"pod\" \"pods\"", both: Text("pods", "pod")),
        .. Pair("quote", "\"say \\\"hi\\\"\""),
        .. Pair("repeat", "\"雪\"", "3"),
        .. Pair("replace", "\"red red\"", "\"red\" \"blue\""),
        .. Pair("snakecase", "\"BlueGreen\""),
        .. Pair("split", "\"a,b,\"", "\",\""),
        .. Pair("splitList", "\"a,b,\"", "\",\""),
        .. Pair("squote", "\"blue\""),
        .. Pair("substr", "\"hello\"", "1 4"),
        .. Pair("swapcase", "\"Blue Green\""),
        .. Pair("title", "\"blue green\""),
        .. Pair("trim", "\"  blue  \""),
        .. Pair("trimAll", "\".blue.\"", "\".\""),
        .. Pair("trimPrefix", "\"v1.2\"", "\"v\""),
        .. Pair("trimSuffix", "\"blue.yaml\"", "\".yaml\""),
        .. Pair("trunc", "\"chart\"", "3"),
        .. Pair("untitle", "\"Chart\""),
        .. Pair("upper", "\"écran\""),
        .. Pair("wrap", "\"blue green\"", "12"),
        .. Pair("wrapWith", "\"blue green\"", "5 \"|\"",
            both: Text("blue|green", $"blue{Environment.NewLine}| green")),

        // Go puts the pipeline result last, including regex limits and replacement text.
        .. Pair("regexFind", "\"a12b34\"", "\"[0-9]+\""),
        .. Pair("regexFindAll", "-1", "\"[0-9]+\" \"a12b34\"", pipeline: new("[\"12\",\"34\"]", "[\"1\"]")),
        .. Pair("regexMatch", "\"v42\"", "\"^v[0-9]+$\""),
        .. Pair("regexReplaceAll", "\"${1}!\"", "\"([0-9]+)\" \"v12\"", pipeline: Text("v12!", "${v12}!")),
        .. Pair("regexReplaceAllLiteral", "\"$1\"", "\"([0-9]+)\" \"v12\"", pipeline: Text("v$1", "$v12")),
        .. Pair("mustRegexReplaceAllLiteral", "\"$1\"", "\"([0-9]+)\" \"v12\""),
        .. Pair("regexSplit", "-1", "\"[,;]\" \"a,b;c\"", pipeline: new("[\"a\",\"b\",\"c\"]", "[\"-1\"]")),

        // Inspect clean's basename rather than a host-specific drive or separator.
        .. Pair("base", "\"chart/values.yaml\""),
        .. Pair("clean", "\"charts/green/blue/..\"", observe: "base $result"),
        .. Pair("dir", "\"chart/values.yaml\""),
        .. Pair("ext", "\"chart/values.yaml\""),
        .. Pair("isAbs", "\"/charts/blue\""),
        .. Pair("urlParse", "\"https://example.test:8443/a%20b?q=a+b#frag\""),
        .. Pair("urlJoin", "(dict \"scheme\" \"https\" \"host\" \"example.test\" \"path\" \"/雪 day\" \"query\" \"x=y\")"),

        // Keep serialized strings distinct from decoded maps and lists. Compare
        // pretty JSON and wrapped lines with LF rather than the host newline.
        .. Pair("fromJson", "`{\"names\":[\"blue\",\"green\"]}`"),
        .. Pair("mustToJson", "(dict \"name\" \"blue\")"),
        .. Pair("toJson", "(list \"blue\" \"green\")"),
        .. Pair("toPrettyJson", "(dict \"name\" \"blue\")", observe: "replace \"\\r\\n\" \"\\n\" $result"),
        .. Pair("toRawJson", "(dict \"name\" \"blue\")"),

        new("mustFromJson", "direct", "`{\"name\":\"blue\",\"items\":[1,true,null]}`"),
        new("mustFromJson", "pipeline", PipelineInput: "`{\"name\":\"blue\",\"items\":[1,true,null]}`"),
        new("mustFromJson", "scalar", "`42`", PipelineOutput: "kindOf"),
        new("mustFromJson", "null", PipelineInput: "`null`"),
        new("mustFromJson", "array", "`[false,2.75,\"three\",{\"a\":1,\"A\":2},{}]`",
            Observe: "list $result (mustDeepCopy $result) (deepEqual (last $result) (dict)) (deepEqual $result (deepCopy $result))"),
        new("mustFromJson", "object-keys", "`{\"a\":1,\"A\":2,\"a\":3}`",
            Observe: "list $result (deepCopy $result) (deepEqual $result (mustDeepCopy $result))"),
        new("mustFromJson", "malformed", "`[`", Error: new("error calling mustFromJson: unexpected end of JSON input")),
        new("mustFromJson", "invalid-literal", PipelineInput: "`not-json`",
            Error: new("error calling mustFromJson: invalid character 'o' in literal null (expecting 'u')")),
        new("mustFromJson", "wrong-type", "1", Error: new("expected string")),
        new("mustFromJson", "overflow", "`1e400`",
            Error: new("error calling mustFromJson: json: cannot unmarshal number 1e400 into Go value of type float64")),

        new("mustToPrettyJson", "direct", "(dict \"z\" (list nil \"雪\" \"<a&b>\") \"a\" \"hello\")"),
        new("mustToPrettyJson", "pipeline", PipelineInput: "(dict \"z\" (list nil \"雪\" \"<a&b>\") \"a\" \"hello\")"),
        new("mustToPrettyJson", "null", "nil"),
        new("mustToPrettyJson", "missing-value", PipelineInput: ".Values.unset"),
        new("mustToPrettyJson", "scalar", "\"blue\""),
        new("mustToPrettyJson", "escapes", "(list \"é\" \"😀\" `\\u003c` \"a\\nb\" \"+\" \"<>&\")"),
        new("mustToPrettyJson", "non-finite", PipelineInput: "(dict \"n\" (float64 \"NaN\"))",
            Error: new("error calling mustToPrettyJson: json: unsupported value: NaN")),
        new("mustToPrettyJson", "extra-argument", "\"a\"", PipelineInput: "\"b\"",
            Error: new("wrong number of args for mustToPrettyJson: want 1 got 2")),
        new("mustToPrettyJson", "dictionary-order", "(dict \"z\" nil \"b\" (dict \"c\" \"value\" \"aa\" \"z\") \"a\" (list))"),

        new("mustToRawJson", "direct", "(dict \"z\" (list nil \"雪\" \"<a&b>\") \"a\" \"hello\")"),
        new("mustToRawJson", "pipeline", PipelineInput: "(dict \"z\" (list nil \"雪\" \"<a&b>\") \"a\" \"hello\")"),
        new("mustToRawJson", "null", "nil"),
        new("mustToRawJson", "missing-value", PipelineInput: ".Values.unset"),
        new("mustToRawJson", "scalar", "\"blue\""),
        new("mustToRawJson", "escapes", "(list \"é\" \"😀\" `\\u003c` \"a\\nb\" \"+\" \"<>&\")"),
        new("mustToRawJson", "non-finite", PipelineInput: "(float64 \"+Infinity\")",
            Error: new("error calling mustToRawJson: json: unsupported value: +Inf")),
        new("mustToRawJson", "extra-argument", "\"a\"", PipelineInput: "\"b\"",
            Error: new("wrong number of args for mustToRawJson: want 1 got 2")),
        new("mustToRawJson", "exponents",
            "(list (float64 \"1e-5\") (float64 \"1e-6\") (float64 \"1e-7\") (float64 \"1e+17\") (float64 \"1e+21\"))"),

        // Encodings and digests use ordinary UTF-8 text, not generated inputs.
        .. Pair("adler32sum", "\"chart\"", both: Text("101646867", "060f0213")),
        .. Pair("b32dec", "\"NBSWY3DP\""),
        .. Pair("b32enc", "\"hello\""),
        .. Pair("b64dec", "\"6Zuq\""),
        .. Pair("b64enc", "\"雪\""),
        .. Pair("sha1sum", "\"café\""),
        .. Pair("sha256sum", "\"雪\""),
        .. Pair("sha512sum", "\"chart\""),

        // Empty strings, Unicode boundaries, escaping and invalid inputs.
        new("trim", "empty", "\"\""),
        new("contains", "empty-needle", "\"\" \"chart\""),
        new("repeat", "zero", "0 \"blue\""),
        new("repeat", "negative", "-1 \"blue\"",
            Error: new("negative Repeat count", "count", typeof(ArgumentOutOfRangeException))),
        new("substr", "invalid-range", "4 2 \"hello\"", Error: new("slice bounds out of range [4:2]")),
        new("trunc", "utf8-boundary", "3 \"雪day\"", Difference: Text("雪", "雪da")),
        new("snakecase", "acronym", "\"HTTPServer\"", Difference: Text("http_server", "h_t_t_p_server")),
        new("squote", "apostrophe", "\"it's\"", Difference: Text("'it's'", "'it\\'s'")),
        new("quote", "backslash-and-tab", "\"a\\\\b\\tc\""),
        new("indent", "blank-line", "2 \"a\\n\\nb\"", Difference: Text("  a\n  \n  b", "")),
        new("wrap", "line-break", "5 \"blue green\"", Observe: "replace \"\\r\\n\" \"\\n\" $result"),
        new("plural", "zero", "\"pod\" \"pods\" 0", Difference: Text("pods", "pod")),
        new("splitList", "empty-input", "\",\" \"\""),
        new("regexFind", "no-match", "\"[0-9]+\" \"abc\""),
        new("regexFindAll", "limited", "\"[0-9]+\" \"a12b34\" 1",
            Difference: new("[\"12\"]", "[\"12\",\"34\"]")),
        new("regexSplit", "limited", "\",\" \"a,b,c\" 2",
            Difference: new("[\"a\",\"b,c\"]", "[\"a\",\"b\",\"c\"]")),
        new("regexMatch", "invalid-pattern", "\"[\" \"blue\"",
            Difference: new("false", null, ManagedError: typeof(RegexParseException))),
        new("regexFind", "invalid-pattern", "\"[\" \"blue\"", Error: InvalidPattern()),
        new("regexFindAll", "invalid-pattern", "\"[\" \"blue\" -1", Error: InvalidPattern()),
        new("regexReplaceAll", "invalid-pattern", "\"[\" \"blue\" \"x\"", Error: InvalidPattern()),
        new("regexReplaceAllLiteral", "invalid-pattern", "\"[\" \"blue\" \"x\"", Error: InvalidPattern()),
        new("mustRegexReplaceAllLiteral", "invalid-pattern", "\"[\" \"blue\" \"x\"", Error: InvalidPattern()),
        new("regexSplit", "invalid-pattern", "\"[\" \"blue\" -1", Error: InvalidPattern()),
        new("clean", "relative-rooted", "\"charts/./blue\"",
            Observe: "isAbs $result", Difference: new("false", "true")),
        new("base", "trailing-slash", "\"chart/\"", Difference: Text("chart", "")),
        new("dir", "plain-name", "\"values.yaml\"", Difference: Text(".", "")),
        new("isAbs", "relative", "\"charts/blue\""),
        new("urlParse", "invalid-escape", "\"https://example.test/%zz\"", Error: new("invalid URL escape")),
        new("urlJoin", "invalid-path-type", "(dict \"path\" 1)",
            Error: new("unable to parse path key, must be of type string")),
        new("fromJson", "invalid-json", "\"broken\"",
            Difference: new("{\"Error\":\"invalid character 'b' looking for beginning of value\"}", "null")),
        new("toJson", "html-escape", "\"<a&b>\"",
            Difference: Text("\"\\u003ca\\u0026b\\u003e\"", "\"\\u003Ca\\u0026b\\u003E\"")),
        new("toRawJson", "html-escape", "\"<a&b>\"", Difference: Text("\"<a&b>\"", "\"\\u003Ca&b\\u003E\"")),
        new("mustToJson", "unicode", "\"雪\"", Difference: Text("\"雪\"", "\"\\u96EA\"")),
        new("adler32sum", "unicode", "\"雪\"", Difference: Text("77464111", "96eb96eb")),
        new("b32enc", "padding", "\"a\"", Difference: Text("ME======", "ME")),
        new("b32dec", "invalid-base32", "\"!\"",
            Difference: Text("illegal base32 data at input byte 0", "\u0000")),
        new("b64dec", "invalid-base64", "\"!\"",
            Difference: new("\"illegal base64 data at input byte 0\"", null, ManagedError: typeof(FormatException))),
        new("b64enc", "empty", "\"\""),
        new("sha256sum", "empty", "\"\""),
    ];

    // Use identical operands for direct and pipeline calls. Each is a separate named test.
    private static FunctionCase[] Pair(string function, string last, string arguments = "",
        string? observe = null, FunctionDifference? both = null,
        FunctionDifference? direct = null, FunctionDifference? pipeline = null) =>
    [
        new(function, "direct", arguments.Length == 0 ? last : arguments + " " + last,
            Observe: observe, Difference: direct ?? both),
        new(function, "pipeline", arguments, PipelineInput: last,
            Observe: observe, Difference: pipeline ?? both),
    ];

    private static FunctionDifference Text(string helm, string managed) =>
        new(JsonSerializer.Serialize(helm), JsonSerializer.Serialize(managed));

    private static FunctionError InvalidPattern() =>
        new("missing closing ]", "'['", typeof(RegexParseException));
}
