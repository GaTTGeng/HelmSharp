using System.Text;
using System.Text.Json;

namespace HelmSharp.Action;

internal static class CommandFormatter
{
    internal static CommandResult Ok(string output)
        => new() { ExitCode = 0, StandardOutput = output };

    internal static CommandResult Fail(string error)
        => new() { ExitCode = 1, StandardError = error };

    internal const string InvalidPushDestination = "Invalid OCI push destination.";

    internal static string ReleaseNotFound(string releaseName)
        => $"release: not found: {releaseName}";

    internal static string OperationInProgress(string releaseName)
        => $"another operation is in progress for release {releaseName}";

    internal static CommandResult Lint(IReadOnlyList<string> warnings, IReadOnlyList<string> errors)
    {
        var output = new StringBuilder();
        if (warnings.Count > 0)
        {
            output.AppendLine("[WARNING]");
            foreach (var w in warnings)
                output.AppendLine($"  {w}");
        }
        if (errors.Count > 0)
        {
            output.AppendLine("[ERROR]");
            foreach (var e in errors)
                output.AppendLine($"  {e}");
        }
        if (warnings.Count == 0 && errors.Count == 0)
            output.AppendLine("Lint OK: no issues found");

        return errors.Count > 0 ? Fail(output.ToString()) : Ok(output.ToString());
    }

    internal static string FormatJson<T>(T value)
        => JsonSerializer.Serialize(value, JsonDefaults);

    private static readonly JsonSerializerOptions JsonDefaults = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };
}
