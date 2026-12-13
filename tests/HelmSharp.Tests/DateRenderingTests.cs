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
    [InlineData("America/New_York", 7, "EST", 1719853200L, "2024-07-01 13:00:00 -0400 EDT")]
    [InlineData("America/New_York", 1, "EDT", 1704124800L, "2024-01-01 11:00:00 -0500 EST")]
    [InlineData("America/New_York", 7, "EDT", 1719849600L, "2024-07-01 12:00:00 -0400 EDT")]
    [InlineData("America/New_York", 7, "XYZ", 1719835200L, "2024-07-01 12:00:00 +0000 XYZ")]
    [InlineData("Europe/Berlin", 1, "CET", 1704106800L, "2024-01-01 12:00:00 +0100 CET")]
    [InlineData("Europe/Berlin", 7, "CEST", 1719828000L, "2024-07-01 12:00:00 +0200 CEST")]
    [InlineData("Europe/Berlin", 7, "CET", 1719831600L, "2024-07-01 13:00:00 +0200 CEST")]
    [InlineData("Europe/Berlin", 1, "CEST", 1704103200L, "2024-01-01 11:00:00 +0100 CET")]
    [InlineData("Europe/Berlin", 1, "EST", 1704110400L, "2024-01-01 12:00:00 +0000 EST")]
    public void NamedZonesUseTheLocalRulesAcrossSeasons(string id, int month, string zone, long seconds, string display)
    {
        // Helm v4.2.2 with TZ set to each ID. Don't change the test process's zone.
        var local = TimeZoneInfo.FindSystemTimeZoneById(id);
        var noon = new DateTime(2024, month, 1, 12, 0, 0);
        var parsed = TemplateDate.FromClock(noon, 2024, 0, null, zone, local);

        Assert.Equal(seconds, parsed.UnixSeconds);
        Assert.Equal(display, parsed.ToString());
    }

    [Fact]
    public void UnmappedZoneDoesNotInferAnAbbreviationFromItsDisplayName()
    {
        var local = TimeZoneInfo.CreateCustomTimeZone("Example/Unmapped", TimeSpan.FromHours(1),
            "Central European Standard Time", "Central European Standard Time");
        var noon = new DateTime(2024, 1, 1, 12, 0, 0);
        var implied = TemplateDate.FromClock(noon, 2024, 0, null, null, local);
        var unknown = TemplateDate.FromClock(noon, 2024, 0, null, "CEST", local);

        Assert.Equal("2024-01-01 12:00:00 +0100 +0100", implied.ToString());
        Assert.Equal("2024-01-01 12:00:00 +0000 CEST", unknown.ToString());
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

    private const string Epoch = "(mustToDate \"2006-01-02T15:04:05Z07:00\" \"1970-01-01T00:00:00Z\")";

    [Theory]
    [InlineData("dateModify \"+1h2m3.004005006s\" " + Epoch + " | toJson", "\"1970-01-01T01:02:03.004005006Z\"")]
    [InlineData(Epoch + " | date_modify \"-1ns\" | toJson", "\"1969-12-31T23:59:59.999999999Z\"")]
    [InlineData(Epoch + " | mustDateModify \"-.5h\" | unixEpoch", "-1800")]
    [InlineData("must_date_modify \"1us2µs3μs\" " + Epoch + " | toJson", "\"1970-01-01T00:00:00.000006Z\"")]
    [InlineData("dateModify \"1h-30m\" " + Epoch + " | unixEpoch", "0")]
    [InlineData("dateModify \"1h\" now | typeOf", "time.Time")]
    [InlineData("dateInZone \"2006-01-02\" 0 \"America/New_York\"", "1969-12-31")]
    [InlineData("date_in_zone \"2006-01-02\" 0 \"America/New_York\"", "1969-12-31")]
    [InlineData("\"UTC\" | date_in_zone \"15:04:05.000000000\" (date_modify \"1ns\" " + Epoch + ")", "00:00:00.000000001")]
    [InlineData("date_in_zone \"15:04 MST\" (dateModify \"1h\" (toDate \"2006-01-02 15:04 MST\" \"2024-03-10 06:30 UTC\")) \"America/New_York\"", "03:30 EDT")]
    public void DateModificationsAndZoneFormattingRenderThroughTemplates(string expression, string expected)
        => Assert.Contains("value: " + expected + "\n", Render(expression));

    [Theory]
    [InlineData(3, 10, -5, "2024-03-10 03:30:00 -0400 EDT")]
    [InlineData(11, 3, -4, "2024-11-03 01:30:00 -0500 EST")]
    [InlineData(11, 3, -3, "2024-11-03 02:30:00 -0300 -0300")]
    public void OnlyOffsetsMatchingTheLocalInstantFollowClockChanges(int month, int day, int hours, string expected)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var start = TemplateDate.FromClock(new DateTime(2024, month, day, 1, 30, 0), 2024, 0,
            TimeSpan.FromHours(hours), null, zone);
        var result = TemplateDate.Modify("dateModify", "1h", start);
        Assert.Equal(3600, result.UnixSeconds - start.UnixSeconds);
        Assert.Equal(expected, result.ToString());
    }

    [Theory]
    [InlineData("America/New_York", 3, 10, 2, "2024-03-10 03:30:00 -0400 EDT")]
    [InlineData("America/New_York", 11, 3, 1, "2024-11-03 01:30:00 -0500 EST")]
    [InlineData("Europe/Berlin", 3, 31, 2, "2024-03-31 04:30:00 +0200 CEST")]
    [InlineData("Europe/Berlin", 10, 27, 2, "2024-10-27 03:30:00 +0100 CET")]
    public void UnqualifiedClockChangesUseTheGoLocalInstant(string id, int month, int day, int hour, string expected)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(id);
        var start = TemplateDate.FromClock(new DateTime(2024, month, day, hour, 30, 0), 2024, 0, null, null, zone);
        Assert.Equal(expected, TemplateDate.Modify("date_modify", "1h", start).ToString());
    }

    [Theory]
    [InlineData("mustDateModify", "1d", "unknown unit")]
    [InlineData("must_date_modify", "1", "missing unit")]
    [InlineData("mustDateModify", "", "invalid duration")]
    [InlineData("mustDateModify", "-9223372036854775809ns", "invalid duration")]
    [InlineData("mustDateModify", "9223372036854775808ns", "invalid duration")]
    [InlineData("must_date_modify", "1h-30m", "unknown unit")]
    public void InvalidDurationsAreToleratedOnlyByNonMustFunctions(string function, string value, string diagnostic)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render($"{Epoch} | {function} \"{value}\""));
        Assert.Contains($"error calling {function}: time: {diagnostic}", error.Message);
        Assert.Contains("value: 0\n", Render($"{Epoch} | date_modify \"{value}\" | unixEpoch"));
    }

    [Theory]
    [InlineData("mustToToml")]
    [InlineData("mustToYaml")]
    public void RemainingUnsupportedHelpersRetainTheTemplatePath(string function)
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
