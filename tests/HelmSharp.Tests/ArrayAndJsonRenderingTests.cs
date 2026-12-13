using System.Text.Json;
using System.Text.Json.Nodes;
using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class ArrayAndJsonRenderingTests
{
    [Theory]
    [InlineData("fromJsonArray \"null\"", "null")]
    [InlineData("\"null\" | fromYamlArray", "[]")]
    [InlineData("fromJsonArray \"[]\"", "[]")]
    [InlineData("fromYamlArray \"- blue\\n- 3\\n- null\\n- [+0644, -010, -0x10]\"", "[\"blue\",3,null,[420,-8,-16]]")]
    [InlineData("mustFromJson \"true\"", "true")]
    [InlineData("\"[1,2]\" | mustFromJson | last", "2")]
    [InlineData("mustFromJson \"null\"", "null")]
    [InlineData("fromJsonArray \"[\" | first", "\"unexpected end of JSON input\"")]
    [InlineData("\"[bad\" | fromYamlArray | first", "\"error converting YAML to JSON: yaml: line 1: did not find expected ',' or ']'\"")]
    public void Decode_ExposesTypedValuesAndTolerantDiagnosticLists(string expression, string expected)
        => Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(Render(expression + " | toJson"))));

    [Theory]
    [InlineData("fromJsonArray \"[1,true,null]\"", "[1 true <nil>]")]
    [InlineData("\"[a, b]\" | fromYamlArray", "[a b]")]
    [InlineData("mustFromJson \"[1,2]\"", "[1 2]")]
    [InlineData("mustToRawJson (dict \"b\" \"<雪&>\" \"a\" nil)", "{\"a\":null,\"b\":\"<雪&>\"}")]
    [InlineData("(dict \"b\" \"<雪&>\" \"a\" nil) | mustToPrettyJson", "{\n  \"a\": null,\n  \"b\": \"\\u003c雪\\u0026\\u003e\"\n}")]
    [InlineData("mustToPrettyJson .Values.missing", "null")]
    [InlineData(".Values.missing | mustToRawJson", "null")]
    public void Render_PreservesStringResults(string expression, string expected)
        => Assert.Equal(expected, JsonSerializer.Deserialize<string>(Render(expression + " | toString | toJson")));

    [Theory]
    [InlineData("mustFromJson \"[\"", "error calling mustFromJson")]
    [InlineData("(float64 \"NaN\") | mustToPrettyJson", "json: unsupported value: NaN")]
    [InlineData("mustToRawJson (float64 \"-Infinity\")", "json: unsupported value: -Inf")]
    [InlineData("fromYamlArray (fail \"stop here\")", "stop here")]
    [InlineData("fromJsonArray", "wrong number of args for fromJsonArray: want 1 got 0")]
    [InlineData(".Values.missing | mustToRawJson 1", "wrong number of args for mustToRawJson: want 1 got 2")]
    public void Render_StrictOrInvocationErrorsFailTheTemplate(string expression, string expected)
        => Assert.Contains(expected, Assert.Throws<InvalidOperationException>(() => Render(expression)).Message);

    [Theory]
    [InlineData("deepEqual (fromJsonArray \"[]\") (list)", "true")]
    [InlineData("deepEqual (list) (fromYamlArray \"[]\")", "true")]
    [InlineData("deepEqual (mustFromJson \"{}\") (dict)", "true")]
    [InlineData("deepEqual (mustFromJson `[{\"item\":[]}]`) (list (dict \"item\" (list)))", "true")]
    [InlineData("deepEqual (fromJsonArray \"null\") (list)", "false")]
    [InlineData("deepEqual (fromJsonArray \"null\") (deepCopy (fromJsonArray \"null\"))", "true")]
    [InlineData("deepEqual (dict \"key\" true) (mustFromJson `{\"Key\":true}`)", "false")]
    [InlineData("deepEqual (mustFromJson `{\"Key\":true}`) (dict \"key\" true)", "false")]
    [InlineData("deepEqual (fromJsonArray \"[1]\") (list 1)", "false")]
    [InlineData("deepEqual (fromJsonArray \"[1]\") (list (float64 \"1\"))", "true")]
    public void DeepEqual_UsesDecodedCollectionShapeWithoutCoercingScalars(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    [Theory]
    [InlineData("deepCopy")]
    [InlineData("mustDeepCopy")]
    public void Copy_PreservesDecodedKeysNullSliceAndNativeFormatting(string function)
    {
        var source = "fromJsonArray `[{\"a\":1,\"A\":2}]` | " + function;
        Assert.Equal("[{\"A\":2,\"a\":1}]", Render(source + " | mustToRawJson"));
        Assert.Equal("[map[A:2 a:1]]", Render(source + " | toString"));
        Assert.Equal("null", Render("fromJsonArray \"null\" | " + function + " | toJson"));
        // Existing template dictionaries still use case-insensitive lookup.
        Assert.Equal("blue", Render("get (" + function + " (dict \"Name\" \"blue\")) \"name\""));
    }

    private static string Render(string expression)
    {
        var chart = new HelmChart
        {
            Name = "serialization", Version = "1.0.0",
            Templates = { ["templates/probe.yaml"] = "observed: {{ " + expression + " }}" }
        };
        var output = new HelmTemplateRenderer(chart, "probe", "default", new Dictionary<string, object?>()).Render();
        var line = Assert.Single(output.Split('\n'), item => item.StartsWith("observed: ", StringComparison.Ordinal));
        return line["observed: ".Length..];
    }
}
