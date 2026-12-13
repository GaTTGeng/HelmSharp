using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class SprigFloatRenderingTests
{
    [Theory]
    [InlineData("add1f -1.25", "-0.25")]
    [InlineData("\"0.125\" | add1f", "1.125")]
    [InlineData("addf", "0")]
    [InlineData("kindOf addf", "float64")]
    [InlineData("addf 0.1 0.2", "0.3")]
    [InlineData("addf 1e300 0.1 -1e300", "0.1")]
    [InlineData("addf nil true false (list 1) \"bad\" \"2.5\"", "3.5")]
    [InlineData("addf 010 \"010\" 0x10", "34")]
    [InlineData("010 | addf 1", "9")]
    [InlineData("addf (010) (1.25 | subf 5)", "11.75")]
    [InlineData("addf \"0x1.000000000001p-1075\"", "5e-324")]
    [InlineData("addf \"0x1p-1075\"", "0")]
    [InlineData("addf \"0x1p+1024\"", "0")]
    [InlineData("maxf 1 \"+Inf\" | toString", "+Inf")]
    [InlineData("0x1.8p1 | addf 2", "5")]
    [InlineData("addf \"0x1.fp3\" \"-0X_8p-1\" \"1_0.5_0\"", "22")]
    [InlineData("addf \" 2\" \"2 \" \"2_\" \"1__2\" \"1e309\" \"0x10\"", "0")]
    [InlineData("subf 10.1 3.1 1.2", "5.8")]
    [InlineData("1.25 | subf 10 2", "6.75")]
    [InlineData("-1.125 | subf", "-1.125")]
    [InlineData("mulf -0.1 0.1 3", "-0.03")]
    [InlineData("0.25 | mulf 2.1 -2", "-1.05")]
    [InlineData("mulf 1e-25 1e-15", "1e-40")]
    [InlineData("mulf 1e200 1e200", "+Inf")]
    [InlineData("divf 1 3 2", "0.1666666666666667")]
    [InlineData("divf -1 2e16", "-1e-16")]
    [InlineData("divf 1 2e16", "1e-16")]
    [InlineData("1.5 | divf 36 2", "12")]
    [InlineData("1.25 | divf", "1.25")]
    [InlineData("maxf -2.5 -1.125 -3", "-1.125")]
    [InlineData(".Values.missing | maxf -1.25", "0")]
    [InlineData("maxf \"NaN\" \"+Inf\"", "+Inf")]
    [InlineData("minf \"bad\" 1.25", "0")]
    [InlineData("\"-2.3\" | minf -2.15", "-2.3")]
    [InlineData("minf 0 \"-0\"", "-0")]
    [InlineData("minf \"NaN\" 1", "NaN")]
    [InlineData("minf \"NaN\" \"-Infinity\"", "-Inf")]
    [InlineData("addf 0.1 0.2 | mulf 10 | subf 5 | divf 1", "0.5")]
    public void Render_CoercesOperandsAndAppendsThePipelineValue(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    [Theory]
    [InlineData("addf 1e6", "1e+06")]
    [InlineData("addf 10000000000.01 | print", "1.000000000001e+10")]
    [InlineData("addf -1e-5 | quote", "\"-1e-05\"")]
    [InlineData("addf 1e-4 | toString", "0.0001")]
    [InlineData("addf 1e6 | kindOf", "float64")]
    [InlineData("addf 1e6 | toJson", "1000000")]
    [InlineData("addf 1e6 | int64", "1000000")]
    [InlineData("list (addf 1e6) | first", "1e+06")]
    [InlineData("print (addf 1e6) (float64 \"1000000\")", "1e+06 1000000")]
    [InlineData("1 | sub 9", "-8")]
    [InlineData("div 5 0", "0")]
    public void Render_KeepsTheResultNumericWithoutChangingLegacyFormatting(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    [Theory]
    [InlineData("add1f", "wrong number of args for add1f: want 1 got 0")]
    [InlineData("2 | add1f 1", "wrong number of args for add1f: want 1 got 2")]
    [InlineData("subf", "wrong number of args for subf: want at least 1 got 0")]
    [InlineData("mulf", "wrong number of args for mulf: want at least 1 got 0")]
    [InlineData("divf", "wrong number of args for divf: want at least 1 got 0")]
    [InlineData("maxf", "wrong number of args for maxf: want at least 1 got 0")]
    [InlineData("minf", "wrong number of args for minf: want at least 1 got 0")]
    [InlineData("divf 1 0", "decimal division by 0")]
    [InlineData("divf 2 \"wrong\"", "decimal division by 0")]
    [InlineData(".Values.missing | divf 1", "decimal division by 0")]
    [InlineData("divf 1 0 (fail \"stop here\")", "stop here")]
    [InlineData("addf \"NaN\"", "Cannot create a Decimal from NaN")]
    [InlineData("addf 9223372036854775808", "overflows int")]
    [InlineData("addf 09", "invalid integer literal")]
    [InlineData("addf 1e400", "invalid floating-point literal")]
    [InlineData("nil | addf", "nil is not a command")]
    public void Render_RejectsInvalidCalls(string expression, string expected)
        => Assert.Contains(expected, Assert.Throws<InvalidOperationException>(() => Render(expression)).Message);

    private static string Render(string expression)
    {
        var chart = new HelmChart
        {
            Name = "fractions", Version = "1.0.0",
            Templates = { ["templates/probe.yaml"] = "observed: {{ " + expression + " }}" }
        };
        var output = new HelmTemplateRenderer(chart, "probe", "default", new Dictionary<string, object?>()).Render();
        var line = Assert.Single(output.Split('\n'), item => item.StartsWith("observed: ", StringComparison.Ordinal));
        return line["observed: ".Length..].TrimEnd('\r');
    }
}
