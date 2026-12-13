using HelmSharp.Release;

namespace HelmSharp.Action;

/// <summary>The stored identity of a release revision, not a request's latest-revision sentinel.</summary>
public abstract class HelmReleaseIdentity
{
    internal HelmReleaseIdentity(HelmReleaseRecord record)
    {
        Name = record.Name;
        Namespace = record.Namespace;
        Revision = record.Revision;
    }

    /// <summary>Stored release name.</summary>
    public string Name { get; }
    /// <summary>Namespace of this release.</summary>
    public string Namespace { get; }
    /// <summary>Selected revision number.</summary>
    public int Revision { get; }
}

/// <summary>Release metadata without chart contents, manifests, values, labels or notes.</summary>
public class HelmReleaseSummary : HelmReleaseIdentity
{
    internal HelmReleaseSummary(HelmReleaseRecord record) : base(record)
    {
        Status = record.Status;
        ChartName = record.ChartName;
        ChartVersion = record.ChartVersion;
        AppVersion = record.AppVersion;
        UpdatedAt = record.UpdatedAt;
    }

    /// <summary>Stored lifecycle status, not the success of the read.</summary>
    public string Status { get; }
    /// <summary>Chart name from the stored snapshot.</summary>
    public string ChartName { get; }
    /// <summary>Chart version, separate from the chart name.</summary>
    public string ChartVersion { get; }
    /// <summary>Application version when specified by the chart.</summary>
    public string? AppVersion { get; }
    /// <summary>Timestamp of this revision.</summary>
    public DateTimeOffset UpdatedAt { get; }
}

/// <summary>A stored history entry, including failed or uninstalled revisions.</summary>
public class HelmRevisionSummary : HelmReleaseSummary
{
    internal HelmRevisionSummary(HelmReleaseRecord record) : base(record)
    {
        FirstDeployedAt = record.FirstDeployedAt;
        DeletedAt = record.DeletedAt;
        Description = record.Description;
    }

    /// <summary>First deployment time, when recorded.</summary>
    public DateTimeOffset? FirstDeployedAt { get; }
    /// <summary>Uninstall time, when recorded.</summary>
    public DateTimeOffset? DeletedAt { get; }
    /// <summary>Stored operation description. This may contain sensitive text.</summary>
    public string? Description { get; }
}

/// <summary>Status and optional notes from one stored revision.</summary>
public sealed class HelmReleaseStatus : HelmRevisionSummary
{
    internal HelmReleaseStatus(HelmReleaseRecord record) : base(record)
        => Notes = ReleaseInspector.OptionalNotes(record);

    /// <summary>Rendered notes, or null if absent or blank.</summary>
    public string? Notes { get; }
}

/// <summary>Release values in YAML form. Authorize access before returning this payload.</summary>
public sealed class HelmReleaseValues : HelmReleaseIdentity
{
    internal HelmReleaseValues(HelmReleaseRecord record, string yaml, bool computed) : base(record)
    {
        Yaml = yaml;
        Computed = computed;
    }

    /// <summary>User-supplied values or computed values including chart defaults.</summary>
    public string Yaml { get; }
    /// <summary>True for computed values, including reconstructed values from older records.</summary>
    public bool Computed { get; }
}

/// <summary>The stored manifest without re-rendering or hook extraction.</summary>
public sealed class HelmStoredManifest : HelmReleaseIdentity
{
    internal HelmStoredManifest(HelmReleaseRecord record) : base(record) => Manifest = record.Manifest;

    /// <summary>Original manifest text. May include sensitive resource data.</summary>
    public string Manifest { get; }
}

/// <summary>The notes for one release revision.</summary>
public sealed class HelmStoredNotes : HelmReleaseIdentity
{
    internal HelmStoredNotes(HelmReleaseRecord record) : base(record)
        => Notes = ReleaseInspector.OptionalNotes(record);

    /// <summary>Rendered notes, or null instead of the command's placeholder.</summary>
    public string? Notes { get; }
}

/// <summary>Hook metadata and manifest, without executing the hook or fetching logs.</summary>
public sealed class HelmStoredHook
{
    internal HelmStoredHook(HelmHook hook)
    {
        Name = hook.Name;
        Manifest = hook.Manifest;
        Events = Array.AsReadOnly(hook.Events.ToArray());
        Weight = hook.Weight;
        DeletePolicies = Array.AsReadOnly(hook.DeletePolicies.ToArray());
        LastRunPhase = hook.LastRunPhase;
        LastRunStartedAt = hook.LastRunStartedAt;
        LastRunCompletedAt = hook.LastRunCompletedAt;
    }

    /// <summary>Resource name.</summary>
    public string Name { get; }
    /// <summary>Hook manifest, which may contain sensitive resource data.</summary>
    public string Manifest { get; }
    /// <summary>Recognized hook events in stored order.</summary>
    public IReadOnlyList<HelmHookEvent> Events { get; }
    /// <summary>Hook execution weight.</summary>
    public int Weight { get; }
    /// <summary>Recognized deletion policies in stored order.</summary>
    public IReadOnlyList<HelmHookDeletePolicy> DeletePolicies { get; }
    /// <summary>Last recorded run phase, if available.</summary>
    public string? LastRunPhase { get; }
    /// <summary>Last recorded start time, if available.</summary>
    public DateTimeOffset? LastRunStartedAt { get; }
    /// <summary>Last recorded completion time, if available.</summary>
    public DateTimeOffset? LastRunCompletedAt { get; }
}

/// <summary>Hook snapshots from one revision, including hooks decoded from legacy manifests.</summary>
public sealed class HelmReleaseHooks : HelmReleaseIdentity
{
    internal HelmReleaseHooks(HelmReleaseRecord record, string namespaceName) : base(record)
    {
        var (_, hooks) = StoredHookCodec.ResolveStoredManifest(record, namespaceName);
        Hooks = Array.AsReadOnly(hooks.Select(hook => new HelmStoredHook(hook)).ToArray());
    }

    /// <summary>Hooks in stored order, or an empty list.</summary>
    public IReadOnlyList<HelmStoredHook> Hooks { get; }
}

/// <summary>The metadata, manifest and user values of one stored revision, read together.</summary>
public sealed class HelmReleaseSnapshot : HelmReleaseSummary
{
    internal HelmReleaseSnapshot(HelmReleaseRecord record) : base(record)
    {
        Manifest = record.Manifest;
        ValuesYaml = record.ValuesYaml;
    }

    /// <summary>Original manifest text, which may contain sensitive resource data.</summary>
    public string Manifest { get; }
    /// <summary>User-supplied values, not the computed snapshot.</summary>
    public string ValuesYaml { get; }
}
