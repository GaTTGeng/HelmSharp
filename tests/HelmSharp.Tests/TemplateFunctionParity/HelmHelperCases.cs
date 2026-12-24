using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace HelmSharp.Tests;

internal static class HelmHelperCases
{
    private const string Padded = "{{ define \"probe.name\" }}\n\t {{ .Release.Name }}  \n{{ end }}";
    private const string ConfigMap = "\"v1\" \"ConfigMap\" \"default\"";

    public static readonly FunctionCase[] All =
    [
        new("fromJsonArray", "direct", "`[1,{\"name\":\"blue\",\"ports\":[80,443]},false,null]`"),
        new("fromJsonArray", "pipeline", PipelineInput: "`[\"one\",2.5,true]`"),
        new("fromJsonArray", "empty", "`[]`",
            Observe: "list $result (deepEqual $result (list)) (deepEqual (list) $result)"),
        new("fromJsonArray", "null", "`null`",
            Observe: "list $result (deepCopy $result) (deepEqual $result (list)) (deepEqual $result (mustDeepCopy $result))"),
        new("fromJsonArray", "null-kind", PipelineInput: "`null`", PipelineOutput: "kindOf"),
        new("fromJsonArray", "number", "`42`"),
        new("fromJsonArray", "object", PipelineInput: "`{\"name\":\"blue\"}`"),
        new("fromJsonArray", "incomplete", "`[`"),
        new("fromJsonArray", "invalid", PipelineInput: "`not-json`"),
        new("fromJsonArray", "trailing-comma", "`[1,]`"),
        new("fromJsonArray", "wrong-type", "true", Error: new("expected string")),
        new("fromJsonArray", "missing-argument", Error: new("wrong number of args for fromJsonArray: want 1 got 0")),
        new("fromJsonArray", "null-length", "`null`", PipelineOutput: "len"),
        new("fromJsonArray", "typed-null", PipelineInput: "`null`", PipelineOutput: "mustToRawJson"),
        new("fromJsonArray", "overflow", "`[1e400]`"),
        new("fromJsonArray", "scalar-display", "`[null, true, 2]`", PipelineOutput: "toString"),

        new("fromYamlArray", "direct", "\"- name: blue\\n  ports: [80, 443]\\n- null\""),
        new("fromYamlArray", "pipeline", PipelineInput: "`[yes, false, 1.25, \"2\", null, [a, b]]`"),
        new("fromYamlArray", "empty", "`[]`",
            Observe: "list $result (deepEqual $result (list)) (deepEqual (list) $result)"),
        new("fromYamlArray", "null", PipelineInput: "`null`"),
        new("fromYamlArray", "empty-input", "\"\""),
        new("fromYamlArray", "string", "`hello`"),
        new("fromYamlArray", "object", PipelineInput: "`name: blue`"),
        new("fromYamlArray", "incomplete", "`[`"),
        new("fromYamlArray", "invalid", PipelineInput: "`[blue, green`"),
        new("fromYamlArray", "number-kind", "`[3]`", PipelineOutput: "first | kindOf"),
        new("fromYamlArray", "nil", "nil", Error: new("cannot assign nil to string")),
        new("fromYamlArray", "extra-argument", "\"a\"", PipelineInput: "\"b\"",
            Error: new("wrong number of args for fromYamlArray: want 1 got 2")),
        new("fromYamlArray", "scalar-types",
            "`[0x10, 0o17, 0b11, 1_000, 10.50, \"0x10\", true, +0644, -010, -0x10, " +
            "-0b11, +0o22, -0XFF, +0xA_F, -0B10, -0o17, +08, -09, \"-010\", +0xzz, -0b2, +0o8]`"),
        new("fromYamlArray", "non-finite", "`[.NaN]`"),
        new("fromYamlArray", "merge", "\"- &meta {color: red, count: 2}\\n- <<: *meta\\n  count: 3\""),
        new("fromYamlArray", "first-document", PipelineInput: "\"- name: one\\n- name: two\\n---\\n- ignored\""),
        new("fromYamlArray", "map-display", PipelineInput: "\"- name: a\\n- name: b\"", PipelineOutput: "toString"),

        new("fromToml", "nested-tables",
            "\"title='blue'\\n[server.tls]\\nenabled=true\\nports=[80,443]\\n[other]\\nquota=1.25\""),
        new("fromToml", "pipeline", PipelineInput: "`alias.name='db'`"),
        new("fromToml", "case-and-quoted-keys", "\"Name='one'\\nname='two'\\n'key.with.dots'=7\""),
        new("fromToml", "numbers",
            "\"i=1_000\\nhex=0x2a\\nbin=0b11\\noctal=0o17\\nneg=-12\\nexp=1.2e3\\nquoted='42'\""),
        new("fromToml", "number-kinds", "\"i=1\\nf=1.0\"",
            Observe: "list (kindOf $result.i) (kindOf $result.f)"),
        new("fromToml", "tables-and-arrays", PipelineInput:
            "\"[[items]]\\nname='one'\\n[[items]]\\nname='two'\\nattrs={ active=true, tags=['a', 'b'] }\""),
        new("fromToml", "offset-date", "`when=1979-05-27T07:32:00.125-07:00`"),
        new("fromToml", "nanosecond-date", "`when=1979-05-27T07:32:00.123456789-07:00`",
            Difference: new("""{"when":"1979-05-27T07:32:00.123456789-07:00"}""",
                """{"when":"1979-05-27T07:32:00.1234567-07:00"}""")),
        new("fromToml", "local-kinds", "\"date=2024-02-29\\nclock=12:34:56\\nlocal=2024-02-29T12:34:56\""),
        new("fromToml", "empty", "\"\""),
        new("fromToml", "broken-array", PipelineInput: "`bad = [`",
            Difference: new("""{"Error":"toml: line 1 (last key \"bad\"): unexpected EOF; expected value"}""",
                """{"Error":"toml: invalid document"}""")),
        new("fromToml", "duplicate-key", "\"a=1\\na=2\"", ValidShape: TomlError),
        new("fromToml", "invalid-bare-value", "`key=oops`", ValidShape: TomlError),
        new("fromToml", "wrong-type", "true", Error: new("expected string")),
        new("fromToml", "nil", "nil", Error: new("cannot assign nil to string")),
        new("fromToml", "missing-argument", Error: new("wrong number of args for fromToml: want 1 got 0")),
        new("fromToml", "extra-argument", "\"k=1\"", PipelineInput: "\"k=2\"",
            Error: new("wrong number of args for fromToml: want 1 got 2")),

        new("toToml", "sorted-scalars", "(dict \"z\" 3 \"a\" \"first\" \"b\" true \"key.with.dots\" \"quoted\")"),
        new("toToml", "pipeline", PipelineInput: "(dict \"ports\" (list 80 443) \"tier\" \"edge\")"),
        new("toToml", "nested-tables",
            "(dict \"z\" 3 \"server\" (dict \"port\" 80 \"host\" \"local\" \"sub\" (dict \"x\" 2)) \"zones\" (dict \"skip\" true))"),
        new("toToml", "tables-and-arrays", PipelineInput:
            "(dict \"apps\" (list (dict \"name\" \"blue\" \"tags\" (list \"a\" \"b\")) (dict \"name\" \"green\")))"),
        new("toToml", "nested-arrays", "(dict \"p\" (list (list 1 2) (list 3)))"),
        new("toToml", "mixed-inline-table", "(dict \"a\" (list \"x\" (dict \"z\" true \"b\" 3)))"),
        new("toToml", "scalar", "\"blue\""),
        new("toToml", "table-array-order", "(dict \"x\" 1 \"y\" (list (dict \"k\" 1)) \"z\" (dict \"a\" 2))"),
        new("toToml", "nested-table-array", "(dict \"d\" (dict \"x\" 1 \"y\" (list (dict \"b\" 2) (dict \"a\" 3))))"),
        new("toToml", "non-finite", "(dict \"n\" (float64 \"NaN\") \"p\" (float64 \"+Infinity\") \"m\" (float64 \"-Infinity\"))"),
        new("toToml", "empty", "(dict)"),
        new("toToml", "empty-children", "(dict \"nil\" nil \"empty\" (dict) \"a\" (list))"),
        new("toToml", "integers-and-floats", "(dict \"n\" -12 \"a\" 2.5 \"b\" (float64 \"1\") \"c\" (float64 \"0.00001\") \"d\" (float64 \"1000000\"))"),
        new("toToml", "mixed-array", PipelineInput: "(list 1 \"two\" true (list 3 4))"),
        new("toToml", "quoted-text", "(dict \"quoted key\" \"雪\\nsecond\\tline\" \"less\" \"<>&\")"),
        new("toToml", "direct-now", "now", ValidShape: PlainTimestamp),
        new("toToml", "piped-now", PipelineInput: "now", ValidShape: PlainTimestamp),
        new("toToml", "table-now", PipelineInput: "dict \"generated\" now", ValidShape: TableTimestamp),
        new("toToml", "parenthesized-now", "(dict \"generated\" (now))", ValidShape: TableTimestamp),
        new("toToml", "template-date-nanoseconds",
            "(mustToDate \"2006-01-02T15:04:05Z07:00\" \"2024-02-29T23:58:01.123456789-08:00\")"),
        new("toToml", "offset-date", PipelineInput: "(fromToml `when=1979-05-27T07:32:00.125-07:00`)"),
        new("toToml", "local-date", PipelineInput: "(fromToml \"d=2024-02-29\\nt=07:32:00\\nl=2024-02-29T07:32:00\")"),
        new("toToml", "nil-element", "(dict \"bad\" (list 1 nil))"),
        new("toToml", "root-tables", PipelineInput: "(list (dict \"key\" \"value\"))"),
        new("toToml", "nil", "nil", Error: new("error calling toToml: reflect: call of reflect.Value.Type on zero Value")),
        new("toToml", "nil-pipeline", PipelineInput: ".Values.unset",
            Error: new("error calling toToml: reflect: call of reflect.Value.Type on zero Value")),
        new("toToml", "extra-argument", "1", PipelineInput: "2",
            Error: new("wrong number of args for toToml: want 1 got 2")),

        new("fromYaml", "mapping", "\"{count: 2, name: alpine}\""),
        new("fromYaml", "pipeline", PipelineInput: "\"{items: [red, blue]}\""),

        new("include", "literal-padding", "\"probe.name\" .", Helpers: Padded),
        new("include", "pipeline", "\"probe.name\"", PipelineInput: ".", Helpers: Padded),
        new("include", "outer-markers", "\"probe.name\" .",
            Helpers: "{{- define \"probe.name\" }}  {{ .Release.Name }} \n{{ end -}}"),
        new("include", "inner-markers", "\"probe.name\" .",
            Helpers: "{{ define \"probe.name\" -}}\n  {{ .Release.Name }} \n{{- end }}"),
        new("include", "nonbreaking-spaces", "\"probe.name\" .",
            Helpers: "{{ define \"probe.name\" -}} \u00a0{{ .Release.Name }}\u00a0 {{- end }}"),
        new("include", "generated-padding", "\"probe.name\" .",
            Helpers: "{{- define \"probe.name\" -}}{{ print \"  \" .Release.Name \"  \" }}{{- end -}}"),
        new("include", "indented-branch", "\"probe.name\" .",
            Helpers: "{{- define \"probe.name\" -}}{{- if .Release.Name -}}\n    {{ .Release.Name }}\n{{- end -}}{{- end -}}"),
        new("include", "action-markers", "\"probe.name\" .",
            Helpers: "{{ define \"probe.name\" }}a  {{- print \" inside \" -}} \n    b{{ end }}"),
        new("include", "explicit-trim", "\"probe.name\" .", Helpers: Padded, PipelineOutput: "trim"),
        new("include", "unknown-template", "\"probe.absent\" .",
            Error: new("no template \"probe.absent\"", "probe.yaml: Included template 'probe.absent' was not found.")),

        // A missing object in a client-only render must be {}, not null or a list.
        new("lookup", "offline", ConfigMap + " \"absent\"", ValidShape: EmptyMap),
        new("lookup", "offline-pipeline", ConfigMap, PipelineInput: "\"absent\"", ValidShape: EmptyMap),

        new("required", "present", "\"missing name\" .Release.Name"),
        new("required", "pipeline", "\"missing namespace\"", PipelineInput: ".Release.Namespace"),
        new("required", "missing", "\"missing name\" .Values.unset", Error: new("missing name")),
        new("required", "empty-pipeline", "\"missing name\"", PipelineInput: "\"\"", Error: new("missing name")),

        new("toYaml", "mapping", "(dict \"name\" \"alpine\" \"tier\" \"blue\")"),
        new("toYaml", "pipeline", PipelineInput: "(list \"one\" \"two\")"),

        new("toYamlPretty", "nested-lists",
            "(dict \"ports\" (list 80 8080) \"items\" (list (dict \"name\" \"blue\" \"tags\" (list \"red\" \"green\"))))"),
        new("toYamlPretty", "pipeline", PipelineInput: "(list (list \"a\" \"b\") nil (dict \"k\" nil))"),
        new("toYamlPretty", "numeric-keys", "(dict \"item10\" \"red\" \"item2\" \"blue\" \"item02\" \"gray\")"),
        new("toYamlPretty", "empty-collections", "(dict \"ids\" (list) \"overrides\" (dict))"),
        new("toYamlPretty", "scalars", "(list true 2.5 \"true\" \"001\" \"on\" \"雪\" \"\")"),
        new("toYamlPretty", "empty-string", "\"\""),
        new("toYamlPretty", "newline-only", "\"\\n\""),
        new("toYamlPretty", "null", "nil"),
        new("toYamlPretty", "null-pipeline", PipelineInput: ".Values.missing"),
        new("toYamlPretty", "literal-content", "(dict \"note\" \"note:\\n- line\\nfor: ok\\n\" \"steps\" (list \"a\" \"b\"))"),
        new("toYamlPretty", "trailing-newlines", "\"hello\\nworld\\n\\n\""),
        new("toYamlPretty", "timestamp-map",
            "(dict \"name\" \"blue\" \"meta\" (dict \"created\" (mustToDate \"2006-01-02T15:04:05Z07:00\" \"2024-02-29T23:58:01.123456789-08:00\")))"),
        new("toYamlPretty", "timestamp-pipeline",
            PipelineInput: "(toDate \"2006-01-02T15:04:05Z07:00\" \"2000-01-01T00:00:00.1200Z\")"),
        new("toYamlPretty", "non-finite",
            "(list (float64 \"NaN\") (float64 \"+Infinity\") (float64 \"-Infinity\") \".nan\" \".inf\" \"-.inf\")"),
        new("toYamlPretty", "infinity-pipeline", PipelineInput: "(float64 \"+Infinity\")"),
        // Helm v4.2.2 emits a plain << and integral doubles without a .0 suffix.
        // Compare the strings before any YAML reader can reinterpret those scalars.
        new("toYamlPretty", "merge-key", "(dict \"<<\" \"literal\" \"name\" \"blue\")"),
        new("toYamlPretty", "nested-merge-key", PipelineInput: "(dict \"meta\" (dict \"<<\" \"literal\") \"value\" \"<<\")"),
        new("toYamlPretty", "integral-float", "(float64 \"1\")"),
        new("toYamlPretty", "finite-list", PipelineInput:
            "(list (float64 \"1.00\") (float64 \"-2\") (float64 \"0\") (float64 \"1.2345678901234567\") " +
            "(float64 \"0.0001\") (float64 \"100000\"))"),
        new("toYamlPretty", "scientific-notation",
            "(list (float64 \"0.00001\") (float64 \"1000000\") (float64 \"1.125e+25\"))",
            Difference: new(
                JsonSerializer.Serialize("- 1e-05\n- 1e+06\n- 1.125e+25"),
                JsonSerializer.Serialize("- 1E-05\n- 1000000\n- 1.125E+25"))),
        new("toYamlPretty", "missing-argument", Error: new("wrong number of args for toYamlPretty: want 1 got 0")),
        new("toYamlPretty", "extra-argument", "\"b\"", PipelineInput: "\"a\"",
            Error: new("wrong number of args for toYamlPretty: want 1 got 2")),
        new("toYamlPretty", "argument-error", "(fail \"stop here\")", Error: new("stop here")),

        new("tpl", "release-scope", "`hello {{ .Release.Namespace }}` ."),
        new("tpl", "piped-result", "`name-{{ .Release.Name }}` .", PipelineOutput: "upper"),
        new("tpl", "nested-error", "`{{ required \"nested name\" .Values.unset }}` .", Error: new("nested name")),
    ];

    private static bool EmptyMap(JsonNode? value) => value is JsonObject { Count: 0 };

    // Clocks are sampled in separate processes. Compare the unquoted RFC3339 shape,
    // including the offset and optional fractional seconds, not the two instants.
    private const string Timestamp = @"[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(?:\.[0-9]{1,9})?(?:Z|[+-][0-9]{2}:[0-9]{2})";

    private static bool PlainTimestamp(JsonNode? value)
        => value is JsonValue node && node.TryGetValue<string>(out var text) &&
           Regex.IsMatch(text, @"\A" + Timestamp + @"\z", RegexOptions.NonBacktracking);

    private static bool TableTimestamp(JsonNode? value)
        => value is JsonValue node && node.TryGetValue<string>(out var text) &&
           Regex.IsMatch(text, @"\Agenerated = " + Timestamp + @"\n\z", RegexOptions.NonBacktracking);

    private static bool TomlError(JsonNode? value)
        => value is JsonObject { Count: 1 } map && map["Error"]?.GetValue<string>().StartsWith("toml: ", StringComparison.Ordinal) == true;
}
