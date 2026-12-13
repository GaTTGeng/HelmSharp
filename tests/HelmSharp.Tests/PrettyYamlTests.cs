using System.Text.Json;
using HelmSharp.Chart;
using HelmSharp.Engine;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace HelmSharp.Tests;

public class PrettyYamlTests
{
    [Theory]
    [InlineData("toYamlPretty (dict \"tags\" (list \"a\" \"b\"))", "tags:\n  - a\n  - b")]
    [InlineData("(dict \"tags\" (list \"a\" \"b\")) | toYamlPretty", "tags:\n  - a\n  - b")]
    [InlineData("toYaml (dict \"tags\" (list \"a\" \"b\"))", "tags:\n- a\n- b")]
    [InlineData("(dict \"tags\" (list \"a\" \"b\")) | toYaml", "tags:\n- a\n- b")]
    [InlineData("toYamlPretty (list (list 1 2) nil (dict \"k\" nil))", "- - 1\n  - 2\n- null\n- k: null")]
    [InlineData("toYamlPretty (dict \"ids\" (list) \"labels\" (dict))", "ids: []\nlabels: {}")]
    [InlineData("toYamlPretty (list true 2.5 \"true\" \"001\" \"on\" \"雪\")", "- true\n- 2.5\n- \"true\"\n- \"001\"\n- \"on\"\n- 雪")]
    [InlineData("toYamlPretty .Values.missing", "null")]
    [InlineData(".Values.missing | toYamlPretty", "null")]
    [InlineData("toYamlPretty \"\"", "\"\"")]
    [InlineData("toYamlPretty \"tail  \"", "'tail  '")]
    [InlineData("toYamlPretty \"hello\\nworld\\n\\n\"", "|+\n  hello\n  world\n")]
    public void Render_PreservesExactScalarAndSequenceLayout(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    [Fact]
    public void Render_DoesNotReindentBlockScalarContent()
    {
        var value = new Dictionary<string, object?>
        {
            ["steps"] = new[] { "a", "b" },
            ["note"] = "note:\n- line\nfor: ok\n",
        };
        Assert.Equal("note: |\n  note:\n  - line\n  for: ok\nsteps:\n  - a\n  - b",
            Render("toYamlPretty .Values.input", value));
    }

    [Fact]
    public void Render_DiscardsPartialOutputOnEncodingFailure()
    {
        var bad = new Unencodable();
        var input = new object[] { "already emitted", bad };
        Assert.Equal("", Render(".Values.input | toYamlPretty", input));
        Assert.True(bad.Attempted);
    }

    [Theory]
    [InlineData("toYamlPretty", "wrong number of args for toYamlPretty: want 1 got 0")]
    [InlineData(".Values.missing | toYamlPretty 1", "wrong number of args for toYamlPretty: want 1 got 2")]
    [InlineData("toYamlPretty (fail \"stop here\")", "stop here")]
    public void Render_DoesNotSwallowTemplateErrors(string expression, string message)
        => Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => Render(expression)).Message);

    // Observe a JSON string inside the manifest so the renderer cannot trim our test value.
    private static string Render(string expression, object? input = null)
    {
        var chart = new HelmChart
        {
            Name = "pretty", Version = "1.0.0",
            Templates = { ["templates/check.yaml"] = "observed: {{ " + expression + " | toJson }}" }
        };
        var values = new Dictionary<string, object?> { ["input"] = input };
        var output = new HelmTemplateRenderer(chart, "probe", "default", values).Render();
        var line = Assert.Single(output.Split('\n'), item => item.StartsWith("observed: ", StringComparison.Ordinal));
        return JsonSerializer.Deserialize<string>(line["observed: ".Length..])!;
    }

    private sealed class Unencodable : IYamlConvertible
    {
        public bool Attempted { get; private set; }

        public void Write(IEmitter emitter, ObjectSerializer nestedObjectSerializer)
        {
            Attempted = true;
            throw new YamlException("Simulated encoding failure.");
        }

        public void Read(IParser parser, Type expectedType, ObjectDeserializer nestedObjectDeserializer) =>
            throw new NotSupportedException();
    }
}
