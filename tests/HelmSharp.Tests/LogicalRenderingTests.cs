using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class LogicalRenderingTests
{
    [Theory]
    [InlineData("all", "true")]
    [InlineData("any", "false")]
    [InlineData("all true nil", "false")]
    [InlineData("all true false", "false")]
    [InlineData("all -2 0", "false")]
    [InlineData("all 0.0", "false")]
    [InlineData("all \"\"", "false")]
    [InlineData("all \"false\" \"0\" \"  \"", "true")]
    [InlineData("all true (list) (dict)", "false")]
    [InlineData("all list", "false")]
    [InlineData("all (list false) (dict \"key\" nil)", "true")]
    [InlineData("all (toDate \"2006\" \"bad\")", "true")]
    [InlineData("all .Files", "false")]
    [InlineData("all (.Files.Glob \"nothing/*\")", "false")]
    [InlineData("all true (any false 1)", "true")]
    [InlineData("all true | kindOf", "bool")]
    [InlineData("any nil false 0 \"\" (list) (dict)", "false")]
    [InlineData("any (fromJsonArray \"null\")", "false")]
    [InlineData("any (fromJsonArray \"[null]\")", "true")]
    [InlineData("any (dict \"key\" false)", "true")]
    [InlineData("any false -1", "true")]
    [InlineData("any tuple", "false")]
    [InlineData("any (int \"0\") (float64 \"0\") (addf)", "false")]
    [InlineData("any 0b0 0_0", "false")]
    [InlineData("any all", "true")]
    [InlineData("not any", "true")]
    [InlineData("false | all true", "false")]
    [InlineData(".Values.absent | all", "false")]
    [InlineData(".Values.absent | all true", "false")]
    [InlineData(".Values.absent | any false", "false")]
    [InlineData("0x0 | all", "false")]
    [InlineData("\" \" | any false", "true")]
    [InlineData("list false | any", "true")]
    [InlineData("dict | any", "false")]
    [InlineData("empty \"false\"", "true")]
    [InlineData("and true \"false\"", "false")]
    [InlineData("or false \" \"", "false")]
    public void Render_UsesSprigEmptinessOnlyForTheNewHelpers(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    [Fact]
    public void Render_TestsTheLengthOfTypedCollectionsNotTheirElements()
    {
        var values = new Dictionary<string, object?>
        {
            ["bytes"] = Array.Empty<byte>(), ["numbers"] = new List<int>(),
            ["zero"] = new[] { 0 }, ["map"] = new Dictionary<int, bool> { [0] = false },
            ["decimalZero"] = 0m, ["unsignedZero"] = (uint)0
        };
        Assert.Equal("false", Render("any .Values.bytes .Values.numbers .Values.decimalZero .Values.unsignedZero", values));
        Assert.Equal("true", Render("all .Values.zero .Values.map", values));
    }

    [Theory]
    [InlineData("all false (fail \"late error\")", "late error")]
    [InlineData("false | any true (fail \"late error\")", "late error")]
    [InlineData("nil | all true", "nil is not a command")]
    [InlineData("nil | any false", "nil is not a command")]
    [InlineData("any (nil)", "nil is not a command")]
    [InlineData("all 9223372036854775808", "overflows int")]
    public void Render_DoesNotShortCircuitOperandErrors(string expression, string message)
        => Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => Render(expression)).Message);

    [Fact]
    public void Render_CountsFileMapEntriesEvenWhenTheirContentsAreEmpty()
    {
        var chart = new HelmChart
        {
            Name = "logic", Version = "1.0.0",
            Files = { ["docs/example.txt"] = Array.Empty<byte>() },
            Templates = { ["templates/logic.yaml"] = "observed: {{ all .Files (.Files.Glob \"docs/*\") }}" }
        };
        Assert.Contains("observed: true", new HelmTemplateRenderer(chart, "probe", "default", new()).Render());
    }

    [Fact]
    public void Render_UnsupportedNestedCallKeepsItsNameAndPath()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render("any true (hello)"));
        Assert.Contains("logic.yaml", error.Message);
        Assert.Contains("Helm template function 'hello' is not supported by the managed renderer.", error.Message);
    }

    private static string Render(string expression, Dictionary<string, object?>? values = null)
    {
        var chart = new HelmChart
        {
            Name = "logic", Version = "1.0.0",
            Templates = { ["templates/logic.yaml"] = "observed: {{ " + expression + " }}" }
        };
        var output = new HelmTemplateRenderer(chart, "probe", "default", values ?? new()).Render();
        var line = Assert.Single(output.Split('\n'), item => item.StartsWith("observed: ", StringComparison.Ordinal));
        return line["observed: ".Length..].TrimEnd('\r');
    }
}
