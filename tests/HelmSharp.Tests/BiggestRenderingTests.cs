using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class BiggestRenderingTests
{
    [Theory]
    [InlineData("biggest -9 -31 -8", "-8")]
    [InlineData("biggest -9223372036854775808", "-9223372036854775808")]
    [InlineData("biggest 9007199254740993 9007199254740992", "9007199254740993")]
    [InlineData("biggest \"9223372036854775807\" 2", "9223372036854775807")]
    [InlineData("biggest \"9223372036854775808\" -5", "0")]
    [InlineData("\"-9223372036854775809\" | biggest -4", "0")]
    [InlineData("\"0xff\" | biggest 012 -2", "255")]
    [InlineData("010 | biggest 1", "8")]
    [InlineData("biggest -3.7 -2.6", "-2")]
    [InlineData("biggest 1e30", "-9223372036854775808")]
    [InlineData("biggest nil -4", "0")]
    [InlineData("biggest true false", "1")]
    [InlineData("biggest \"2.8\" -3", "0")]
    [InlineData("biggest (list 8 9) -1", "0")]
    [InlineData("10 | biggest", "10")]
    [InlineData("\"\" | biggest", "0")]
    [InlineData(".Values.missing | biggest", "0")]
    [InlineData(".Values.missing | biggest -1", "0")]
    [InlineData("biggest 1 2 | kindOf", "int64")]
    public void Render_UsesSignedIntegerOperands(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    [Fact]
    public void Render_AgreesWithMaxOnSmallIntegersButPreservesLegacyMaxForFractions()
    {
        Assert.Equal(Render("max 2 -4 7"), Render("biggest 2 -4 7"));
        Assert.Equal("2", Render("biggest 2.9 1"));
        Assert.Equal("2.9", Render("max 2.9 1"));
    }

    [Theory]
    [InlineData("biggest", "wrong number of args for biggest: want at least 1 got 0")]
    [InlineData("nil | biggest", "nil is not a command")]
    [InlineData("biggest 09 2", "invalid octal literal: 09")]
    [InlineData("biggest 9223372036854775808", "9223372036854775808 overflows int")]
    [InlineData("-9223372036854775809 | biggest", "-9223372036854775809 overflows int")]
    [InlineData("biggest 3 (fail \"stop here\")", "stop here")]
    public void Render_RejectsInvalidCalls(string expression, string expected)
        => Assert.Contains(expected, Assert.Throws<InvalidOperationException>(() => Render(expression)).Message);

    [Theory]
    [InlineData("seq")]
    [InlineData("toStrings")]
    public void Render_UnsupportedNeighborsStillIdentifyTheTemplate(string name)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render(name + " 1"));
        Assert.Contains("probe.yaml", error.Message);
        Assert.Contains($"Helm template function '{name}' is not supported by the managed renderer.", error.Message);
    }

    private static string Render(string expression)
    {
        var chart = new HelmChart
        {
            Name = "maximum", Version = "1.0.0",
            Templates = { ["templates/probe.yaml"] = "observed: {{ " + expression + " }}" }
        };
        var output = new HelmTemplateRenderer(chart, "probe", "default", new Dictionary<string, object?>()).Render();
        var line = Assert.Single(output.Split('\n'), item => item.StartsWith("observed: ", StringComparison.Ordinal));
        return line["observed: ".Length..].TrimEnd('\r');
    }
}
