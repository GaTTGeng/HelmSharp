using HelmSharp.Release;

namespace HelmSharp.Action;

/// <summary>
/// Terminal writes for live deployments. The caller owns the store and chooses recovery;
/// a failed save must never turn the failed operation into a successful one.
/// </summary>
internal static class ReleaseLifecycleCoordinator
{
    internal static async Task SaveDeployedAsync(
        HelmReleaseStore store, HelmReleaseRecord releaseRecord, DeploymentAttempt? attempt,
        CancellationToken operationToken)
    {
        await store.SaveAsync(releaseRecord, operationToken);
        attempt?.Saved();
    }

    internal static async Task<HelmReleaseRecord> RecordFailureAsync(
        HelmReleaseStore store, HelmReleaseRecord attemptedRecord, DeploymentAttempt? attempt,
        Exception error, bool isUpgrade, string? appliedManifest)
    {
        attempt?.FailedStep(error);
        var failedRecord = attemptedRecord with
        {
            Status = "failed",
            UpdatedAt = DateTimeOffset.UtcNow,
            Description = $"{(isUpgrade ? "Upgrade" : "Install")} failed: {error.Message}",
            AppliedManifest = appliedManifest ?? string.Empty
        };

        await SaveFailureEvidenceAsync(store, failedRecord, attempt);
        return failedRecord;
    }

    internal static Task SaveFailureEvidenceAsync(
        HelmReleaseStore store, HelmReleaseRecord failedRecord, DeploymentAttempt? attempt)
        => TrySaveFailureEvidenceAsync(store, failedRecord, attempt);

    internal static async Task SaveRestorationEvidenceAsync(
        HelmReleaseStore store, HelmReleaseRecord failedRecord, DeploymentAttempt? attempt)
    {
        // Only restoration evidence gets the existing second attempt. A transient write
        // failure must not leave the pre-restoration baseline durable after a live change.
        if (!await TrySaveFailureEvidenceAsync(store, failedRecord, attempt))
            await SaveFailureEvidenceAsync(store, failedRecord, attempt);
    }

    private static async Task<bool> TrySaveFailureEvidenceAsync(
        HelmReleaseStore store, HelmReleaseRecord failedRecord, DeploymentAttempt? attempt)
    {
        try
        {
            // Do not use the caller's cancellation token here: a cancellation is itself
            // lifecycle evidence that must remain inspectable.
            await store.SaveAsync(failedRecord, CancellationToken.None);
            attempt?.Saved();
            return true;
        }
        catch (Exception saveFailure)
        {
            attempt?.SaveFailed(saveFailure);
            // Preserve the operation error; storage failures cannot safely replace it.
            return false;
        }
    }

    // Marks every previously deployed revision as superseded so history retains exactly one
    // deployed revision (Helm's single-active-revision invariant).
    internal static async Task SupersedeDeployedReleasesAsync(
        HelmReleaseStore store,
        IEnumerable<HelmReleaseRecord> history,
        CancellationToken cancellationToken)
    {
        foreach (var record in history.Where(record =>
                     string.Equals(record.Status, "deployed", StringComparison.OrdinalIgnoreCase)))
        {
            await store.MarkStatusAsync(record, "superseded", cancellationToken);
        }
    }

    /// <summary>
    /// Deletes old release records beyond the max history limit.
    /// </summary>
    internal static async Task PruneOldReleasesAsync(
        HelmReleaseStore store,
        string releaseName,
        string ns,
        int maxHistory,
        CancellationToken ct)
    {
        var history = await store.HistoryAsync(releaseName, ns, ct);
        var toPrune = history
            .OrderByDescending(x => x.Revision)
            .Skip(maxHistory)
            .ToList();

        foreach (var old in toPrune)
        {
            try
            {
                await store.DeleteAsync(old, ct);
            }
            catch
            {
                // Best effort pruning
            }
        }
    }
}
