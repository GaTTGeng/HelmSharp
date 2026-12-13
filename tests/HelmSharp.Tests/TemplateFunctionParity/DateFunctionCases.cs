using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace HelmSharp.Tests;

/// <summary>Static dates and bounded elapsed times against Helm CLI v4.2.2.</summary>
internal static class DateFunctionCases
{
    private const string Iso = "\"2006-01-02T15:04:05Z07:00\"";
    private const string Leap = "\"2024-02-29T23:58:01-08:00\"";
    private const string Parsed = "(mustToDate " + Iso + " " + Leap + ")";

    public static readonly FunctionCase[] All =
    [
        new("toDate", "local-calendar", "\"2006-01-02\" \"2024-02-29\"", PipelineOutput: "htmlDate"),
        new("toDate", "pipeline-offset", Iso, PipelineInput: Leap),
        new("toDate", "invalid-is-zero", "\"2006-01-02\" \"2023-02-29\""),
        new("toDate", "incomplete-is-zero", "\"2006-01-02\" \"2024-2-1\""),
        new("toDate", "bad-type", "\"2006\" 2024", Error: new("expected string")),
        new("toDate", "wrong-arity", "\"2006\"", Error: new("wrong number of args for toDate")),
        new("toDate", "date-only-epoch", "\"2006-01-02 MST\" \"1970-01-01 UTC\"", PipelineOutput: "unixEpoch"),
        new("toDate", "standard-in-july", "\"2006-01-02 15:04 MST\" \"2024-07-01 12:00 EST\"", PipelineOutput: "unixEpoch"),
        new("mustToDate", "daylight-in-january", "\"2006-01-02 15:04 MST\" \"2024-01-01 12:00 EDT\""),
        new("toDate", "cet-in-january", "\"2006-01-02 15:04 MST\" \"2024-01-01 12:00 CET\"", PipelineOutput: "unixEpoch"),
        new("mustToDate", "cest-in-july", "\"2006-01-02 15:04 MST\" \"2024-07-01 12:00 CEST\"", PipelineOutput: "quote"),
        new("toDate", "cet-in-july", "\"2006-01-02 15:04 MST\" \"2024-07-01 12:00 CET\"", PipelineOutput: "quote"),
        new("mustToDate", "cest-in-january", "\"2006-01-02 15:04 MST\" \"2024-01-01 12:00 CEST\"", PipelineOutput: "unixEpoch"),
        new("toDate", "unrecognized-zone", "\"2006-01-02 15:04 MST\" \"2024-07-01 12:00 XYZ\"", PipelineOutput: "quote"),
        new("toDate", "zero-calendar", "\"2006\" \"bad\"", PipelineOutput: "ago"),
        new("toDate", "ordinal", "\"2006-002\" \"2024-060\"", PipelineOutput: "htmlDate"),
        new("mustToDate", "offset", Iso + " " + Leap),
        new("mustToDate", "nanoseconds", Iso, PipelineInput: "\"2024-01-02T03:04:05.123456789Z\""),
        new("mustToDate", "named-month", "\"Mon, 02 Jan 06 3:04 PM MST\" \"Thu, 29 Feb 24 2:03 PM UTC\""),
        new("mustToDate", "pipeline-clock", "\"2006/1/2 15:04\"", PipelineInput: "\"2024/2/9 9:07\"",
            PipelineOutput: "date \"2006-01-02 15:04\""),
        new("mustToDate", "bad-day", "\"2006-01-02\" \"2023-02-29\"", Error: new("error calling mustToDate: parsing time")),
        new("mustToDate", "trailing-text", "\"2006\"", PipelineInput: "\"2024x\"",
            Error: new("error calling mustToDate: parsing time")),
        new("htmlDate", "epoch", "0"),
        new("htmlDate", "pipeline", PipelineInput: Parsed),
        new("htmlDate", "wrong-arity", "0 \"UTC\"", Error: new("wrong number of args for htmlDate")),
        new("htmlDateInZone", "utc-rollover", Parsed + " \"UTC\""),
        new("htmlDateInZone", "west", "0 \"America/Los_Angeles\""),
        new("htmlDateInZone", "missing-zone", "0 \"Not/AZone\""),
        new("htmlDateInZone", "pipeline-zone-last", Parsed, PipelineInput: "\"Asia/Shanghai\""),
        new("htmlDateInZone", "non-string-zone", "\"UTC\" 0", Error: new("expected string")),
        new("ago", "epoch", "0", ValidShape: EpochAge),
        new("ago", "pipeline", PipelineInput: "(toDate \"2006 MST\" \"1970 UTC\")", ValidShape: EpochAge),
        new("ago", "unsupported-string", "\"123\""),
        new("ago", "wrong-arity", Error: new("wrong number of args for ago")),
    ];

    private static bool EpochAge(JsonNode? node)
    {
        if (node is not JsonValue value || !value.TryGetValue<string>(out var text)) return false;
        var match = Regex.Match(text, @"^([0-9]{1,8})h([0-5]?[0-9])m([0-5]?[0-9])s$");
        if (!match.Success) return false;
        var seconds = long.Parse(match.Groups[1].Value) * 3600
            + long.Parse(match.Groups[2].Value) * 60 + long.Parse(match.Groups[3].Value);
        // Rendering and process startup need not land on the same second.
        return Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - seconds) <= 120;
    }
}
