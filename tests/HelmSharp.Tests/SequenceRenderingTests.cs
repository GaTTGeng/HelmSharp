using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class SequenceRenderingTests
{
    [Theory]
    [InlineData("seq", "")]
    [InlineData("seq 1 2 3 4", "")]
    [InlineData("seq 3", "1 2 3")]
    [InlineData("0 | seq", "1 0")]
    [InlineData("seq -2", "1 0 -1 -2")]
    [InlineData("seq 3 -1", "3 2 1 0 -1")]
    [InlineData("5 | seq -2 3", "-2 1 4")]
    [InlineData("seq 6 -2 0", "6 4 2 0")]
    [InlineData("seq 2 -1 2", "")]
    [InlineData("seq 2 2", "2")]
    [InlineData("seq 2 0 2", "")]
    [InlineData("seq 1 -1 2", "")]
    [InlineData("seq 2 1 1", "")]
    [InlineData("seq 010 012", "8 9 10")]
    [InlineData("0x4 | seq 2", "2 3 4")]
    [InlineData("seq 2.0 4e0", "2 3 4")]
    [InlineData("seq 9007199254740992 9007199254740994", "9007199254740992 9007199254740993 9007199254740994")]
    [InlineData("seq (int \"4294967296\") 4294967298", "4294967296 4294967297 4294967298")]
    [InlineData("seq 4 | kindOf", "string")]
    [InlineData("kindOf seq", "string")]
    public void Render_UsesSpaceSeparatedInclusiveIntegers(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    [Theory]
    [InlineData("toStrings (list 1 true nil \"雪\" 2.5 false)", "[1 true 雪 2.5 false]")]
    [InlineData("toStrings \"one two\" | len", "1")]
    [InlineData("toStrings (list 1 nil \"\" false) | join \"/\"", "1//false")]
    [InlineData("toStrings (list (list 1 nil) (dict \"z\" 2 \"a\" false)) | join \"/\"", "[1 <nil>]/map[a:false z:2]")]
    [InlineData("toStrings (list 1000000 1e6 1.2e6 1e-5) | join \",\"", "1000000,1e+06,1.2e+06,1e-05")]
    [InlineData("list nil | toStrings | toJson", "[]")]
    [InlineData("toStrings .Values.missing | toJson", "[]")]
    [InlineData(".Values.missing | toStrings | toJson", "[]")]
    [InlineData("toStrings (until 3) | first | kindOf", "string")]
    [InlineData("toStrings (list 1 2) | kindOf", "slice")]
    [InlineData("toStrings (list 1 2) | toStrings | last", "2")]
    [InlineData("toStrings (seq 3) | first", "1 2 3")]
    [InlineData("toStrings list | toJson", "[]")]
    [InlineData("toStrings seq | len", "1")]
    [InlineData("0xA | toStrings | first", "10")]
    public void Render_ConvertsElementsRatherThanFlatteningOrSplitting(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    [Fact]
    public void Render_PreservesWideIntCastsButNotInt64Results()
    {
        const string setup = "$n := int \"4294967296\"";
        Assert.Equal("4294967296 4294967297 4294967298", Render("seq $n 4294967298", setup: setup));
        Assert.Equal("4294967296", Render("int \"4294967296\" | seq 4294967296"));
        Assert.Equal("4294967297 4294967296", Render("$n | seq 4294967297", setup: setup));

        string[] invalid = ["seq (int64 $n) 4294967298", "int64 $n | seq 4294967296", "seq $n (int64 \"4294967296\")"];
        foreach (var rejected in invalid)
            Assert.Contains("wrong type for value; expected int",
                Assert.Throws<InvalidOperationException>(() => Render(rejected, setup: setup)).Message);
    }

    [Fact]
    public void Render_ConvertsTypedArraysAndListsWithoutMutatingCallerValues()
    {
        object?[] mixed = [null, false, 42, "x"];
        Assert.Equal("false/42/x", Render(".Values.input | toStrings | join \"/\"", mixed));
        Assert.Equal(new object?[] { null, false, 42, "x" }, mixed);
        Assert.Equal("[1 -2]", Render("toStrings .Values.input", new[] { 1, -2 }));
        Assert.Equal("[a b]", Render("toStrings .Values.input", new List<string> { "a", "b" }));
        Assert.Equal("[65 66]", Render("toStrings .Values.input", new byte[] { 65, 66 }));
        Assert.Equal("[map[a:1 b:2]]", Render("toStrings .Values.input",
            new Dictionary<string, int> { ["b"] = 2, ["a"] = 1 }));
    }

    [Fact]
    public void Render_BoundsNestedDisplay()
    {
        object input = "leaf";
        for (var i = 0; i < 67; i++) input = new[] { input };
        Assert.Contains("nesting limit",
            Assert.Throws<InvalidOperationException>(() => Render("toStrings .Values.input", input)).Message);
    }

    [Theory]
    [InlineData("seq \"3\"", "expected integer; found \"3\"")]
    [InlineData("seq 3.5", "expected integer; found 3.5")]
    [InlineData("seq (3.0)", "wrong type for value; expected int")]
    [InlineData("seq 1 (int64 2) 3", "wrong type for value; expected int")]
    [InlineData("seq 1 2 3 (fail \"stop\")", "stop")]
    [InlineData("seq nil", "cannot assign nil to int")]
    [InlineData(".Values.missing | seq", "invalid value; expected int")]
    [InlineData("toStrings", "wrong number of args for toStrings: want 1 got 0")]
    [InlineData(".Values.missing | toStrings 3", "wrong number of args for toStrings: want 1 got 2")]
    [InlineData("nil | toStrings", "nil is not a command")]
    public void Render_RejectsInvalidArguments(string expression, string error)
        => Assert.Contains(error, Assert.Throws<InvalidOperationException>(() => Render(expression)).Message);

    [Fact]
    public void Render_RejectsOutOfBudgetCountsBeforeExpansion()
    {
        Assert.Contains("seq exceeds the 100000 element limit", Assert.Throws<InvalidOperationException>(() => Render("seq 100001")).Message);
        Assert.Contains("seq exceeds the 100000 element limit", Assert.Throws<InvalidOperationException>(() => Render("seq 0 -1 -100000")).Message);
    }

    private static string Render(string expression, object? input = null, string? setup = null)
    {
        var prefix = setup is null ? "" : "{{ " + setup + " }}";
        var chart = new HelmChart
        {
            Name = "sequences", Version = "1.0.0",
            Templates = { ["templates/probe.yaml"] = prefix + "observed: <{{ " + expression + " }}>" }
        };
        var values = new Dictionary<string, object?> { ["input"] = input };
        var output = new HelmTemplateRenderer(chart, "probe", "default", values).Render();
        var line = Assert.Single(output.Split('\n'), item => item.StartsWith("observed: <", StringComparison.Ordinal));
        return line.TrimEnd('\r')["observed: <".Length..^1];
    }
}
