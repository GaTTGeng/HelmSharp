using HelmSharp.Kube;
using HelmSharp.Release;

namespace HelmSharp.Action;

/// <summary>A first deployment or a new install after retained uninstall history.</summary>
internal static class InstallOperation
{
    internal static IAsyncEnumerable<string> ExecuteAsync(
        DeploymentExecution deployment,
        Dictionary<string, object?> providedOverrides,
        CancellationToken operationToken)
    {
        if (deployment.ReuseValues)
        {
            deployment.Attempt?.Missing();
            throw new InvalidOperationException("ReuseValues requires an existing release.");
        }

        return deployment.RunAsync(
            providedOverrides,
            isUpgrade: false,
            static (applier, manifest, ns, token) => applier.ApplyAsync(manifest, ns, token),
            (applier, failed, output) => CleanUpAsync(deployment, applier, failed, output),
            operationToken);
    }

    private static async Task CleanUpAsync(
        DeploymentExecution deployment,
        KubernetesManifestApplier applier,
        HelmReleaseRecord failedRecord,
        List<string> output)
    {
        var ns = failedRecord.Namespace;
        var cleanedManifest = await ManifestRecovery.CleanUpInstallationAsync(
            applier, failedRecord.Manifest, ns, deployment.Attempt, output);
        // A fresh installation has no prior baseline to mask with deletion tombstones.
        failedRecord = failedRecord with
        {
            AppliedManifest = ManifestRecovery.RemoveCleanedDocuments(
                failedRecord.AppliedManifest ?? string.Empty, cleanedManifest, ns),
            UpdatedAt = DateTimeOffset.UtcNow
        };
        await ReleaseLifecycleCoordinator.SaveFailureEvidenceAsync(
            deployment.Store, failedRecord, deployment.Attempt);
    }
}
