using HelmSharp.Release;

namespace HelmSharp.Action;

internal static class ReleaseHistoryPolicy
{
    /// <summary>
    /// Determines whether the operation is an upgrade and which revision number to render/store.
    /// Retained uninstall history starts a new install but keeps the revision sequence.
    /// </summary>
    internal static (bool IsUpgrade, int Revision) ResolveReleaseRenderState(
        IReadOnlyCollection<HelmReleaseRecord> history)
    {
        if (history.Count == 0)
            return (false, 1);

        var latest = history.MaxBy(record => record.Revision)!;
        var isUpgrade = !string.Equals(latest.Status, "uninstalled", StringComparison.OrdinalIgnoreCase);
        var revision = latest.Revision + 1;
        return (isUpgrade, revision);
    }

    // Guards the single-active-operation invariant: a pending-* record means another
    // lifecycle is mid-flight and must not be interleaved with a new one.
    internal static bool HasActivePendingOperation(IReadOnlyCollection<HelmReleaseRecord> history)
    {
        var latest = history.MaxBy(record => record.Revision);
        return latest?.Status.StartsWith("pending-", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>
    /// Computes the labels stored on the new revision: upgrades inherit the latest revision's
    /// labels, then requested labels override them. Returns null when the result is empty.
    /// </summary>
    internal static Dictionary<string, string>? ResolveReleaseLabels(
        IReadOnlyCollection<HelmReleaseRecord> history,
        bool isUpgrade,
        IDictionary<string, string>? requestedLabels)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        if (isUpgrade)
        {
            var inherited = history.MaxBy(record => record.Revision)?.Labels;
            if (inherited is not null)
            {
                foreach (var (key, value) in inherited)
                    labels[key] = value;
            }
        }

        if (requestedLabels is not null)
        {
            foreach (var (key, value) in requestedLabels)
                labels[key] = value;
        }

        return labels.Count == 0 ? null : labels;
    }
}
