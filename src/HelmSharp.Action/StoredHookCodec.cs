using HelmSharp.Kube;
using HelmSharp.Release;

namespace HelmSharp.Action;

/// <summary>Decode stored hook metadata without requiring a Kubernetes client.</summary>
internal static class StoredHookCodec
{
    /// <summary>
    /// Splits a stored record into main manifest and hooks. Records written with explicit hook
    /// metadata are used as-is; older records re-extract hooks from the manifest so upgrades stay
    /// compatible with releases stored before hook persistence existed.
    /// </summary>
    internal static (string MainManifest, List<HelmHook> Hooks) ResolveStoredManifest(
        HelmReleaseRecord record,
        string defaultNamespace)
    {
        if (record.Hooks.Count > 0)
            return (record.Manifest, record.Hooks.Select(FromReleaseHook).ToList());

        return HelmHookExecutor.ExtractHooks(record.Manifest, defaultNamespace);
    }

    private static HelmHook FromReleaseHook(HelmReleaseHookRecord record)
    {
        var hook = new HelmHook
        {
            Name = record.Name,
            Kind = record.Kind,
            Path = record.Path,
            Manifest = record.Manifest,
            // Namespace is not persisted on the record; recover it from the manifest identity.
            Namespace = ManifestIdentity.Parse(record.Manifest, string.Empty)?.Namespace ?? string.Empty,
            Weight = record.Weight,
            LastRunStartedAt = record.LastRunStartedAt,
            LastRunCompletedAt = record.LastRunCompletedAt,
            LastRunPhase = record.LastRunPhase
        };
        foreach (var value in record.Events)
        {
            if (TryParseReleaseHookEvent(value, out var hookEvent))
                hook.Events.Add(hookEvent);
        }
        foreach (var value in record.DeletePolicies)
        {
            if (TryParseReleaseHookDeletePolicy(value, out var deletePolicy))
                hook.DeletePolicies.Add(deletePolicy);
        }
        hook.OutputLogPolicies.AddRange(record.OutputLogPolicies);
        return hook;
    }

    private static bool TryParseReleaseHookEvent(string value, out HelmHookEvent result)
    {
        result = value switch
        {
            "pre-install" => HelmHookEvent.PreInstall,
            "post-install" => HelmHookEvent.PostInstall,
            "pre-upgrade" => HelmHookEvent.PreUpgrade,
            "post-upgrade" => HelmHookEvent.PostUpgrade,
            "pre-delete" => HelmHookEvent.PreDelete,
            "post-delete" => HelmHookEvent.PostDelete,
            "pre-rollback" => HelmHookEvent.PreRollback,
            "post-rollback" => HelmHookEvent.PostRollback,
            "test" => HelmHookEvent.Test,
            _ => default
        };
        return value is "pre-install" or "post-install" or "pre-upgrade" or "post-upgrade"
            or "pre-delete" or "post-delete" or "pre-rollback" or "post-rollback" or "test";
    }

    private static bool TryParseReleaseHookDeletePolicy(string value, out HelmHookDeletePolicy result)
    {
        result = value switch
        {
            "before-hook-creation" => HelmHookDeletePolicy.BeforeHookCreation,
            "hook-succeeded" => HelmHookDeletePolicy.HookSucceeded,
            "hook-failed" => HelmHookDeletePolicy.HookFailed,
            _ => default
        };
        return value is "before-hook-creation" or "hook-succeeded" or "hook-failed";
    }
}
