using HelmSharp.Chart;
using HelmSharp.Kube;
using HelmSharp.Release;
using static HelmSharp.Action.ManifestRecovery;
using static HelmSharp.Action.ReleaseLifecycleCoordinator;

namespace HelmSharp.Action;

/// <summary>
/// Existing-release policy, including a retry after a failed initial install.
/// Resolve the apply baseline only when the shared live stream reaches apply.
/// </summary>
internal static class UpgradeOperation
{
    internal static IAsyncEnumerable<string> ExecuteAsync(
        DeploymentExecution deployment,
        Dictionary<string, object?> providedOverrides,
        CancellationToken operationToken)
    {
        var overrides = ResolveUpgradeOverrides(deployment.History, deployment.ReuseValues, providedOverrides);
        return deployment.RunAsync(
            overrides,
            isUpgrade: true,
            ApplyUpgrade,
            (applier, failed, output) => RecoverUpgradeAsync(deployment, applier, failed, output),
            operationToken);

        IAsyncEnumerable<string> ApplyUpgrade(
            KubernetesManifestApplier applier, string manifest, string targetNamespace, CancellationToken token)
        {
            var previousManifest = ResolvePreviousManifestForUpgrade(deployment.History, targetNamespace);
            return previousManifest is null
                ? applier.ApplyAsync(manifest, targetNamespace, token)
                : applier.ApplyUpgradeAsync(manifest, previousManifest, targetNamespace, token);
        }
    }

    /// <summary>
    /// Resolves the user-supplied values overrides for an upgrade. With reuse-values, the last
    /// deployed revision's stored user values are used as the base and the provided overrides are
    /// merged on top; otherwise the provided overrides are used as-is.
    /// </summary>
    /// <exception cref="InvalidOperationException">Reuse-values was requested without an existing release.</exception>
    private static Dictionary<string, object?> ResolveUpgradeOverrides(
        IReadOnlyCollection<HelmReleaseRecord> history,
        bool reuseValues,
        Dictionary<string, object?> providedOverrides)
    {
        if (!reuseValues)
            return providedOverrides;

        var latest = history
            .Where(record => string.Equals(record.Status, "deployed", StringComparison.OrdinalIgnoreCase))
            .MaxBy(record => record.Revision)
            ?? history.MaxBy(record => record.Revision);
        if (latest is null)
            throw new InvalidOperationException("ReuseValues requires an existing release.");

        var result = HelmYaml.DeserializeDictionary(latest.ValuesYaml);
        MergeValues(result, providedOverrides);
        return result;
    }

    // Recursive map merge matching Helm's values coalescing: nested maps are merged key by
    // key, while scalars and lists from the source replace the target wholesale.
    private static void MergeValues(
        Dictionary<string, object?> target,
        IReadOnlyDictionary<string, object?> source)
    {
        foreach (var (key, value) in source)
        {
            if (target.TryGetValue(key, out var existing) &&
                existing is Dictionary<string, object?> targetMap &&
                value is Dictionary<string, object?> sourceMap)
            {
                MergeValues(targetMap, sourceMap);
                continue;
            }

            target[key] = value;
        }
    }

