namespace HelmSharp.Tests;

/// <summary>
/// Cases for the collections, defaults, logic, reflection and merge family (#360).
/// Differences record both results, never a substitute result for the managed renderer.
/// </summary>
internal static class CollectionFunctionCases
{
    private const string Items = "(list \"b\" \"a\" \"b\")";
    private const string Map = "(dict \"b\" \"second\" \"a\" \"first\")";
    private const string Sparse = "(list nil \"\" false 0 (list) (dict) \"kept\" 2)";
    private const string Source = "$source := dict \"nested\" (dict \"mode\" \"original\")";
    private const string Destination = "(dict \"nested\" (dict \"left\" 1))";
    private const string Incoming = "(dict \"nested\" (dict \"right\" 2))";

    public static readonly FunctionCase[] All =
    [
        // Defaults and logic: distinguish an absent value, a zero, and an empty collection.
        new("default", "nil", "\"fallback\" nil"),
        new("default", "missing-pipeline", "\"fallback\"", PipelineInput: ".Values.absent"),
        new("default", "empty-list", "\"fallback\" (list)"),
        new("default", "nonempty-map", "\"fallback\"", PipelineInput: Map),
        new("coalesce", "first-nonempty", "nil 0 false \"\" (dict) (list) \"chosen\" \"later\""),
        new("coalesce", "all-empty", "nil false 0 \"\""),
        new("empty", "nil", "nil"),
        new("empty", "zero", "0"),
        new("empty", "empty-map", PipelineInput: "(dict)"),
        new("empty", "nonempty-list", PipelineInput: "(list false)"),
        new("empty", "false-string", "\"false\"", Difference: new("false", "true")),
        new("ternary", "true", "\"yes\" \"no\" true"),
        new("ternary", "false-pipeline", "\"yes\" \"no\"", PipelineInput: "false"),
        new("fail", "direct", "\"stop here\"", Error: new("stop here")),
        new("fail", "pipeline", PipelineInput: "\"stop there\"", Error: new("stop there")),

        // Sprig evaluates all arguments before testing them; collections count as one value.
        new("all", "no-operands"),
        new("all", "nil", "true nil"),
        new("all", "false", "true false"),
        new("all", "negative-zero", "1 -0.0"),
        new("all", "empty-string", "\"\""),
        new("all", "nonempty-strings", "\"false\" \" \" \"0\""),
        new("all", "empty-map", "(dict)"),
        new("all", "empty-list", PipelineInput: "(list)"),
        new("all", "bare-list", "list"),
        new("all", "nonempty-collections", "(list false) (dict \"n\" 0)"),
        new("all", "mixed", "true -1 2.5 \"yes\"", PipelineInput: "(list nil)"),
        new("all", "missing-pipeline", "true", PipelineInput: ".Values.missing"),
        new("all", "zero-time", "(toDate \"2006\" \"bad\")"),
        new("all", "zero-literal", PipelineInput: "0x0"),
        new("all", "evaluate-before-test", "$m (set $m \"k\" false)", Setup: "$m := dict"),
        new("all", "late-failure", "false (fail \"still evaluated\")", Error: new("still evaluated")),
        new("all", "nil-command", PipelineInput: "nil", Error: new("nil is not a command")),
        new("any", "no-operands"),
        new("any", "all-empty", "nil false 0 0.0 \"\" (list) (dict)"),
        new("any", "nonempty-string", "\"false\""),
        new("any", "whitespace", PipelineInput: "\" \""),
        new("any", "mixed", "false (dict) -2.5 nil"),
        new("any", "nonempty-map", "false", PipelineInput: "(dict \"ok\" false)"),
        new("any", "missing-pipeline", PipelineInput: ".Values.missing"),
        new("any", "typed-nil-slice", "(fromJsonArray \"null\")"),
        new("any", "typed-nonempty-slice", "(fromJsonArray \"[null]\")"),
        new("any", "empty-file-map", "(.Files.Glob \"absent/*\")"),
        new("any", "typed-zero", "(int \"0\") (float64 \"0\") (addf)"),
        new("any", "result-type", "true", PipelineOutput: "kindOf"),
        new("any", "bare-zero-argument-call", "all"),
        new("any", "late-failure", "true (fail \"still evaluated\")", PipelineInput: "false",
            Error: new("still evaluated")),
        new("any", "nil-command", PipelineInput: "nil", Error: new("nil is not a command")),

        // Observe both the returned map and the original binding after mutation.
        new("dict", "ordered-pairs", "\"enabled\" false \"count\" 3 \"nested\" " + Map),
        new("get", "present", Map + " \"b\""),
        new("get", "missing", Map + " \"missing\"", Difference: new("\"\"", "null")),
        new("hasKey", "false-value", "(dict \"enabled\" false) \"enabled\""),
        new("set", "mutates-source", "$source \"added\" 2", Setup: Source, Observe: "list $source $result"),
        new("unset", "mutates-source", "$source \"nested\"", Setup: Source, Observe: "list $source $result"),
        new("unset", "absent-key", Map + " \"unknown\""),
        new("dig", "nested", "\"outer\" \"a\" \"fallback\" (dict \"outer\" " + Map + ")"),
        new("dig", "missing-pipeline", "\"outer\" \"absent\" \"fallback\"", PipelineInput: "(dict \"outer\" " + Map + ")"),
        new("pick", "subset", Map + " \"a\" \"missing\""),
        new("omit", "subset", Map + " \"b\" \"missing\""),
        new("pluck", "skip-absent-keep-empty", "\"a\" " + Map + " (dict) (dict \"a\" \"\")"),
        // Map iteration order is not a contract. Sort in the chart, not by rewriting test output.
        new("keys", "sorted", Map, PipelineOutput: "sortAlpha"),
        new("values", "sorted-pipeline", PipelineInput: Map, PipelineOutput: "sortAlpha"),

        // A nested write to the copy must leave the original unchanged.
        new("deepCopy", "isolated-nested-write", "$source", Setup: Source,
            Observe: "list (set $result.nested \"mode\" \"copy\") $source"),
        new("mustDeepCopy", "isolated-nested-write", PipelineInput: "$source", Setup: Source,
            Observe: "list (set $result.nested \"mode\" \"copy\") $source"),
        new("merge", "nested", Destination + " " + Incoming),
        new("mustMerge", "nested", Destination + " " + Incoming),
        new("mergeOverwrite", "nested", Destination + " " + Incoming),
        new("mustMergeOverwrite", "nested-pipeline", Destination, PipelineInput: Incoming),
        MergeConflict("merge", overwrite: false),
        MergeConflict("mustMerge", overwrite: false),
        MergeConflict("mergeOverwrite", overwrite: true),
        MergeConflict("mustMergeOverwrite", overwrite: true),

        // Sequence order, filtering and list-only errors.
        new("list", "mixed", "1 false \"last\""),
        new("tuple", "mixed", "\"first\" 2 true"),
        new("append", "item-last", Items + " \"tail\""),
        new("mustAppend", "item-last", Items + " \"tail\""),
        Prepend("prepend"),
        Prepend("mustPrepend"),
        new("concat", "direct", "(list 1 2) (list 3 4)"),
        new("concat", "pipeline-order", "(list 1 2)", PipelineInput: "(list 3 4)",
            Difference: new("[1,2,3,4]", "[3,4,1,2]")),
        new("first", "direct", Items),
        new("first", "empty-list", "(list)"),
        new("last", "pipeline", PipelineInput: Items),
        new("initial", "direct", Items),
        new("rest", "pipeline", PipelineInput: Items),
        new("slice", "end-exclusive", "(list 0 1 2 3) 1 3"),
        .. ChunkCases("chunk"),
        .. ChunkCases("mustChunk"),
        .. SelectorCases("mustFirst", "first"),
        .. SelectorCases("mustLast", "last"),
        .. SelectorCases("mustInitial", "initial"),
        .. SelectorCases("mustRest", "rest"),
        new("mustFirst", "nil-element", "(list nil 1)"),
        new("mustLast", "nil-element", "(list 1 nil)"),
        new("mustFirst", "grouped-nil", "(nil)", Error: new("nil is not a command")),
        new("mustLast", "nil-command", PipelineInput: "(nil)", Error: new("nil is not a command")),
        new("mustFirst", "shared-map", "(list $source)", Setup: Source,
            Observe: "list (set $result \"added\" 2) $source"),
        new("mustFirst", "typed-number", "(int64 1)", Error: new("Cannot find first on type int64")),
        new("mustLast", "wrong-map", Map, Error: new("Cannot find last on type map")),
        new("mustInitial", "empty-kind", "(list)", PipelineOutput: "kindOf"),
        new("mustRest", "empty-kind", PipelineInput: "list", PipelineOutput: "kindOf"),
        new("mustRest", "display", "(list 1 nil (dict \"x\" 2))", PipelineOutput: "toString"),
        new("mustInitial", "nested", "(list (list 1 2) false 3)"),

        // The list is first, so a piped value after a list is an index.
        new("mustSlice", "whole", Items),
        new("mustSlice", "whole-pipe", PipelineInput: Items),
        new("mustSlice", "start-pipe", Items, PipelineInput: "1"),
        new("mustSlice", "end-pipe", Items + " 1", PipelineInput: "2"),
        new("mustSlice", "end-exclusive", Items + " 0 2"),
        new("mustSlice", "end-of-list", Items + " 3"),
        new("mustSlice", "empty-range", Items + " 1 1"),
        new("mustSlice", "empty-list", "(list) -1 3"),
        new("mustSlice", "within-slice", "(mustSlice (list 1 2 3) 1 3) 0 1"),
        new("mustSlice", "empty-slice", "(mustSlice (list 1 2 3) 0 0) 0 1"),
        // A managed slice cannot be extended beyond its visible items.
        new("mustSlice", "beyond-slice", "(mustSlice (list 1 2 3) 0 1) 0 3",
            Difference: new("[1,2,3]", null, ManagedError: typeof(InvalidOperationException))),
        new("mustSlice", "typed-nil", "(fromJsonArray \"null\")"),
        new("mustSlice", "indices", Items + " \"01\" \"0x02\""),
        new("mustSlice", "coercion", Items + " true 2.9"),
        new("mustSlice", "missing-index", Items, PipelineInput: ".Values.missing"),
        new("mustSlice", "nil-index", Items + " nil 2"),
        new("mustSlice", "grouped-nil-index", Items + " (nil)", Error: new("nil is not a command")),
        new("mustSlice", "ignored-extra", Items + " 1 2 0"),
        new("mustSlice", "evaluate-extra", Items + " 1 2 (fail \"still evaluated\")", Error: new("still evaluated")),
        new("mustSlice", "negative", Items + " -1", Error: BoundsError),
        new("mustSlice", "inverted", Items + " 2 1", Error: BoundsError),
        new("mustSlice", "end-past-list", "(list 1 2) 0 3", Error: BoundsError),
        new("mustSlice", "wide-index", Items + " 4294967296", Error: BoundsError),
        new("mustSlice", "nil-list", "nil", Error: NilList("mustSlice")),
        new("mustSlice", "string", "\"abc\" 0 1", Error: new("list should be type of slice or array but string")),
        new("mustSlice", "list-last", "1", PipelineInput: Items, Error: new("list should be type of slice or array but int")),
        new("mustSlice", "missing-list", Error: new("wrong number of args for mustSlice: want at least 1 got 0")),
        new("reverse", "direct", "(list 1 2 3)"),
        new("mustReverse", "pipeline", PipelineInput: "(list 1 2 3)"),
        new("sortAlpha", "ordinal", "(list \"z\" \"B\" \"a\")"),
        new("compact", "sparse", Sparse),
        new("mustCompact", "sparse-pipeline", PipelineInput: Sparse),
        new("uniq", "stable", Items),
        new("mustUniq", "stable-pipeline", PipelineInput: Items),
        new("without", "multiple-removals", Items + " \"a\" \"missing\""),
        new("mustWithout", "multiple-removals", Items + " \"b\" \"missing\""),
        new("has", "present", "\"a\" " + Items),
        new("mustHas", "absent-pipeline", "\"missing\"", PipelineInput: Items),
        new("mustCompact", "wrong-type", "\"bad\"",
            Error: new("Cannot compact on type string", "mustCompact: argument is not a list")),
        new("mustReverse", "wrong-type-pipeline", PipelineInput: "\"bad\"",
            Error: new("Cannot find reverse on type string", "mustReverse: argument is not a list")),
        new("mustUniq", "wrong-type", "\"bad\"",
            Error: new("Cannot find uniq on type string", "mustUniq: argument is not a list")),

        // Reflection must use actual values, not labels inferred from their rendered text.
        new("kindOf", "map", Map),
        new("kindIs", "slice-pipeline", "\"slice\"", PipelineInput: Items),
        new("typeIs", "string", "\"string\" \"text\""),
        new("typeIsLike", "bool-pipeline", "\"bool\"", PipelineInput: "false"),
        new("typeOf", "string", "\"text\"", Difference: new("\"string\"", "\"System.String\"")),
        new("deepEqual", "nested", "(dict \"k\" (list 1 true)) (dict \"k\" (list 1 true))"),
        new("deepEqual", "different-types", "(list 1) (list \"1\")"),
    ];

