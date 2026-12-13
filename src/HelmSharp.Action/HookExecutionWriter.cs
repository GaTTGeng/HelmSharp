using HelmSharp.Release;

namespace HelmSharp.Action;

/// <summary>Map hook state back to storage without replacing concurrent revision changes.</summary>
internal static class HookExecutionWriter
{
    internal static HelmReleaseHookRecord ToReleaseHook(HelmHook hook)
        => new()
        {
            Name = hook.Name,
            Kind = hook.Kind,
            Path = hook.Path,
            Manifest = hook.Manifest,
            Events = hook.Events.Select(ToReleaseHookEvent).ToList(),
            LastRunStartedAt = hook.LastRunStartedAt,
            LastRunCompletedAt = hook.LastRunCompletedAt,
            LastRunPhase = hook.LastRunPhase ?? "Unknown",
            Weight = hook.Weight,
            DeletePolicies = hook.DeletePolicies.Select(ToReleaseHookDeletePolicy).ToList(),
            OutputLogPolicies = hook.OutputLogPolicies.ToList()
        };

    internal static HelmReleaseRecord WithHookExecution(
        HelmReleaseRecord releaseRecord,
        IEnumerable<HelmHook> hooks)
        => releaseRecord with { Hooks = hooks.Select(ToReleaseHook).ToList() };

    // Persists hook run metadata (phase, timestamps) onto the still-current revision record.
    // Uses CancellationToken.None so cancellation of the hook run itself does not lose the
    // last-run evidence. Reloads the record first to avoid clobbering concurrent status changes.
    internal static async Task<bool> PersistHookExecutionAsync(
        HelmReleaseStore store,
        HelmReleaseRecord originalRecord,
        IEnumerable<HelmHook> hooks)
    {
        var current = (await store.HistoryAsync(
                originalRecord.Name,
                originalRecord.Namespace,
                CancellationToken.None))
            .FirstOrDefault(record => record.Revision == originalRecord.Revision);
        if (current is null)
            return false;

        await store.SaveAsync(WithHookExecution(current, hooks), CancellationToken.None);
        return true;
    }

    private static string ToReleaseHookEvent(HelmHookEvent value)
        => value switch
        {
            HelmHookEvent.PreInstall => "pre-install",
            HelmHookEvent.PostInstall => "post-install",
            HelmHookEvent.PreUpgrade => "pre-upgrade",
            HelmHookEvent.PostUpgrade => "post-upgrade",
            HelmHookEvent.PreDelete => "pre-delete",
            HelmHookEvent.PostDelete => "post-delete",
            HelmHookEvent.PreRollback => "pre-rollback",
            HelmHookEvent.PostRollback => "post-rollback",
            HelmHookEvent.Test => "test",
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
        };

    private static string ToReleaseHookDeletePolicy(HelmHookDeletePolicy value)
        => value switch
        {
            HelmHookDeletePolicy.BeforeHookCreation => "before-hook-creation",
            HelmHookDeletePolicy.HookSucceeded => "hook-succeeded",
            HelmHookDeletePolicy.HookFailed => "hook-failed",
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
        };
}
