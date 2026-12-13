using System.Globalization;
using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class SprigIntegerRenderingTests
{
    [Theory]
    [InlineData("+42", 42L)]
    [InlineData("-010", -8L)]
    [InlineData("0_77", 63L)]
    [InlineData("0o10", 8L)]
    [InlineData("+0O10", 8L)]
    [InlineData("0xff", 255L)]
    [InlineData("0X_Ff", 255L)]
    [InlineData("0b_10_10", 10L)]
    [InlineData("-0B11", -3L)]
    [InlineData("010.00", 8L)]
    [InlineData("4294967296", 4294967296L)]
    [InlineData("9_223_372_036_854_775_807", long.MaxValue)]
    [InlineData("-0x8000000000000000", long.MinValue)]
    [InlineData("9223372036854775808", 0L)]
    [InlineData("-9223372036854775809", 0L)]
    [InlineData("0xffffffffffffffff", 0L)]
    [InlineData("0x10000000000000000", 0L)]
    [InlineData("", 0L)]
    [InlineData("-", 0L)]
    [InlineData("0x", 0L)]
    [InlineData("08", 0L)]
    [InlineData("0b2", 0L)]
    [InlineData("_2", 0L)]
    [InlineData("1__0", 0L)]
    [InlineData("1_", 0L)]
    [InlineData(" 4", 0L)]
    [InlineData("4\t", 0L)]
    [InlineData("2.8", 0L)]
    [InlineData("2.", 0L)]
    [InlineData("2.0.", 2L)] // cast v1.7.0 scans past trailing dots before trimming the zero suffix.
    [InlineData("1e2", 0L)]
    [InlineData("１２", 0L)]
    public void IntegerConversion_UsesTheStringValueWithoutTrimming(string input, long expected)
    {
        var number = expected.ToString(CultureInfo.InvariantCulture);
        Assert.Equal(number, Render("int .Values.input", input));
        Assert.Equal(number, Render(".Values.input | int64", input));
        Assert.Equal(unchecked(expected + 1).ToString(CultureInfo.InvariantCulture),
            Render(".Values.input | add1", input));
    }

    [Theory]
    [InlineData("add \"0xff\" \"010\"", "263")]
    [InlineData("sub \"0x10\" \"010\"", "8")]
    [InlineData("\"0b101\" | mul 2", "10")]
    [InlineData("div \"-010\" 2", "-4")]
    [InlineData("mod \"017\" \"0b100\"", "3")]
    [InlineData("max \"077\" \"0x3c\"", "63")]
    [InlineData("\"0b11\" | min \"010\"", "3")]
    [InlineData("add \"2.8\" 2", "2")]
    [InlineData("max \"9223372036854775808\" 3", "3")]
    public void IntegerMath_ConvertsStringOperands(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    [Theory]
    [InlineData("atoi \"010\"", "10")]
    [InlineData("toDecimal \"010\"", "8")]
    [InlineData("float64 \"010\"", "10")]
    [InlineData("int 2.8", "2")]
    [InlineData("add1 2.8", "3")]
    [InlineData("add 2.5 1", "3.5")]
    [InlineData("div 5 2", "2.5")]
    [InlineData("1 | sub 9", "-8")]
    [InlineData("add 9007199254740992 1", "9007199254740992")]
    [InlineData("int 4294967296", "0")]
    [InlineData("max 2.5 1", "2.5")]
    public void NonStringMathAndOtherConversions_KeepTheirExistingBehavior(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    private static string Render(string expression, string? input = null)
    {
        var chart = new HelmChart
        {
            Name = "integers", Version = "1.0.0",
            Templates = { ["templates/probe.yaml"] = "observed: {{ " + expression + " }}" }
        };
        var values = new Dictionary<string, object?> { ["input"] = input };
        var output = new HelmTemplateRenderer(chart, "probe", "default", values).Render();
        var line = Assert.Single(output.Split('\n'), item => item.StartsWith("observed: ", StringComparison.Ordinal));
        return line["observed: ".Length..].TrimEnd('\r');
    }
}
