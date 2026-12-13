using System.Text.Json.Nodes;

namespace HelmSharp.Tests;

internal static class HelmHelperCases
{
    private const string Padded = "{{ define \"probe.name\" }}\n\t {{ .Release.Name }}  \n{{ end }}";
    private const string ConfigMap = "\"v1\" \"ConfigMap\" \"default\"";

    public static readonly FunctionCase[] All =
    [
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
        new("toYamlPretty", "missing-argument", Error: new("wrong number of args for toYamlPretty: want 1 got 0")),
        new("toYamlPretty", "extra-argument", "\"b\"", PipelineInput: "\"a\"",
            Error: new("wrong number of args for toYamlPretty: want 1 got 2")),
        new("toYamlPretty", "argument-error", "(fail \"stop here\")", Error: new("stop here")),

        new("tpl", "release-scope", "`hello {{ .Release.Namespace }}` ."),
        new("tpl", "piped-result", "`name-{{ .Release.Name }}` .", PipelineOutput: "upper"),
        new("tpl", "nested-error", "`{{ required \"nested name\" .Values.unset }}` .", Error: new("nested name")),
    ];

    private static bool EmptyMap(JsonNode? value) => value is JsonObject { Count: 0 };
}