    // Upgrade-only recovery. If there is a deployed predecessor, never delete its resources.
    private static async Task RecoverUpgradeAsync(
        DeploymentExecution deployment,
        KubernetesManifestApplier applier,
        HelmReleaseRecord failedRecord,
        List<string> output)
    {
        var store = deployment.Store;
        var attempt = deployment.Attempt;
        var history = deployment.History;
        var mainManifest = failedRecord.Manifest;
        var ns = failedRecord.Namespace;
        var previous = history
            .Where(record => string.Equals(record.Status, "deployed", StringComparison.OrdinalIgnoreCase))
            .MaxBy(record => record.Revision);
        if (previous is not null)
        {
            var cleanedResources = new List<string>();
            var attemptedOnlyManifest = string.Empty;
            try
            {
                var priorEffectiveManifest = ResolvePreviousManifestForUpgrade(history, ns) ?? previous.Manifest;
                var currentAttemptOnly = await GetAttemptedOnlyManifestAsync(
                    applier,
                    previous.Manifest,
                    mainManifest,
                    ns,
                    CancellationToken.None);
                var earlierFailedAttemptOnly = await GetAttemptedOnlyManifestAsync(
                    applier,
                    previous.Manifest,
                    priorEffectiveManifest,
                    ns,
                    CancellationToken.None);
                attemptedOnlyManifest = MergeAppliedManifests(currentAttemptOnly, earlierFailedAttemptOnly, ns);
                if (!string.IsNullOrWhiteSpace(attemptedOnlyManifest))
                {
                    await foreach (var resource in applier.DeleteAsync(attemptedOnlyManifest, ns, cancellationToken: CancellationToken.None))
                    {
                        output.Add($"Removed failed-upgrade resource {resource}");
                        cleanedResources.Add(resource);
                    }
                    if (cleanedResources.Count > 0)
                        attempt?.Recovered();
                }
            }
            catch (Exception recoveryFailure)
            {
                attempt?.RecoveryFailed(recoveryFailure);
                output.Add("Unable to fully clean up resources from the failed upgrade.");
            }

            failedRecord = failedRecord with
            {
                AppliedManifest = RemoveCleanedDocuments(
                    failedRecord.AppliedManifest ?? string.Empty,
                    GetSuccessfullyDeletedManifest(attemptedOnlyManifest, cleanedResources, ns),
                    ns),
                DeletedManifest = MergeAppliedManifests(
                    failedRecord.DeletedManifest ?? string.Empty,
                    GetSuccessfullyDeletedManifest(attemptedOnlyManifest, cleanedResources, ns),
                    ns),
                UpdatedAt = DateTimeOffset.UtcNow
            };
            await SaveFailureEvidenceAsync(store, failedRecord, attempt);

            // Restoration is independent of failed-upgrade cleanup. In particular,
            // discovery for an API version removed by the attempted revision may
            // fail before re-applying the previous CRD can make that API available.
            if (deployment.Atomic)
            {
                var restoredResources = new List<string>();
                var restorationManifest = ConvertRestorationApiVersions(
                    previous.Manifest,
                    mainManifest,
                    ns);
                var priorEffectiveManifest = ConvertRestorationApiVersions(
                    ResolvePreviousManifestForUpgrade(history, ns) ?? string.Empty,
                    mainManifest,
                    ns);
                var restorationBaseline = ComposeAtomicRestorationBaseline(
                    restorationManifest,
                    priorEffectiveManifest,
                    failedRecord.AppliedManifest ?? string.Empty,
                    ns);
                try
                {
                    // Only documents confirmed applied by the failed revision belong on
                    // the old side of the rollback merge; untouched resources use their
                    // deployed document as both baseline and desired state.
                    await foreach (var resource in applier.ApplyUpgradeAsync(
                                       restorationManifest,
                                       restorationBaseline,
                                       ns,
                                       CancellationToken.None))
                    {
                        output.Add($"Restored {resource}");
                        restoredResources.Add($"Applied {resource}");
                    }
                    if (restoredResources.Count > 0)
                        attempt?.Recovered();
                }
                catch (Exception recoveryFailure)
                {
                    attempt?.RecoveryFailed(recoveryFailure);
                    output.Add("Unable to fully restore the previous deployed revision.");
                }

                // Record any confirmed restoration so a later retry overlays the actual
                // recovered subset after earlier failed revisions in its merge baseline.
                failedRecord = failedRecord with
                {
                    AppliedManifest = MergeAppliedManifests(
                        failedRecord.AppliedManifest ?? string.Empty,
                        GetSuccessfullyAppliedManifest(previous.Manifest, restoredResources, ns),
                        ns),
                    DeletedManifest = RemoveCleanedDocuments(
                        failedRecord.DeletedManifest ?? string.Empty,
                        GetSuccessfullyAppliedManifest(previous.Manifest, restoredResources, ns),
                        ns),
                    UpdatedAt = DateTimeOffset.UtcNow
                };
                await SaveRestorationEvidenceAsync(store, failedRecord, attempt);
            }
        }
        else
        {
            // A retry after a failed initial install has a revision history but no
            // deployed predecessor. Its resources belong solely to failed attempts.
            var cleanedManifest = await CleanUpInstallationAsync(applier, mainManifest, ns, attempt, output);
            failedRecord = failedRecord with
            {
                AppliedManifest = RemoveCleanedDocuments(
                    failedRecord.AppliedManifest ?? string.Empty,
                    cleanedManifest,
                    ns),
                DeletedManifest = MergeAppliedManifests(
                    failedRecord.DeletedManifest ?? string.Empty,
                    cleanedManifest,
                    ns),
                UpdatedAt = DateTimeOffset.UtcNow
            };
            await SaveFailureEvidenceAsync(store, failedRecord, attempt);
        }
    }
}