    private static FunctionError BoundsError => new("error calling mustSlice: reflect.Value.Slice: slice index out of bounds");

    private static FunctionError NilList(string name) =>
        new($"error calling {name}: runtime error: invalid memory address or nil pointer dereference");

    private static FunctionCase[] SelectorCases(string name, string operation) =>
    [
        new(name, "direct", Items),
        new(name, "pipeline", PipelineInput: "list 1 nil false"),
        new(name, "empty", "(list)"),
        new(name, "singleton", "(list 1)"),
        new(name, "typed-nil", "(fromJsonArray \"null\")"),
        new(name, "nil", "nil", Error: NilList(name)),
        new(name, "missing-pipeline", PipelineInput: ".Values.missing", Error: NilList(name)),
        new(name, "wrong-type", "\"bad\"", Error: new($"error calling {name}: Cannot find {operation} on type string")),
        new(name, "extra", Items, PipelineInput: "1", Error: new($"wrong number of args for {name}: want 1 got 2")),
    ];

    private static FunctionCase[] ChunkCases(string name)
    {
        var size = new FunctionError($"error calling {name}: runtime error: makeslice: len out of range");
        return
        [
            new(name, "partial-tail", "2 (list 1 2 3 4 5)"),
            new(name, "pipeline", "2", PipelineInput: "list 1 nil false 4"),
            new(name, "empty", "2 (list)"),
            new(name, "wide-size", "$n (list 1 2)", Setup: "$n := int \"4294967296\""),
            new(name, "integral-constant", "2.0 " + Items),
            new(name, "nested-display", "2 (list (dict \"x\" 1) nil (list 3 4))", PipelineOutput: "toString"),
            new(name, "zero", "0 (list 1)", Error: size),
            new(name, "negative-empty", "-2 (list)", Error: size),
            new(name, "negative-singleton", "-2 (list 1)"),
            new(name, "negative-no-groups", "-2 (list 1 2 3)"),
            new(name, "negative-rejected", "-2 (list 1 2 3 4)", Error: size),
            new(name, "nil", "2 nil", Error: NilList(name)),
            new(name, "wrong-type", "2 \"abc\"", Error: new($"error calling {name}: Cannot chunk type string")),
            new(name, "type-before-size", "0 false", Error: new("Cannot chunk type bool")),
            new(name, "typed-size", "(int64 1) " + Items, Error: new("wrong type for value; expected int")),
            new(name, "quoted-size", "\"2\" " + Items, Error: new("expected integer; found \"2\"")),
            new(name, "missing-argument", "2", Error: new($"wrong number of args for {name}: want 2 got 1")),
        ];
    }

    private static FunctionCase Prepend(string name) =>
        new(name, "argument-order", "(list \"tail\") \"head\"",
            Difference: new("""["head","tail"]""", """[["tail"]]"""));

    private static FunctionCase MergeConflict(string name, bool overwrite)
    {
        // The destination has a nested conflict and the source adds a top-level key.
        // Reading both bindings detects precedence and whether the destination was mutated.
        const string original = """{"nested":{"mode":"original"},"added":true}""";
        const string replaced = """{"nested":{"mode":"updated"},"added":true}""";
        const string managedSource = """{"nested":{"mode":"updated"}}""";
        var helm = overwrite ? replaced : original;
        return new(name, "conflict-and-identity", "$source (dict \"nested\" (dict \"mode\" \"updated\") \"added\" true)",
            Setup: Source, Observe: "list $source $result",
            Difference: new($"[{helm},{helm}]", $"[{managedSource},{replaced}]"));
    }
}
