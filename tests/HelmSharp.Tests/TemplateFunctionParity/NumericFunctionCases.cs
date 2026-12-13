namespace HelmSharp.Tests;

/// <summary>Arithmetic, conversions, semver and Go template built-ins assigned to #361.</summary>
internal static class NumericFunctionCases
{
    public static readonly FunctionCase[] All =
    [
        // Integer arithmetic, argument order, rounding and the first inexact double integer.
        new("add", "variadic", "2 3 4"),
        new("add", "pipeline", "2 3", PipelineInput: "4"),
        new("add", "above-double-precision", "9007199254740992 1",
            Difference: new("9007199254740993", "9007199254740992")),
        new("add1", "direct", "4"),
        new("add1", "signed-string-pipeline", PipelineInput: "\"-2\""),
        new("add1", "truncate-number", "2.8"),
        new("add1", "fractional-string", "\"2.8\""),
        new("add1", "int64-wrap", "\"9223372036854775807\""),
        new("add1", "no-operand",
            Error: new("wrong number of args for add1: want 1 got 0", ManagedType: typeof(ArgumentException))),
        new("add1", "extra-operand", "4", PipelineInput: ".Values.missing",
            Error: new("wrong number of args for add1: want 1 got 2", ManagedType: typeof(ArgumentException))),
        new("add1", "leading-zero-string", "\"010\"", Difference: new("9", "11")),
        new("add1", "hexadecimal-string", PipelineInput: "\"0xff\"", Difference: new("256", "1")),
        new("sub", "direct", "9 1"),
        new("sub", "pipeline-order", "9", PipelineInput: "1", Difference: new("8", "-8")),
        new("sub", "extra-operand", "5 2 1", Difference: Rejects("wrong number of args for sub: want 2 got 3", "2")),
        new("mul", "variadic", "2 3 5"),
        new("div", "exact", "12 3"),
        new("div", "fractional-quotient", "5 2", Difference: new("2", "2.5")),
        new("div", "missing-divisor", "8", Difference: Rejects("wrong number of args for div: want 2 got 1", "8")),
        new("div", "zero-divisor", "5 0", Difference: Rejects("integer divide by zero", "0")),
        new("mod", "remainder", "17 5"),
        new("mod", "zero-divisor", "7 0", Difference: Rejects("integer divide by zero", "0")),
        new("max", "pipeline", "4 5", PipelineInput: "8"),
        new("max", "no-operands", Error: new("wrong number of args for max: want at least 1 got 0", "Sequence contains no elements")),
        new("min", "variadic", "5 2 9"),
        new("ceil", "negative", "-2.75"),
        new("floor", "pipeline", PipelineInput: "2.75"),
        new("round", "decimal-places", "12.346 2"),
        new("round", "halfway", "2.5 0", Difference: new("3", "2")),

        // Preserve the type of each observed result in the JSON envelope.
        new("atoi", "decimal", "\"0042\""),
        new("atoi", "invalid", PipelineInput: "\"not-numeric\""),
        new("float64", "decimal", "\"4.5\""),
        new("int", "truncate", PipelineInput: "7.75"),
        new("int64", "wide-integer", "\"9007199254740993\""),
        new("toDecimal", "octal", "\"0777\""),
        new("toDecimal", "invalid-octal", PipelineInput: "\"089\""),
        new("toString", "boolean", "true"),
        new("until", "half-open", PipelineInput: "4"),
        new("untilStep", "descending", "5 0 -2"),
        new("untilStep", "pipeline-order", "1 7", PipelineInput: "2", Difference: new("[1,3,5]", "[]")),

        // These call the template helpers, not the chart's kubeVersion validator.
        new("semver", "prerelease-and-build", "\"1.2.3-rc.1+demo\""),
        new("semver", "normalize-prefix", PipelineInput: "\"v1.2.3\"",
            Difference: new("\"1.2.3\"", "\"v1.2.3\"")),
        new("semver", "invalid", "\"invalid\"", Difference: Rejects("invalid semantic version", "\"invalid\"")),
        new("semverCompare", "inclusive", "\">=1.2.3\" \"1.2.3\""),
        new("semverCompare", "caret-pipeline", "\"^1.4.0\"", PipelineInput: "\"1.8.2\""),
        new("semverCompare", "tilde-upper-bound", "\"~1.4.0\" \"1.5.0\""),
        new("semverCompare", "compound-upper-bound", "\">=1.2.3 <2.0.0\" \"2.0.0\"",
            Difference: new("false", "true")),
        new("semverCompare", "prerelease", "\">=1.2.3\" \"1.3.0-rc.1\"", Difference: new("false", "true")),
        new("semverCompare", "invalid-constraint", "\"bad-range\" \"1.2.3\"",
            Difference: Rejects("improper constraint: \"bad-range\"", "false")),

        // Go template comparisons and indexing: a CLI failure is not a false or null result.
        new("and", "booleans", "true false"),
        new("and", "last-value", "\"first\" \"second\"", Difference: new("\"second\"", "true")),
        new("or", "booleans", "false true"),
        new("not", "pipeline", PipelineInput: "false"),
        new("eq", "pipeline", "\"west\"", PipelineInput: "\"west\""),
        new("eq", "mixed-types", "1 \"1\"", Difference: Rejects("incompatible types for comparison", "true")),
        new("eq", "missing-operand", "1", Difference: Rejects("missing argument for comparison", "false")),
        new("ne", "different", "1 2"),
        new("lt", "strings", "\"a\" \"b\""),
        new("le", "inclusive", "7 7"),
        new("gt", "numbers", "8 4"),
        new("gt", "pipeline-order", "2", PipelineInput: "10", Difference: new("false", "true")),
        new("ge", "inclusive", "8 8"),
        new("index", "map-and-list", "(dict \"names\" (list \"a\" \"b\")) \"names\" 1"),
        new("index", "outside-list", "(list \"a\" \"b\") 4", Difference: Rejects("index out of range: 4", "null")),
        new("index", "string-subscript", "(list \"a\") \"0\"",
            Difference: Rejects("cannot index slice/array with type string", "\"a\"")),
        new("len", "list-pipeline", PipelineInput: "(list 1 2 3)"),
        new("len", "utf8-bytes", "\"雪\"", Difference: new("3", "1")),

        // printf reports bad verbs and missing operands as text; a missing format is fatal.
        new("print", "adjacent-numbers", "1 2 \"x\""),
        new("print", "pipeline", "\"prefix-\"", PipelineInput: "\"end\""),
        new("println", "newline", "1 2"),
        new("printf", "decimal", "\"%d\" 42"),
        new("printf", "precision", "\"%.2f\" 1.5", Difference: new("\"1.50\"", "\"%.2f\"")),
        new("printf", "mixed-verbs", "\"%d/%s\" 7 \"x\"", Difference: new("\"7/x\"", "\"7/7\"")),
        new("printf", "wrong-type", "\"%d\" \"str\"", Difference: new("\"%!d(string=str)\"", "\"str\"")),
        new("printf", "missing-operand", "\"%d\"", Difference: new("\"%!d(MISSING)\"", "\"%d\"")),
        new("printf", "missing-format", Difference: Rejects("wrong number of args for printf: want at least 1 got 0", "\"\"")),
    ];

    private static FunctionDifference Rejects(string helmError, string managedJson) =>
        new(HelmJson: null, ManagedJson: managedJson, HelmError: helmError);
}
