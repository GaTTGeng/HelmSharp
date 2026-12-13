namespace HelmSharp.Action;

/// <summary>Per-run facts. Command output is built only for legacy callers.</summary>
internal sealed class DependencyRun
{
    internal List<HelmDependencyResolution> Dependencies { get; } = [];
    internal List<HelmDependencyArchive> Archives { get; } = [];
    internal string? Digest { get; private set; }
    internal bool LockWritten { get; private set; }
    internal bool Failed { get; private init; }
    private string? Text { get; set; }

    internal static DependencyRun Empty() => new() { Text = "No dependencies found in Chart.yaml" };
    internal static DependencyRun Failure(string text) => new() { Failed = true, Text = text };

    internal DependencyRun Complete(string? output, string digest, bool lockWritten = false)
    {
        Digest = digest;
        LockWritten = lockWritten;
        Text = output;
        return this;
    }

    internal CommandResult ToCommand()
        => Failed ? CommandFormatter.Fail(Text!) : CommandFormatter.Ok(Text!);

    internal static string? Identity(string? repository)
    {
        if (string.IsNullOrWhiteSpace(repository))
            return null;
        if (repository.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
        {
            var suffix = repository.IndexOfAny(['?', '#']);
            var path = suffix < 0 ? repository : repository[..suffix];
            return path.Contains('@') ? "file://" : path;
        }
        if (Uri.TryCreate(repository, UriKind.Absolute, out var url) && url.Scheme is "https" or "http" or "oci")
            return url.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);

        // Retain simple aliases, not arbitrary unrecognized locations.
        var alias = repository.StartsWith('@') ? repository[1..]
            : repository.StartsWith("alias:", StringComparison.OrdinalIgnoreCase) ? repository[6..] : null;
        return !string.IsNullOrWhiteSpace(alias) && alias.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')
            ? repository
            : null;
    }
}
