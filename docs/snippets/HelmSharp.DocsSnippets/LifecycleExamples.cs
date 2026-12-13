using HelmSharp.Action;

namespace HelmSharp.DocsSnippets;

public static class LifecycleExamples
{
    // #region rollback
    public static async Task<HelmOperationResult<HelmRollback>> RestoreAsync(
        HelmClient client, string name, string ns, CancellationToken ct)
    {
        var result = await client.RollbackResultAsync(new HelmRollbackRequest
        {
            ReleaseName = name, Namespace = ns, Revision = 0, Wait = false
        }, ct);

        if (result.Value is { } rollback)
            Console.WriteLine($"Source: {rollback.TargetRevision}, deployed: {rollback.Revision}");
        else
            Console.WriteLine($"Check history: {result.ClusterMutation}, reservation recovery: {result.Evidence?.Recovery}");

        return result;
    }
    // #endregion rollback

    // #region remove
    public static async Task<HelmOperationResult<HelmRemoval>> RemoveAsync(
        HelmClient client, string name, string ns, CancellationToken ct)
    {
        var result = await client.UninstallResultAsync(new HelmUninstallRequest
        {
            ReleaseName = name, Namespace = ns, KeepHistory = true, Wait = true
        }, ct);

        if (result.Value is { } removal)
            Console.WriteLine($"Tombstone: {removal.TombstoneRevision}, kept: {removal.RetainedCount}");
        else
            foreach (var issue in result.Diagnostics)
                Console.WriteLine($"{issue.Phase}: {issue.Code}");

        return result;
    }
    // #endregion remove
}
