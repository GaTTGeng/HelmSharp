using HelmSharp.Chart;
using HelmSharp.Kube;
using HelmSharp.Release;
using k8s.Autorest;

namespace HelmSharp.Action;

/// <summary>Track the manifest subset acknowledged before failure or during compensation.</summary>
internal static class ManifestRecovery
{
    /// <summary>
    /// Splits a manifest into deletable documents and resources annotated
    /// <c>helm.sh/resource-policy: keep</c> (returned separately so they are never deleted).
    /// Documents without a parseable identity are kept in the deletable set.
    /// </summary>
    internal static (string Manifest, IReadOnlyList<string> KeptResources) FilterManifestForDeletion(
        string manifest,
        string defaultNamespace)
    {
        var keptResources = new List<string>();
        var deletableDocuments = KubernetesManifestApplier.SplitDocumentsPublic(manifest)
            .Where(document =>
            {
                var identity = ManifestIdentity.Parse(document, defaultNamespace);
                if (identity is null)
                    return true;

                var parsed = HelmYaml.DeserializeDictionary(document);
                if (!parsed.TryGetValue("metadata", out var metadataObject) ||
                    metadataObject is not IDictionary<string, object?> metadata ||
                    !metadata.TryGetValue("annotations", out var annotationsObject) ||
                    annotationsObject is not IDictionary<string, object?> annotations ||
                    !annotations.TryGetValue("helm.sh/resource-policy", out var policy) ||
                    !string.Equals(Convert.ToString(policy), "keep", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                keptResources.Add(identity.DisplayName);
                return false;
            });

        return (
            string.Join(Environment.NewLine + "---" + Environment.NewLine, deletableDocuments),
            keptResources);
    }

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

    internal static string? ResolvePreviousManifestForUpgrade(
        IReadOnlyCollection<HelmReleaseRecord> history,
        string defaultNamespace)
    {
        var previousRecord = history
            .Where(record => string.Equals(record.Status, "deployed", StringComparison.OrdinalIgnoreCase))
            .MaxBy(record => record.Revision);

        var failedRevisions = history
            .Where(record => (previousRecord is null || record.Revision > previousRecord.Revision) &&
                             string.Equals(record.Status, "failed", StringComparison.OrdinalIgnoreCase) &&
                             (record.AppliedManifest is not null || record.DeletedManifest is not null))
            .OrderBy(record => record.Revision)
            .ToList();
        if (failedRevisions.Count == 0)
            return previousRecord?.Manifest;

        // Failed lifecycle attempts may each apply a different prefix of resources before failing.
        // Overlay their known successes in revision order; later attempts win per identity,
        // while resources never reached by any attempt retain the deployed baseline, if present.
        var documentsByIdentity = KubernetesManifestApplier.SplitDocumentsPublic(previousRecord?.Manifest ?? string.Empty)
            .Select(document => (Document: document, Identity: ManifestIdentity.Parse(document, defaultNamespace)))
            .Where(item => item.Identity is not null)
            .GroupBy(item => ManifestIdentityKey(item.Identity!), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last().Document, StringComparer.Ordinal);
        foreach (var failedRevision in failedRevisions)
        {
            foreach (var document in KubernetesManifestApplier.SplitDocumentsPublic(failedRevision.DeletedManifest ?? string.Empty))
            {
                var identity = ManifestIdentity.Parse(document, defaultNamespace);
                if (identity is not null)
                    documentsByIdentity.Remove(ManifestIdentityKey(identity));
            }

            foreach (var document in KubernetesManifestApplier.SplitDocumentsPublic(failedRevision.AppliedManifest ?? string.Empty))
            {
                var identity = ManifestIdentity.Parse(document, defaultNamespace);
                if (identity is not null)
                    documentsByIdentity[ManifestIdentityKey(identity)] = document;
            }
        }

        return string.Join(Environment.NewLine + "---" + Environment.NewLine, documentsByIdentity.Values);
    }

    /// <summary>
    /// Returns the documents present in <paramref name="attemptedManifest"/> but absent from
    /// <paramref name="previousManifest"/>, compared by full identity (group/kind/namespace/name).
    /// Used to delete only the resources a failed upgrade introduced.
    /// </summary>
    internal static string GetAttemptedOnlyManifest(string previousManifest, string attemptedManifest, string defaultNamespace)
    {
        var previousIdentities = KubernetesManifestApplier.SplitDocumentsPublic(previousManifest)
            .Select(document => ManifestIdentity.Parse(document, defaultNamespace))
            .Where(identity => identity is not null)
            .Select(identity => ManifestIdentityKey(identity!))
            .ToHashSet(StringComparer.Ordinal);

        var attemptedOnly = KubernetesManifestApplier.SplitDocumentsPublic(attemptedManifest)
            .Where(document =>
            {
                var identity = ManifestIdentity.Parse(document, defaultNamespace);
                return identity is not null && !previousIdentities.Contains(ManifestIdentityKey(identity));
            });

        return string.Join(Environment.NewLine + "---" + Environment.NewLine, attemptedOnly);
    }

    /// <summary>
    /// Scope-aware variant of <see cref="GetAttemptedOnlyManifest"/>. A document counts as
    /// attempted-only when the previous revision has no resource with the same canonical group/kind/name;
    /// when names collide across namespaces, cluster-scoped resources are treated as the same
    /// object while namespaced ones in a different namespace are kept. Scope resolution falls
    /// back to API discovery for CRDs (see <see cref="ResolveResourceScopeAsync"/>).
    /// </summary>
    internal static async Task<string> GetAttemptedOnlyManifestAsync(
        KubernetesManifestApplier applier,
        string previousManifest,
        string attemptedManifest,
        string defaultNamespace,
        CancellationToken cancellationToken)
    {
        var previousDocuments = KubernetesManifestApplier.SplitDocumentsPublic(previousManifest)
            .Select(document => (Document: document, Identity: ManifestIdentity.Parse(document, defaultNamespace)))
            .Where(item => item.Identity is not null)
            .Select(item => (item.Document, Identity: item.Identity!))
            .ToList();
        var scopeCache = new Dictionary<string, bool>(StringComparer.Ordinal);

        // Three-way match per attempted document: no same-type/name candidate means it is
        // new; an exact full-identity hit means it already existed; otherwise the name
        // collides across namespaces and scope decides (see ResolveResourceScopeAsync).
        var attemptedOnly = new List<string>();
        foreach (var document in KubernetesManifestApplier.SplitDocumentsPublic(attemptedManifest))
        {
            var identity = ManifestIdentity.Parse(document, defaultNamespace);
            if (identity is null)
                continue;

            var candidates = previousDocuments
                .Where(item => string.Equals(
                    ManifestResourceKey(item.Identity),
                    ManifestResourceKey(identity),
                    StringComparison.Ordinal))
                .ToList();
            if (candidates.Count == 0)
            {
                attemptedOnly.Add(document);
                continue;
            }

            if (candidates.Any(candidate => string.Equals(
                    ManifestIdentityKey(candidate.Identity),
                    ManifestIdentityKey(identity),
                    StringComparison.Ordinal)))
            {
                continue;
            }

            var namespaced = await ResolveResourceScopeAsync(
                applier,
                candidates.Append((document, identity)),
                defaultNamespace,
                scopeCache,
                cancellationToken);
            if (namespaced is not false)
                attemptedOnly.Add(document);
        }

        return string.Join(Environment.NewLine + "---" + Environment.NewLine, attemptedOnly);
    }

    /// <summary>
    /// Resolves whether a resource type is namespaced: a known typed scope first, otherwise
    /// API discovery against the cluster. Results are cached per group/kind. Returns null when
    /// scope cannot be determined (caller then conservatively keeps the document).
    /// </summary>
    private static async Task<bool?> ResolveResourceScopeAsync(
        KubernetesManifestApplier applier,
        IEnumerable<(string Document, ManifestIdentity Identity)> documents,
        string defaultNamespace,
        Dictionary<string, bool> scopeCache,
        CancellationToken cancellationToken)
    {
        foreach (var (document, identity) in documents)
        {
            var resourceKey = ManifestResourceTypeKey(identity);
            if (scopeCache.TryGetValue(resourceKey, out var cachedScope))
                return cachedScope;

            if (KubernetesManifestApplier.TryGetTypedResourceScope(identity, out var typedScope))
            {
                scopeCache[resourceKey] = typedScope;
                return typedScope;
            }

            try
            {
                var resolved = await applier.ResolveIdentityAsync(document, defaultNamespace, cancellationToken);
                if (resolved is null)
                    continue;

                var namespaced = !string.IsNullOrWhiteSpace(resolved.Namespace);
                scopeCache[resourceKey] = namespaced;
                return namespaced;
            }
            catch (KubernetesResourceOperationException ex)
                when (ex.InnerException is KubernetesApiResourceNotFoundException ||
                      ex.InnerException is HttpOperationException { Response.StatusCode: System.Net.HttpStatusCode.NotFound })
            {
                // A stored revision can reference an API version that its current CRD no longer serves.
                // Resource scope is invariant across versions, so try another document for this type.
            }
        }

        return null;
    }

    internal static string MergeAppliedManifests(string existingManifest, string replacementManifest, string defaultNamespace)
    {
        var documentsByIdentity = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var document in KubernetesManifestApplier.SplitDocumentsPublic(existingManifest)
                     .Concat(KubernetesManifestApplier.SplitDocumentsPublic(replacementManifest)))
        {
            var identity = ManifestIdentity.Parse(document, defaultNamespace);
            if (identity is not null)
                documentsByIdentity[ManifestIdentityKey(identity)] = document;
        }

        return string.Join(Environment.NewLine + "---" + Environment.NewLine, documentsByIdentity.Values);
    }

    internal static string ConvertRestorationApiVersions(
        string previousManifest,
        string attemptedManifest,
        string defaultNamespace)
    {
        var attemptedVersionsByIdentity = KubernetesManifestApplier.SplitDocumentsPublic(attemptedManifest)
            .Select(document => (Document: document, Identity: ManifestIdentity.Parse(document, defaultNamespace)))
            .Where(item => item.Identity is not null)
            .GroupBy(item => ManifestIdentityKey(item.Identity!), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last().Identity!.ApiVersion, StringComparer.Ordinal);

        var restorationDocuments = new List<string>();
        foreach (var document in KubernetesManifestApplier.SplitDocumentsPublic(previousManifest))
        {
            var identity = ManifestIdentity.Parse(document, defaultNamespace);
            if (identity is null)
            {
                restorationDocuments.Add(document);
                continue;
            }

            attemptedVersionsByIdentity.TryGetValue(ManifestIdentityKey(identity), out var apiVersion);
            apiVersion ??= KubernetesManifestSchemaConverter.GetCanonicalApiVersion(identity);
            if (apiVersion is null || string.Equals(identity.ApiVersion, apiVersion, StringComparison.Ordinal))
            {
                restorationDocuments.Add(document);
                continue;
            }

            // Keep the previous chart's desired fields while routing only known schema
            // migrations through a served API version. Unknown conversions keep their
            // original document rather than submitting it under a potentially invalid schema.
            restorationDocuments.Add(KubernetesManifestSchemaConverter.TryConvertToApiVersion(document, identity, apiVersion, out var convertedDocument)
                ? convertedDocument
                : document);
        }

        return string.Join(Environment.NewLine + "---" + Environment.NewLine, restorationDocuments);
    }

    internal static string ComposeAtomicRestorationBaseline(
        string restorationManifest,
        string priorEffectiveManifest,
        string appliedManifest,
        string defaultNamespace)
        => MergeAppliedManifests(
            string.IsNullOrWhiteSpace(priorEffectiveManifest) ? restorationManifest : priorEffectiveManifest,
            appliedManifest,
            defaultNamespace);

    // Type + name without namespace — used to find candidates before scope disambiguation.
    private static string ManifestResourceKey(ManifestIdentity identity)
        => $"{ManifestResourceTypeKey(identity)}/{identity.Name}";
}
