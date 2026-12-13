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
    [InlineData(7, "EST", 1719853200L, "2024-07-01 13:00:00 -0400 EDT")]
    [InlineData(1, "EDT", 1704124800L, "2024-01-01 11:00:00 -0500 EST")]
    [InlineData(7, "EDT", 1719849600L, "2024-07-01 12:00:00 -0400 EDT")]
    [InlineData(7, "XYZ", 1719835200L, "2024-07-01 12:00:00 +0000 XYZ")]
    public void NamedZonesUseTheLocalRulesAcrossSeasons(int month, string zone, long seconds, string display)
    {
        // Helm v4.2.2 with TZ=America/New_York. Don't change the test process's zone.
        var eastern = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var noon = new DateTime(2024, month, 1, 12, 0, 0);
        var parsed = TemplateDate.FromClock(noon, 2024, 0, null, zone, eastern);

        Assert.Equal(seconds, parsed.UnixSeconds);
        Assert.Equal(display, parsed.ToString());
    }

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
