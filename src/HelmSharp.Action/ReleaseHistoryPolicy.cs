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
}
