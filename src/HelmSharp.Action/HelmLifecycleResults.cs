namespace HelmSharp.Action;

/// <summary>A completed rollback. The chosen source and the newly deployed revision are distinct.</summary>
public sealed class HelmRollback
{
    internal HelmRollback(string name, string ns, int targetRevision, int revision)
        => (Name, Namespace, TargetRevision, Revision) = (name, ns, targetRevision, revision);

    /// <summary>Release name.</summary>
    public string Name { get; }
    /// <summary>Effective namespace.</summary>
    public string Namespace { get; }
    /// <summary>Resolved source revision, including for a request for the previous revision.</summary>
    public int TargetRevision { get; }
    /// <summary>New revision whose deployed record was acknowledged.</summary>
    public int Revision { get; }
}

/// <summary>Completed uninstall or history-only purge. Counts cover manifest entries, not hook resources.</summary>
public sealed class HelmRemoval
{
    internal HelmRemoval(string name, string ns, int revision, bool historyOnly, int? tombstone,
        int deleted, int absent, int retained, int purged)
    {
        Name = name;
        Namespace = ns;
        Revision = revision;
        HistoryOnly = historyOnly;
        TombstoneRevision = tombstone;
        DeletedCount = deleted;
        AlreadyAbsentCount = absent;
        RetainedCount = retained;
        PurgedRevisionCount = purged;
    }

    /// <summary>Release name.</summary>
    public string Name { get; }
    /// <summary>Effective namespace.</summary>
    public string Namespace { get; }
    /// <summary>Selected active revision, or the prior tombstone for a history-only purge.</summary>
    public int Revision { get; }
    /// <summary>True when only previously retained history was purged.</summary>
    public bool HistoryOnly { get; }
    /// <summary>Whether uninstall saved a tombstone rather than purging history.</summary>
    public bool HistoryRetained => TombstoneRevision.HasValue;
    /// <summary>New tombstone revision whose save was acknowledged, if any.</summary>
    public int? TombstoneRevision { get; }
    /// <summary>Acknowledged resource deletes. Without a wait this does not confirm disappearance.</summary>
    public int DeletedCount { get; }
    /// <summary>Idempotent deletes that found the resource absent.</summary>
    public int AlreadyAbsentCount { get; }
    /// <summary>Entries skipped by the keep policy, not a count of verified live resources.</summary>
    public int RetainedCount { get; }
    /// <summary>History deletion acknowledgements, independent of resource deletes.</summary>
    public int PurgedRevisionCount { get; }
}
