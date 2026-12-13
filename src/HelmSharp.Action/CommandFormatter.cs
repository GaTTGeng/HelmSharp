using System.Text.Json;

namespace HelmSharp.Action;

internal static class CommandFormatter
{
    internal static CommandResult Ok(string output)
        => new() { ExitCode = 0, StandardOutput = output };

    internal static CommandResult Fail(string error)
        => new() { ExitCode = 1, StandardError = error };

    internal static readonly JsonSerializerOptions JsonDefaults = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };
}
