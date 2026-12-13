using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public sealed class DateRenderingTests
{
    [Theory]
    [InlineData("toDate \"2006-01-02\" \"bad\" | unixEpoch", "-62135596800")]
    [InlineData("mustToDate \"02/01/2006\" \"29/02/2024\" | htmlDate", "2024-02-29")]
    [InlineData("\"2024-01-02T03:04:05Z\" | toDate \"2006-01-02T15:04:05Z07:00\" | quote", "\"2024-01-02 03:04:05 +0000 UTC\"")]
    [InlineData("htmlDateInZone (toDate \"2006\" \"bad\") \"America/Los_Angeles\"", "0000-12-31")]
    [InlineData("htmlDateInZone 0 \"Missing/Zone\"", "1970-01-01")]
    [InlineData("\"UTC\" | htmlDateInZone -1", "1969-12-31")]
    [InlineData("dateInZone \"2006-01-02 15:04\" (mustToDate \"2006-01-02 15:04 -0700\" \"2024-01-01 21:30 -0500\") \"UTC\"", "2024-01-02 02:30")]
    [InlineData("toDate \"2006\" \"2024\" | typeOf", "time.Time")]
    [InlineData("toDate \"2006\" \"2024\" | kindOf", "struct")]
    [InlineData("toDate \"2006\" \"2024\" | typeIs \"time.Time\"", "true")]
    public void RendererUsesParsedDates(string expression, string expected)
        => Assert.Contains("value: " + expected + "\n", Render(expression));

    [Theory]
    [InlineData(0, "0s")]
    [InlineData(499, "0s")]
    [InlineData(500, "1s")]
    [InlineData(-500, "-1s")]
    [InlineData(59500, "1m0s")]
    [InlineData(90061000, "25h1m1s")]
    [InlineData(-3600000, "-1h0m0s")]
    public void AgoRoundsSecondsAndKeepsTotalHours(long milliseconds, string expected)
        => Assert.Equal(expected, TemplateDate.Ago(0L, DateTimeOffset.UnixEpoch.AddMilliseconds(milliseconds)));

    [Theory]
    [InlineData("dateModify")]
    [InlineData("date_modify")]
    [InlineData("date_in_zone")]
    public void RemainingDateHelpersRetainTheTemplatePath(string function)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render(function + " \"argument\""));
        Assert.Contains("dates.yaml", error.Message);
        Assert.Contains($"Helm template function '{function}' is not supported", error.Message);
    }

    private static string Render(string expression)
    {
        var chart = new HelmChart
        {
            Name = "dates", Version = "1.0.0", ValuesYaml = "",
            Templates = { ["templates/dates.yaml"] = "value: {{ " + expression + " }}" }
        };
        return new HelmTemplateRenderer(chart, "demo", "default", new Dictionary<string, object?>()).Render();
    }
}
