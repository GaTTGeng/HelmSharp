using System.Text;
using System.Text.Json;
using HelmSharp.Chart;
using HelmSharp.Release;
using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Only the two read operations needed for release inspection.</summary>
internal interface IReleaseReader : IDisposable
{
    Task<IReadOnlyList<HelmReleaseRecord>> ListAsync(
        string? namespaceName, bool allNamespaces, CancellationToken cancellationToken);

    Task<IReadOnlyList<HelmReleaseRecord>> HistoryAsync(
        string releaseName, string namespaceName, CancellationToken cancellationToken);
}

/// <summary>Read and format stored releases. Each call owns its reader, never a writable store.</summary>
internal sealed class ReleaseInspector(
    OperationContextFactory contexts,
    Func<HelmExecutionOptions, CancellationToken, Task<IReleaseReader>> openReader)
{
    public async Task<CommandResult> ListReleasesAsync(
        string? @namespace = null,
        bool allNamespaces = false,
        string? selector = null,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var options = await contexts.GetOptionsAsync(cancellationToken);
        using var reader = await openReader(options, cancellationToken);
        var releases = await reader.ListAsync(@namespace ?? options.DefaultNamespace, allNamespaces, cancellationToken);

        // Filter by label selector
        if (!string.IsNullOrWhiteSpace(selector))
        {
            if (!TryParseExactLabelSelector(selector, out var selectorParts))
            {
                return Fail(
                    $"unsupported label selector: {selector}. Only comma-separated exact key=value matches are supported.");
            }

            releases = releases.Where(r =>
            {
                if (r.Labels is null) return false;
                return selectorParts.All(kv => r.Labels.TryGetValue(kv.Key, out var v) && v == kv.Value);
            }).ToList();
        }

        // Apply limit
        if (limit is > 0)
            releases = releases.Take(limit.Value).ToList();

        return Ok(JsonSerializer.Serialize(releases, JsonDefaults));
    }

    // Helm list selectors support set-based operators (!=, in, !key). Only exact
    // equality terms are accepted so filtering stays deterministic in the managed store.
    private static bool TryParseExactLabelSelector(
        string selector,
        out Dictionary<string, string> result)
    {
        result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in selector.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = part.Trim();
            var eqIndex = trimmed.IndexOf('=');
            if (eqIndex <= 0 || trimmed.IndexOf('=', eqIndex + 1) >= 0)
            {
                return false;
            }

            var key = trimmed[..eqIndex].Trim();
            var value = trimmed[(eqIndex + 1)..].Trim();
            if (string.IsNullOrWhiteSpace(key) || key.Contains('!') || !result.TryAdd(key, value))
                return false;
        }

        return result.Count > 0;
    }

    public async Task<CommandResult> HistoryAsync(
        string releaseName,
        string? @namespace = null,
        CancellationToken cancellationToken = default)
    {
        var context = await contexts.CreateAsync(cancellationToken);
        using var reader = await openReader(context.Options, cancellationToken);
        var history = await reader.HistoryAsync(releaseName, context.ResolveNamespace(@namespace), cancellationToken);
        return history.Count == 0
            ? Fail($"release: not found: {releaseName}")
            : Ok(JsonSerializer.Serialize(history, JsonDefaults));
    }

    public Task<CommandResult> StatusAsync(
        string releaseName, int revision, string? @namespace, CancellationToken cancellationToken)
        => InspectAsync(releaseName, revision, @namespace, cancellationToken, static (record, _) => FormatStatus(record));

    public Task<CommandResult> GetValuesAsync(
        string releaseName, int revision, string? @namespace, bool allValues, CancellationToken cancellationToken)
        => InspectAsync(releaseName, revision, @namespace, cancellationToken, (record, _) => GetStoredValuesYaml(record, allValues));

    public Task<CommandResult> GetManifestAsync(
        string releaseName, string? @namespace, int revision, CancellationToken cancellationToken)
        => InspectAsync(releaseName, revision, @namespace, cancellationToken, static (record, _) => record.Manifest);

    public Task<CommandResult> GetNotesAsync(
        string releaseName, string? @namespace, int revision, CancellationToken cancellationToken)
        => InspectAsync(releaseName, revision, @namespace, cancellationToken, static (record, _) => GetStoredNotes(record));

    public Task<CommandResult> GetHooksAsync(
        string releaseName, string? @namespace, int revision, CancellationToken cancellationToken)
        => InspectAsync(releaseName, revision, @namespace, cancellationToken, FormatHooks);

    public Task<CommandResult> GetAllAsync(
        string releaseName, string? @namespace, int revision, CancellationToken cancellationToken)
        => InspectAsync(releaseName, revision, @namespace, cancellationToken, static (record, _) => FormatAll(record));

    private async Task<CommandResult> InspectAsync(
        string releaseName,
        int revision,
        string? @namespace,
        CancellationToken cancellationToken,
        Func<HelmReleaseRecord, string, string> format)
    {
        var context = await contexts.CreateAsync(cancellationToken);
        var ns = context.ResolveNamespace(@namespace);
        using var reader = await openReader(context.Options, cancellationToken);

        // Preserve validation after opening the session but before any history request.
        if (revision < 0)
            return Fail($"release: revision must be zero or a positive integer: {revision}");

        var history = await reader.HistoryAsync(releaseName, ns, cancellationToken);
        if (history.Count == 0)
            return Fail($"release: not found: {releaseName}");

        // Inspection includes failed and uninstalled revisions, not just deployed ones.
        var record = revision == 0
            ? history.MaxBy(candidate => candidate.Revision)
            : history.FirstOrDefault(candidate => candidate.Revision == revision);

        return record is null
            ? Fail($"release: revision {revision} not found: {releaseName}")
            : Ok(format(record, ns));
    }

    private static string FormatStatus(HelmReleaseRecord record)
    {
        var statusInfo = new
        {
            name = record.Name,
            @namespace = record.Namespace,
            revision = record.Revision,
            status = record.Status,
            chart = $"{record.ChartName}-{record.ChartVersion}",
            app_version = record.AppVersion,
            updated = record.UpdatedAt.ToString("o"),
            description = record.Description,
            notes = GetStoredNotes(record)
        };
        return JsonSerializer.Serialize(statusInfo, JsonDefaults);
    }

    /// <summary>
    /// Returns user-supplied values, or computed values (chart defaults merged with user
    /// overrides) when <paramref name="allValues"/> is true. Older records without a stored
    /// computed snapshot are recomputed on demand.
    /// </summary>
    internal static string GetStoredValuesYaml(HelmReleaseRecord record, bool allValues)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (!allValues)
            return record.ValuesYaml;

        if (!string.IsNullOrWhiteSpace(record.ComputedValuesYaml))
            return record.ComputedValuesYaml;

        var values = HelmYaml.DeserializeDictionary(record.ChartValuesYaml);
        HelmValues.MergeInto(values, HelmYaml.DeserializeDictionary(record.ValuesYaml));
        return HelmValues.ToYaml(values);
    }

    /// <summary>Returns the stored NOTES.txt, or a placeholder message when none were rendered.</summary>
    internal static string GetStoredNotes(HelmReleaseRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return string.IsNullOrWhiteSpace(record.Notes)
            ? "No notes found for this release."
            : record.Notes;
    }

    private static string FormatHooks(HelmReleaseRecord record, string ns)
    {
        var (_, hooks) = StoredHookCodec.ResolveStoredManifest(record, ns);
        if (hooks.Count == 0)
            return "No hooks found for this release.";

        var output = new StringBuilder();
        foreach (var hook in hooks)
        {
            output.AppendLine("---");
            output.AppendLine($"# Hook: {hook.Name}");
            output.AppendLine($"# Events: {string.Join(", ", hook.Events)}");
            output.AppendLine($"# Weight: {hook.Weight}");
            output.AppendLine($"# Delete Policies: {string.Join(", ", hook.DeletePolicies)}");
            output.AppendLine($"# Last Run Phase: {hook.LastRunPhase ?? "Unknown"}");
            if (hook.LastRunStartedAt is not null)
                output.AppendLine($"# Last Run Started: {hook.LastRunStartedAt:O}");
            if (hook.LastRunCompletedAt is not null)
                output.AppendLine($"# Last Run Completed: {hook.LastRunCompletedAt:O}");
            output.AppendLine(hook.Manifest);
        }
        return output.ToString();
    }

    private static string FormatAll(HelmReleaseRecord record)
    {
        var output = new StringBuilder();
        output.AppendLine($"NAME: {record.Name}");
        output.AppendLine($"NAMESPACE: {record.Namespace}");
        output.AppendLine($"REVISION: {record.Revision}");
        output.AppendLine($"STATUS: {record.Status}");
        output.AppendLine($"CHART: {record.ChartName}-{record.ChartVersion}");
        output.AppendLine($"APP VERSION: {record.AppVersion ?? "N/A"}");
        output.AppendLine($"UPDATED: {record.UpdatedAt:yyyy-MM-dd HH:mm:ss K}");
        output.AppendLine();
        output.AppendLine("MANIFEST:");
        output.AppendLine(record.Manifest);
        output.AppendLine();
        output.AppendLine("VALUES:");
        output.AppendLine(record.ValuesYaml);

        return output.ToString();
    }
}
