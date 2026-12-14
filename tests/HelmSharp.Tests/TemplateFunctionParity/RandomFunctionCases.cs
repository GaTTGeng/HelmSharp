using System.Text.Json.Nodes;

namespace HelmSharp.Tests;

/// <summary>Check each renderer independently; never require samples to differ or log their values.</summary>
internal static class RandomFunctionCases
{
    public static readonly FunctionCase[] All =
    [
        .. Text("randAlpha", char.IsAsciiLetter),
        .. Text("randAlphaNum", char.IsAsciiLetterOrDigit),
        .. Text("randNumeric", char.IsAsciiDigit),
        .. Text("randAscii", c => c is >= ' ' and <= '~'),

        new("randInt", "half-open", "-2 3", ValidShape: n => InRange(n, -2, 3)),
        new("randInt", "singleton", "4 5", ValidShape: n => InRange(n, 4, 5)),
        // The managed renderer ignores a piped upper bound. Observe its
        // lower-bound guarantee, not a probabilistic out-of-range result.
        new("randInt", "piped-empty-interval", "2", PipelineInput: "2", Observe: "ge $result 2",
            Difference: new(null, "true", HelmError: "error calling randInt: invalid argument to Intn")),
        new("randInt", "quoted-bound", "\"2\" 3",
            PipelineOutput: "kindOf", Difference: new(null, "\"int64\"", HelmError: "expected integer; found \"2\"")),

        new("shuffle", "repetitions", "\"aBbBa!\"", ValidShape: n => Permutation(n, "aBbBa!")),
        new("shuffle", "pipeline", PipelineInput: "\"雪 山雪\"", ValidShape: n => Permutation(n, "雪 山雪")),
        new("shuffle", "empty", "\"\"", PipelineOutput: "len"),
        new("shuffle", "non-string", "7", PipelineOutput: "len", Difference: new(null, "1", HelmError: "expected string; found 7")),
        new("uuidv4", "piped-argument", PipelineInput: "1", PipelineOutput: "len",
            Difference: new(null, "36", HelmError: "wrong number of args for uuidv4: want 0 got 1")),
    ];

    private static FunctionCase[] Text(string name, Func<char, bool> allowed) =>
    [
        new(name, "alphabet", "7", ValidShape: node => node is JsonValue value &&
            value.TryGetValue<string>(out var text) && text.Length == 7 && text.All(allowed)),
        new(name, "empty", "0", PipelineOutput: "len"),
        new(name, "piped-length", PipelineInput: "4", PipelineOutput: "len", Difference: new("4", "10")),
        new(name, "quoted-length", "\"4\"", PipelineOutput: "len",
            Difference: new(null, "4", HelmError: "expected integer; found \"4\"")),
    ];

    private static bool InRange(JsonNode? node, int min, int max) =>
        node is JsonValue value && value.TryGetValue<int>(out var number) && number >= min && number < max;

    private static bool Permutation(JsonNode? node, string original) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) &&
        text.Order().SequenceEqual(original.Order());
}
