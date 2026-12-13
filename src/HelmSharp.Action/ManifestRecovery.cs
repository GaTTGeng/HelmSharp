using HelmSharp.Kube;

namespace HelmSharp.Action;

/// <summary>Track the manifest subset acknowledged before failure or during compensation.</summary>
internal static class ManifestRecovery
{
    // Only fresh installs and retries without a deployed predecessor can remove the full
    // manifest. Each caller records the deleted subset according to its own history rules.
    internal static async Task<string> CleanUpInstallationAsync(
        KubernetesManifestApplier applier, string mainManifest, string ns,
        DeploymentAttempt? attempt, List<string> output)
    {
        var cleanedResources = new List<string>();
        try
        {
            await foreach (var resource in applier.DeleteAsync(mainManifest, ns, cancellationToken: CancellationToken.None))
            {
                output.Add($"Cleaned up {resource}");
                cleanedResources.Add(resource);
            }
            if (cleanedResources.Count > 0)
                attempt?.Recovered();
        }
        catch (Exception recoveryFailure)
        {
            attempt?.RecoveryFailed(recoveryFailure);
            output.Add("Unable to fully clean up resources from the failed installation.");
        }
        return GetSuccessfullyDeletedManifest(mainManifest, cleanedResources, ns);
    }

    internal static string GetSuccessfullyAppliedManifest(
        string manifest,
        IReadOnlyList<string> appliedResources,
        string defaultNamespace)
    {
        if (appliedResources.Count == 0)
            return string.Empty;

        var appliedDocuments = new List<string>(appliedResources.Count);
        var appliedIndex = 0;
        foreach (var document in KubernetesManifestApplier.SplitDocumentsPublic(manifest))
        {
            var identity = ManifestIdentity.Parse(document, defaultNamespace);
            if (identity is null)
                continue;

            // Applier progress names are yielded in manifest order, one for each successful
            // resource, so matching them identifies the exact successful documents before a failure.
            var namespacedDisplayName = identity.DisplayName;
            var clusterScopedDisplayName = $"{identity.Kind}/{identity.Name}";
            if (!string.Equals(appliedResources[appliedIndex], $"Applied {namespacedDisplayName}", StringComparison.Ordinal) &&
                !string.Equals(appliedResources[appliedIndex], $"Applied {clusterScopedDisplayName}", StringComparison.Ordinal))
                continue;

            appliedDocuments.Add(document);
            appliedIndex++;
            if (appliedIndex == appliedResources.Count)
                break;
        }

        return string.Join(Environment.NewLine + "---" + Environment.NewLine, appliedDocuments);
    }

    internal static string GetSuccessfullyDeletedManifest(
        string manifest,
        IReadOnlyList<string> deletedResources,
        string defaultNamespace)
    {
        var reverseManifest = string.Join(
            Environment.NewLine + "---" + Environment.NewLine,
            KubernetesManifestApplier.SplitDocumentsPublic(manifest).Reverse());
        return GetSuccessfullyAppliedManifest(
            reverseManifest,
            deletedResources.Select(resource => $"Applied {resource}").ToList(),
            defaultNamespace);
    }

    internal static string RemoveCleanedDocuments(string manifest, IReadOnlyCollection<string> cleanedResources, string defaultNamespace)
    {
        if (cleanedResources.Count == 0)
            return manifest;

        // Recovery metadata must no longer claim ownership of resources already deleted during cleanup.
        var cleanedNames = cleanedResources.ToHashSet(StringComparer.Ordinal);
        return string.Join(Environment.NewLine + "---" + Environment.NewLine,
            KubernetesManifestApplier.SplitDocumentsPublic(manifest).Where(document =>
            {
                var identity = ManifestIdentity.Parse(document, defaultNamespace);
                return identity is null ||
                       !cleanedNames.Contains(identity.DisplayName) &&
                       !cleanedNames.Contains($"{identity.Kind}/{identity.Name}");
            }));
    }

    internal static string RemoveCleanedDocuments(string manifest, string cleanedManifest, string defaultNamespace)
    {
        if (string.IsNullOrWhiteSpace(cleanedManifest))
            return manifest;

        var cleanedIdentities = KubernetesManifestApplier.SplitDocumentsPublic(cleanedManifest)
            .Select(document => ManifestIdentity.Parse(document, defaultNamespace))
            .Where(identity => identity is not null)
            .Select(identity => ManifestIdentityKey(identity!))
            .ToHashSet(StringComparer.Ordinal);
        return string.Join(Environment.NewLine + "---" + Environment.NewLine,
            KubernetesManifestApplier.SplitDocumentsPublic(manifest).Where(document =>
            {
                var identity = ManifestIdentity.Parse(document, defaultNamespace);
                return identity is null || !cleanedIdentities.Contains(ManifestIdentityKey(identity));
            }));
    }

    // Full identity: group/kind/namespace/name — distinguishes same-named resources across namespaces.
    internal static string ManifestIdentityKey(ManifestIdentity identity)
    {
        return $"{ManifestResourceTypeKey(identity)}/{identity.Namespace}/{identity.Name}";
    }

    // Group/kind key (empty group for core types). Scope is invariant across apiVersions of
    // the same group/kind, so this is the cache key for scope lookups.
    internal static string ManifestResourceTypeKey(ManifestIdentity identity)
    {
        var separator = identity.ApiVersion.IndexOf('/');
        var apiGroup = separator < 0 ? string.Empty : identity.ApiVersion[..separator];
        if (apiGroup == "extensions")
        {
            // These built-ins moved groups without changing stored object identity. Keep the
            // aliases limited to known kinds so custom resources cannot be mistaken as existing.
            apiGroup = identity.Kind switch
            {
                "Deployment" or "DaemonSet" or "ReplicaSet" => "apps",
                "Ingress" or "NetworkPolicy" => "networking.k8s.io",
                "PodSecurityPolicy" => "policy",
                _ => apiGroup
            };
        }

        return $"{apiGroup}/{identity.Kind}";
    }
}
