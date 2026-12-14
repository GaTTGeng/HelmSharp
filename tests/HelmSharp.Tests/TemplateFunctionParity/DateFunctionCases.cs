using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace HelmSharp.Tests;

/// <summary>Static dates and bounded elapsed times against Helm CLI v4.2.2.</summary>
internal static class DateFunctionCases
{
    private const string Iso = "\"2006-01-02T15:04:05Z07:00\"";
    private const string Leap = "\"2024-02-29T23:58:01-08:00\"";
    private const string Parsed = "(mustToDate " + Iso + " " + Leap + ")";

    private const string Epoch = "(mustToDate " + Iso + " \"1970-01-01T00:00:00Z\")";
    private const string Spring = "(mustToDate " + Iso + " \"2024-03-10T06:30:00Z\")";
    private const string Autumn = "(mustToDate " + Iso + " \"2024-11-03T05:30:00Z\")";
    private const string LocalSpring = "(mustToDate \"2006-01-02 15:04\" \"2024-03-10 01:30\")";
    private const string Eastern = "\"America/New_York\"";
    private const string Wall = "\"2006-01-02 15:04 -0700 MST\"";

    public static readonly FunctionCase[] All =
    [
        new("date", "local-leap-day", "\"Mon 02 Jan 2006\" (mustToDate \"2006-01-02\" \"2024-02-29\")"),
        new("date", "local-pipeline", "\"2006-01-02 15:04\"", PipelineInput: LocalSpring),
        // The year of this Unix timestamp is 2000 in every local zone. The
        // legacy renderer treats "2006" as literal .NET format text instead.
        new("date", "unix-seconds", "\"2006\" 951868800", Difference: new("\"2000\"", "\"2006\"")),
        new("date", "numeric-layout", "2006 (mustToDate \"2006\" \"2024\")",
            Difference: new(null, "\"2024\"", HelmError: "expected string; found 2006")),
        new("dateInZone", "before-epoch", Iso + " -1 \"UTC\""),
        new("dateInZone", "pipe-zone-last", Iso + " " + Parsed, PipelineInput: "\"Asia/Kolkata\""),
        new("dateInZone", "non-string-zone", Iso + " 0 123", Error: new("expected string")),

        new("unixEpoch", "offset", Parsed),
        new("unixEpoch", "negative-fraction", PipelineInput: "(mustToDate " + Iso + " \"1969-12-31T23:59:59.9Z\")"),
        new("unixEpoch", "string-not-time", "\"not-time\"",
            Difference: new(null, "\"not-time\"", HelmError: "arg of type time.Time")),
        // Compare a stable property of the varying timestamp, not the current second.
        new("unixEpoch", "current-time", PipelineInput: "now", PipelineOutput: "regexMatch \"^-?[0-9]+$\"",
            Difference: new("true", "false")),
        new("now", "timestamp", ValidShape: RecentTime),
        new("now", "piped-argument", PipelineInput: "1", PipelineOutput: "empty",
            Difference: new(null, "false", HelmError: "wrong number of args for now: want 0 got 1")),

        new("duration", "string-seconds", "\"3661\"", Difference: new("\"1h1m1s\"", "\"0d 1h 1m 1s\"")),
        new("duration", "integer-literal", "3661", Difference: new("\"0s\"", "\"0d 1h 1m 1s\"")),
        new("duration", "day", PipelineInput: "\"90061\"", Difference: new("\"25h1m1s\"", "\"1d 1h 1m 1s\"")),
        new("duration", "negative", PipelineInput: "int64 -63", Difference: new("\"-1m3s\"", "\"0d 0h 1m 3s\"")),
        new("duration", "missing", Difference: new(null, "\"0d 0h 0m 0s\"", HelmError: "wrong number of args for duration:")),
        new("durationRound", "compound", "\"2h10m5s\"", Difference: new("\"2h\"", "\"0s\"")),
        new("durationRound", "exact-hour", PipelineInput: "\"1h\"", Difference: new("\"60m\"", "\"0s\"")),
        new("durationRound", "nanoseconds", "(int64 61)", Difference: new("\"0s\"", "\"1m\"")),
        new("durationRound", "invalid", "\"bad\""),
        new("durationRound", "extra", "\"1h\" \"2h\"",
            Difference: new(null, "\"0s\"", HelmError: "wrong number of args for durationRound:")),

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

        new("dateModify", "compound", "\"+1h2m3.004005006s\" " + Epoch),
        new("dateModify", "negative-fraction", "\"-.5h\"", PipelineInput: Parsed),
        new("dateModify", "invalid-keeps-original", "\"2d\"", PipelineInput: Parsed),
        new("dateModify", "local-spring", "\"1h\" " + LocalSpring),
        new("dateModify", "local-gap", "\"1h\" (mustToDate \"2006-01-02 15:04\" \"2024-03-10 02:30\")"),
        new("date_modify", "local-overlap", "\"1h\"", PipelineInput: "(mustToDate \"2006-01-02 15:04\" \"2024-11-03 01:30\")"),
        new("dateModify", "matched-spring-offset", "\"1h\" (mustToDate " + Iso + " \"2024-03-10T01:30:00-05:00\")"),
        new("dateModify", "matched-autumn-offset", "\"1h\" (mustToDate " + Iso + " \"2024-11-03T01:30:00-04:00\")"),
        new("dateModify", "fixed-offset", "\"1h\" (mustToDate " + Iso + " \"2024-11-03T01:30:00-03:00\")"),
        new("dateModify", "non-time", "\"1h\" 0", Error: new("type time.Time", "expected time.Time")),
        new("dateModify", "bad-duration-type", "1 " + Epoch, Error: new("expected string")),
        new("date_modify", "nanosecond-borrow", "\"-1ns\" " + Epoch),
        new("date_modify", "microseconds", "\"1us2µs3μs\"", PipelineInput: Epoch),
        new("date_modify", "overflow-keeps-original", "\"9223372036854775808ns\"", PipelineInput: Epoch),
        new("date_modify", "wrong-arity", "\"1m\"", Error: new("wrong number of args for date_modify")),
        new("mustDateModify", "positive-limit", "\"9223372036854775807ns\" " + Epoch),
        new("mustDateModify", "negative-limit", "\"-9223372036854775808ns\"", PipelineInput: Epoch),
        new("mustDateModify", "carry", "\"1ns\" (mustToDate " + Iso + " \"2024-12-31T23:59:59.999999999Z\")"),
        new("mustDateModify", "truncate-components", "\".9ns.9ns\"", PipelineInput: Epoch),
        new("mustDateModify", "zero", "\"0\"", PipelineInput: Parsed),
        new("mustDateModify", "bad-duration", "\"bad\" " + Epoch, Error: new("error calling mustDateModify: time: invalid duration")),
        new("mustDateModify", "missing-unit", "\"5\"", PipelineInput: Epoch,
            Error: new("error calling mustDateModify: time: missing unit in duration")),
        new("must_date_modify", "unsigned-components", "\".5h30m1.s\" " + Epoch),
        new("must_date_modify", "pipeline", "\"-30m\"", PipelineInput: Parsed),
        new("must_date_modify", "unknown-unit", "\"1d\"", PipelineInput: Parsed,
            Error: new("error calling must_date_modify: time: unknown unit")),
        new("must_date_modify", "interior-sign", "\"1h-30m\"", PipelineInput: Epoch,
            Error: new("error calling must_date_modify: time: unknown unit")),
        new("must_date_modify", "overflow", "\"9223372036854775807ns1ns\" " + Epoch,
            Error: new("error calling must_date_modify: time: invalid duration")),
        new("date_in_zone", "spring-forward", Wall + " (dateModify \"1h\" " + Spring + ") " + Eastern),
        new("date_in_zone", "fall-back", Wall + " (must_date_modify \"1h\" " + Autumn + ")", PipelineInput: Eastern),
        new("date_in_zone", "epoch", Wall + " 0 \"Asia/Shanghai\""),
        new("date_in_zone", "missing-zone", Wall + " -1 \"Missing/Zone\""),
        new("date_in_zone", "zone-last", Wall + " \"UTC\"", PipelineInput: Parsed, Error: new("expected string")),
        new("date_in_zone", "wrong-arity", Wall + " 0", Error: new("wrong number of args for date_in_zone")),
    ];

    private static bool RecentTime(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) &&
        Regex.IsMatch(text, @"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(?:\.[0-9]{1,9})?(?:Z|[+-][0-9]{2}:[0-9]{2})\z") &&
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant) &&
        (DateTimeOffset.UtcNow - instant).Duration() <= TimeSpan.FromMinutes(2);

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
