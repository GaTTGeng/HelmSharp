using System.Text.Json.Nodes;

namespace HelmSharp.Tests;

internal sealed record FunctionError(string Helm, string? Managed = null, Type? ManagedType = null);

internal sealed record FunctionCase(
    string Function,
    string Scenario,
    string Arguments = "",
    string? PipelineInput = null,
    FunctionError? Error = null,
    Func<JsonNode?, bool>? ValidShape = null,
    string? Helpers = null,
    string? PipelineOutput = null)
{
    // Generate the call from the owner name, not from a second free-form function label.
    public string Invocation =>
        (PipelineInput is null ? "" : $"{PipelineInput} | ") + Function +
        (Arguments.Length == 0 ? "" : " " + Arguments) +
        (PipelineOutput is null ? "" : " | " + PipelineOutput);
}

internal sealed record FunctionFamily(int Issue, string[] Pending, FunctionCase[] Cases)
{
    public IEnumerable<string> OwnedNames =>
        Pending.Concat(Cases.Select(c => c.Function).Distinct(StringComparer.Ordinal));
}

/// <summary>
/// Ownership is not coverage. Replace a pending name with one or more named cases in
/// the same family; never add a newly supported function to the legacy pending list.
/// </summary>
internal static class FunctionParityManifest
{
    public static readonly string[] RendererOnly = ["mustSortAlpha"];

    public static readonly FunctionFamily[] Families =
    [
        // Helm-only additions
        new(358, [], HelmHelperCases.All),

        // Text, regex, paths, URLs, serialization, encoding and digests
        new(359,
        [
            "abbrev", "adler32sum", "b32dec", "b32enc", "b64dec", "b64enc", "base", "camelcase", "cat",
            "clean", "contains", "dir", "ext", "fromJson", "hasPrefix", "hasSuffix", "indent", "initials",
            "isAbs", "join", "kebabcase", "lower", "mustRegexReplaceAllLiteral", "mustToJson", "nindent",
            "nospace", "plural", "quote", "regexFind", "regexFindAll", "regexMatch", "regexReplaceAll",
            "regexReplaceAllLiteral", "regexSplit", "repeat", "replace", "sha1sum", "sha256sum", "sha512sum",
            "snakecase", "split", "splitList", "squote", "swapcase", "title", "toJson", "toPrettyJson",
            "toRawJson", "trim", "trimAll", "trimPrefix", "trimSuffix", "trunc", "untitle", "upper",
            "urlJoin", "urlParse", "wrap", "wrapWith",
        ],
        [
            new("substr", "direct", "1 4 \"hello\""),
            new("substr", "pipeline", "1 4", PipelineInput: "\"hello\""),
            new("substr", "invalid-range", "4 2 \"hello\"", Error: new("slice bounds out of range [4:2]")),
        ]),

        // Collections, defaults, logic, reflection and merge
        new(360,
        [
            "append", "coalesce", "compact", "concat", "deepCopy", "deepEqual", "default", "dict", "dig",
            "empty", "fail", "first", "get", "has", "hasKey", "initial", "keys", "kindIs", "kindOf", "last",
            "list", "merge", "mergeOverwrite", "mustAppend", "mustCompact", "mustDeepCopy", "mustHas",
            "mustMerge", "mustMergeOverwrite", "mustPrepend", "mustReverse", "mustUniq", "mustWithout",
            "omit", "pick", "pluck", "prepend", "rest", "reverse", "set", "slice", "sortAlpha", "ternary",
            "tuple", "typeIs", "typeIsLike", "typeOf", "uniq", "unset", "values", "without",
        ], []),

        // Arithmetic, conversions, semver and Go text/template built-ins
        new(361,
        [
            "add", "atoi", "ceil", "div", "float64", "floor", "int", "int64", "max", "min", "mod", "mul",
            "round", "semver", "semverCompare", "sub", "toDecimal", "toString", "until", "untilStep", "and",
            "eq", "ge", "gt", "index", "le", "len", "lt", "ne", "not", "or", "print", "printf", "println",
        ], []),

        // Time, randomness, passwords and keys
        new(362,
        [
            "bcrypt", "date", "dateInZone", "duration", "durationRound", "genPrivateKey", "now", "randAlpha",
            "randAlphaNum", "randAscii", "randInt", "randNumeric", "shuffle", "unixEpoch",
        ],
        [
            new("uuidv4", "version-and-variant", ValidShape: IsUuidV4),
        ]),
    ];

    public static IEnumerable<FunctionCase> Cases => Families.SelectMany(f => f.Cases);

    private static bool IsUuidV4(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) &&
        Guid.TryParseExact(text, "D", out _) && text.Length == 36 && text[14] == '4' &&
        "89abAB".Contains(text[19]);
}
