using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class StrictRegexRenderingTests
{
    [Theory]
    [InlineData("regexQuoteMeta \"a.# [b]\"", "a\\.# \\[b\\]")]
    [InlineData("\"v12\" | mustRegexFind \"[0-9]+\"", "12")]
    [InlineData("mustRegexMatch \"[a-z]\" \"123\"", "false")]
    [InlineData("1 | mustRegexFindAll \"[a-z]\" \"abc\" | toJson", "[\"a\"]")]
    [InlineData("mustRegexFindAll \"x\" \"abc\" -1 | toJson", "null")]
    [InlineData("mustRegexFindAll \"x\" \"abc\" -1 | kindOf", "slice")]
    [InlineData("mustRegexSplit \"(,)\" \"a,b,c\" 2 | toJson", "[\"a\",\"b,c\"]")]
    [InlineData("mustRegexSplit \",\" \"a,b,c\" 0 | len", "0")]
    [InlineData("\"$tag:$1:$2:$$\" | mustRegexReplaceAll \"(?P<tag>[a-z]+)([0-9]+)\" \"v12\"", "v:v:12:$")]
    [InlineData("\"$1\" | mustRegexReplaceAllLiteral \"([a-z]+)\" \"blue\"", "$1")]
    public void Render_DispatchesStrictHelpers(string expression, string expected) =>
        Assert.Equal(expected, Render(expression));

    [Theory]
    [InlineData("mustRegexFind", "\"[\" \"test\"")]
    [InlineData("mustRegexFindAll", "\"[\" \"test\" 0")]
    [InlineData("mustRegexMatch", "\"[\" \"test\"")]
    [InlineData("mustRegexReplaceAll", "\"[\" \"test\" \"x\"")]
    [InlineData("mustRegexSplit", "\"[\" \"test\" 1")]
    public void Render_ReportsPatternErrorsEvenWhenNoMatchesAreNeeded(string function, string arguments)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render($"{function} {arguments}"));
        Assert.Contains($"error calling {function}: error parsing regexp: missing closing ]", error.Message);
    }

    [Fact]
    public void Render_UnknownNamesKeepTheTemplatePath()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render("mustRegexUnknown \"x\""));
        Assert.Contains("probe.yaml", error.Message);
        Assert.Contains("Helm template function 'mustRegexUnknown' is not supported", error.Message);
    }

    private static string Render(string expression)
    {
        var chart = new HelmChart
        {
            Name = "regex-probe", Version = "1.0.0",
            Templates = { ["templates/probe.yaml"] = "observed: {{ " + expression + " }}" }
        };
        var output = new HelmTemplateRenderer(chart, "probe", "default", new Dictionary<string, object?>()).Render();
        var line = Assert.Single(output.Split('\n'), item => item.StartsWith("observed: ", StringComparison.Ordinal));
        return line["observed: ".Length..].TrimEnd('\r');
    }
}
