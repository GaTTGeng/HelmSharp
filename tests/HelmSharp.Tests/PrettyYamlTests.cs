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
    [InlineData("toYamlPretty (dict \"<<\" \"literal\" \"name\" \"blue\")", "<<: literal\nname: blue")]
    [InlineData("(dict \"meta\" (dict \"<<\" \"literal\") \"value\" \"<<\") | toYamlPretty", "meta:\n  <<: literal\nvalue: <<")]
    [InlineData("toYamlPretty (float64 \"1\")", "1")]
    [InlineData("(list (float64 \"1.00\") (float64 \"-2\") (float64 \"0\") (float64 \"1.2345678901234567\")) | toYamlPretty",
        "- 1\n- -2\n- 0\n- 1.2345678901234567")]
    [InlineData("toYamlPretty .Values.missing", "null")]
    [InlineData(".Values.missing | toYamlPretty", "null")]
    [InlineData("toYamlPretty \"\"", "\"\"")]
    [InlineData("toYamlPretty \"tail  \"", "'tail  '")]
    [InlineData("toYamlPretty \"hello\\nworld\\n\\n\"", "|+\n  hello\n  world\n")]
    public void Render_PreservesExactScalarAndSequenceLayout(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    [Fact]
    public void Render_NativeTimestampsKeepTheirOffsetAndSiblingFields()
    {
        var instant = new DateTimeOffset(2024, 2, 29, 23, 58, 1, TimeSpan.FromHours(-8));
        var input = new Dictionary<string, object?>
        {
            ["name"] = "blue",
            ["meta"] = new Dictionary<string, object?> { ["created"] = instant.AddMilliseconds(120) }
        };
        Assert.Equal("meta:\n  created: 2024-02-29T23:58:01.12-08:00\nname: blue",
            Render("toYamlPretty .Values.input", input));
        Assert.Equal("2024-03-01T07:58:01Z", Render(".Values.input | toYamlPretty", instant.ToUniversalTime()));
        Assert.Matches(@"^created: \d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d{1,7})?Z\nname: blue$",
            Render("toYamlPretty (dict \"created\" (now) \"name\" \"blue\")"));
    }

    [Fact]
    public void Render_NonFiniteNumbersRemainNumbersAndLookalikeStringsStayQuoted()
    {
        object[] input = [float.NaN, float.PositiveInfinity, float.NegativeInfinity,
            double.NaN, double.PositiveInfinity, double.NegativeInfinity, ".nan", ".inf", "-.inf"];
        Assert.Equal("- .nan\n- .inf\n- -.inf\n- .nan\n- .inf\n- -.inf\n- \".nan\"\n- \".inf\"\n- \"-.inf\"",
            Render(".Values.input | toYamlPretty", input));
    }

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
