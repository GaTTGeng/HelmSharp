using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using HelmSharp.Action;
using HelmSharp.Chart;
using HelmSharp.Kube;
using HelmSharp.Release;
using k8s;

namespace HelmSharp.Tests;

/// <summary>Regression coverage for retries after a lifecycle changed resources before failing.</summary>
public sealed class FailedUpgradeBaselineTests : IDisposable
{
    private readonly string _tempDirectory = Path.Combine(
        Path.GetTempPath(), "helmsharp-failed-upgrade-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void ResolvePreviousManifestForUpgrade_AppliesDeletionTombstonesFromLaterFailedRevision()
    {
        const string baseline = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: created-by-failed-chart
            data:
              value: deployed
            """;
        const string failedApplied = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: created-by-failed-chart
            data:
              value: failed
            """;
        var history = new[]
        {
            new HelmReleaseRecord { Revision = 1, Status = "deployed", Manifest = baseline },
            new HelmReleaseRecord { Revision = 2, Status = "failed", AppliedManifest = failedApplied },
            new HelmReleaseRecord { Revision = 3, Status = "failed", AppliedManifest = string.Empty, DeletedManifest = failedApplied }
        };

        var resolved = ManifestRecovery.ResolvePreviousManifestForUpgrade(history, "test-ns");

        Assert.DoesNotContain("created-by-failed-chart", resolved, StringComparison.Ordinal);
    }

    [Fact]
    public void ResolvePreviousManifestForUpgrade_KeepsLastDeployedDuplicateDocument()
    {
        const string baseline = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: duplicated
            data:
              value: first
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: duplicated
            data:
              value: last
            """;
        const string failedApplied = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: recovered-resource
            data:
              value: recovered
            """;
        var history = new[]
        {
            new HelmReleaseRecord { Revision = 1, Status = "deployed", Manifest = baseline },
            new HelmReleaseRecord { Revision = 2, Status = "failed", AppliedManifest = failedApplied }
        };

        var resolved = ManifestRecovery.ResolvePreviousManifestForUpgrade(history, "test-ns");

        Assert.Contains("value: last", resolved, StringComparison.Ordinal);
        Assert.Contains("name: recovered-resource", resolved, StringComparison.Ordinal);
        Assert.DoesNotContain("value: first", resolved, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task UpgradeInstallStreamAsync_PartialFailure_RetryRestoresOnlyResourcesAppliedByFailedAttempt(bool atomic, bool failRestoration)
    {
        var chartDirectory = Path.Combine(_tempDirectory, "retry-chart");
        Directory.CreateDirectory(Path.Combine(chartDirectory, "templates"));
        await File.WriteAllTextAsync(Path.Combine(chartDirectory, "Chart.yaml"), "apiVersion: v2\nname: retry-chart\nversion: 0.1.0\n");
        await File.WriteAllTextAsync(Path.Combine(chartDirectory, "values.yaml"), "value: A\n");
        await File.WriteAllTextAsync(Path.Combine(chartDirectory, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: retry-state
            data:
              value: {{ .Values.value | quote }}
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: unattempted-state
            data:
              value: {{ .Values.value | quote }}
            """);

        var state = new ClusterState();
        var client = new HelmClient(
            new TestOptionsProvider(),
            (_, _, _, _) => Task.FromResult(new Kubernetes(
                new KubernetesClientConfiguration { Host = "https://helmsharp.test", SkipTlsVerify = true },
                new ClusterHandler(state))));

        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "retry-baseline",
            Chart = chartDirectory
        }));
        Assert.Equal("A", ReadValue(state.ConfigMaps["retry-state"]));
        Assert.Equal("A", ReadValue(state.ConfigMaps["unattempted-state"]));

        var liveConfigMap = JsonNode.Parse(state.ConfigMaps["retry-state"])!;
        liveConfigMap["data"]!["operator-only"] = "preserve-me";
        state.ConfigMaps["retry-state"] = liveConfigMap.ToJsonString();
        var unattemptedConfigMap = JsonNode.Parse(state.ConfigMaps["unattempted-state"])!;
        unattemptedConfigMap["data"]!["operator-only"] = "preserve-unattempted";
        state.ConfigMaps["unattempted-state"] = unattemptedConfigMap.ToJsonString();

        state.ConfigMapWriteFailuresToSkip["unattempted-state"] = 0;
        if (atomic)
        {
            if (failRestoration)
                state.ConfigMapWriteFailuresToSkip["retry-state"] = 1;
            state.ReleaseSecretReplaceFailuresRemaining = 1;
        }
        await Assert.ThrowsAsync<KubernetesResourceOperationException>(() => DrainAsync(client.UpgradeInstallStreamAsync(
            new HelmUpgradeInstallRequest
            {
                ReleaseName = "retry-baseline",
                Chart = chartDirectory,
                Atomic = atomic,
                ValuesContent = "value: B\n"
            })));
        Assert.Equal(atomic && !failRestoration ? "A" : "B", ReadValue(state.ConfigMaps["retry-state"]));
        Assert.Equal("A", ReadValue(state.ConfigMaps["unattempted-state"]));
        Assert.Equal("preserve-me", ReadDataValue(state.ConfigMaps["retry-state"], "operator-only"));
        Assert.Equal("preserve-unattempted", ReadDataValue(state.ConfigMaps["unattempted-state"], "operator-only"));
        if (atomic && !failRestoration)
        {
            var failedRevisionSecret = state.Secrets["sh.helm.release.v1.retry-baseline.v2"];
            var encodedRelease = JsonDocument.Parse(failedRevisionSecret).RootElement
                .GetProperty("data").GetProperty("release").GetString()!;
            var failedRecord = HelmV3ReleaseCodec.Decode(Encoding.UTF8.GetString(Convert.FromBase64String(encodedRelease)));
            Assert.True(
                (failedRecord.AppliedManifest ?? string.Empty).Contains("value: \"A\"", StringComparison.Ordinal),
                failedRecord.AppliedManifest);
        }

        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "retry-baseline",
            Chart = chartDirectory,
            ValuesContent = "value: A\n"
        }));

        Assert.Equal("A", ReadValue(state.ConfigMaps["retry-state"]));
        Assert.Equal("A", ReadValue(state.ConfigMaps["unattempted-state"]));
        Assert.Equal("preserve-me", ReadDataValue(state.ConfigMaps["retry-state"], "operator-only"));
        Assert.Equal("preserve-unattempted", ReadDataValue(state.ConfigMaps["unattempted-state"], "operator-only"));
    }

    [Fact]
    public async Task UpgradeInstallStreamAsync_PartialInitialInstallFailure_RetryPreservesLiveOnlyFields()
    {
        var chartDirectory = Path.Combine(_tempDirectory, "partial-install-chart");
        Directory.CreateDirectory(Path.Combine(chartDirectory, "templates"));
        await File.WriteAllTextAsync(Path.Combine(chartDirectory, "Chart.yaml"), "apiVersion: v2\nname: partial-install-chart\nversion: 0.1.0\n");
        await File.WriteAllTextAsync(Path.Combine(chartDirectory, "values.yaml"), "value: A\n");
        await File.WriteAllTextAsync(Path.Combine(chartDirectory, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: applied-before-failure
            data:
              value: {{ .Values.value | quote }}
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: fails-first-install
            data:
              value: {{ .Values.value | quote }}
            """);

        var state = new ClusterState();
        var client = new HelmClient(
            new TestOptionsProvider(),
            (_, _, _, _) => Task.FromResult(new Kubernetes(
                new KubernetesClientConfiguration { Host = "https://helmsharp.test", SkipTlsVerify = true },
                new ClusterHandler(state))));
        state.ConfigMapWriteFailuresToSkip["fails-first-install"] = 0;

        await Assert.ThrowsAsync<KubernetesResourceOperationException>(() => DrainAsync(client.UpgradeInstallStreamAsync(
            new HelmUpgradeInstallRequest
            {
                ReleaseName = "partial-install-retry",
                Chart = chartDirectory
            })));

        var liveConfigMap = JsonNode.Parse(state.ConfigMaps["applied-before-failure"])!;
        liveConfigMap["data"]!["operator-only"] = "preserve-me";
        state.ConfigMaps["applied-before-failure"] = liveConfigMap.ToJsonString();

        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "partial-install-retry",
            Chart = chartDirectory,
            ValuesContent = "value: B\n"
        }));

        Assert.Equal("B", ReadValue(state.ConfigMaps["applied-before-failure"]));
        Assert.Equal("preserve-me", ReadDataValue(state.ConfigMaps["applied-before-failure"], "operator-only"));
        Assert.Equal("B", ReadValue(state.ConfigMaps["fails-first-install"]));
    }

    [Fact]
    public async Task ApplyAsync_ReportsResourceWhenWriteCommittedBeforeResponseFailure()
    {
        var state = new ClusterState();
        var applier = new KubernetesManifestApplier(
            new Kubernetes(
                new KubernetesClientConfiguration { Host = "https://helmsharp.test", SkipTlsVerify = true },
                new ClusterHandler(state)),
            "helmsharp-test");
        const string manifest = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: ambiguous-write
              namespace: test-ns
            data:
              value: committed
            """;

        await DrainAsync(applier.ApplyAsync(manifest, "test-ns"));
        state.ConfigMapWriteFailuresAfterCommit.Add("ambiguous-write");
        var progress = new List<string>();

        await Assert.ThrowsAsync<KubernetesResourceOperationException>(async () =>
        {
            await foreach (var resource in applier.ApplyAsync(manifest.Replace("committed", "updated", StringComparison.Ordinal), "test-ns"))
                progress.Add(resource);
        });

        Assert.Equal(["ConfigMap/test-ns/ambiguous-write"], progress);
        Assert.Equal("updated", ReadValue(state.ConfigMaps["ambiguous-write"]));
    }

    [Fact]
    public async Task ApplyAsync_DoesNotReportResourceWhenOnlyConcurrentReadbackChangesResourceVersion()
    {
        var state = new ClusterState();
        var applier = new KubernetesManifestApplier(
            new Kubernetes(
                new KubernetesClientConfiguration { Host = "https://helmsharp.test", SkipTlsVerify = true },
                new ClusterHandler(state)),
            "helmsharp-test");
        const string manifest = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: ambiguous-write
              namespace: test-ns
            data:
              value: before
            """;

        await DrainAsync(applier.ApplyAsync(manifest, "test-ns"));
        state.ConfigMapWriteFailuresWithConcurrentVersionUpdate.Add("ambiguous-write");
        var progress = new List<string>();

        await Assert.ThrowsAsync<KubernetesResourceOperationException>(async () =>
        {
            await foreach (var resource in applier.ApplyAsync(
                             manifest.Replace("before", "requested", StringComparison.Ordinal),
                             "test-ns"))
            {
                progress.Add(resource);
            }
        });

        Assert.Empty(progress);
        Assert.Equal("before", ReadValue(state.ConfigMaps["ambiguous-write"]));
    }

    [Fact]
    public async Task ApplyAsync_DoesNotReportResourceWhenAmbiguousCreateFindsAnotherActorsObject()
    {
        var state = new ClusterState();
        var applier = new KubernetesManifestApplier(
            new Kubernetes(
                new KubernetesClientConfiguration { Host = "https://helmsharp.test", SkipTlsVerify = true },
                new ClusterHandler(state)),
            "helmsharp-test");
        const string manifest = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: ambiguous-create
              namespace: test-ns
            data:
              value: requested
            """;
        state.ConfigMapCreateFailuresWithForeignObject.Add("ambiguous-create");
        var progress = new List<string>();

        await Assert.ThrowsAsync<KubernetesResourceOperationException>(async () =>
        {
            await foreach (var resource in applier.ApplyAsync(manifest, "test-ns"))
                progress.Add(resource);
        });

        Assert.Empty(progress);
        Assert.Equal("concurrent", ReadValue(state.ConfigMaps["ambiguous-create"]));
    }

    [Fact]
    public void GetSuccessfullyAppliedManifest_MatchesClusterScopedProgressName()
    {
        const string manifest = """
            apiVersion: example.com/v1
            kind: ClusterSetting
            metadata:
              name: shared
              namespace: ignored-by-cluster-scope
            spec:
              mode: enabled
            """;

        var applied = ManifestRecovery.GetSuccessfullyAppliedManifest(
            manifest,
            ["Applied ClusterSetting/shared"],
            "test-ns");

        Assert.Contains("kind: ClusterSetting", applied, StringComparison.Ordinal);
        Assert.Contains("mode: enabled", applied, StringComparison.Ordinal);
    }

    [Fact]
    public void RemoveCleanedDocuments_MatchesFullApiGroupIdentity()
    {
        const string manifest = """
            apiVersion: first.example/v1
            kind: Widget
            metadata:
              name: shared
              namespace: test-ns
            spec:
              value: first
            ---
            apiVersion: second.example/v1
            kind: Widget
            metadata:
              name: shared
              namespace: test-ns
            spec:
              value: second
            """;
        const string firstDeleted = """
            apiVersion: first.example/v1
            kind: Widget
            metadata:
              name: shared
              namespace: test-ns
            spec:
              value: first
            """;

        var deletedDuringReverseTraversal = ManifestRecovery.GetSuccessfullyDeletedManifest(
            manifest,
            ["Widget/test-ns/shared"],
            "test-ns");
        Assert.Contains("second.example/v1", deletedDuringReverseTraversal, StringComparison.Ordinal);

        var remaining = ManifestRecovery.RemoveCleanedDocuments(manifest, firstDeleted, "test-ns");

        Assert.DoesNotContain("first.example/v1", remaining, StringComparison.Ordinal);
        Assert.Contains("second.example/v1", remaining, StringComparison.Ordinal);
        Assert.Contains("value: second", remaining, StringComparison.Ordinal);
    }

    [Fact]
    public void ConvertRestorationApiVersions_UsesAttemptedVersionAndPreviousDesiredFields()
    {
        const string previousManifest = """
            apiVersion: extensions/v1beta1
            kind: Ingress
            metadata:
              name: portal
            spec:
              rules:
                - host: portal.example.com
                  http:
                    paths:
                      - path: /
                        backend:
                          serviceName: portal
                          servicePort: 8080
            """;
        const string attemptedManifest = """
            apiVersion: networking.k8s.io/v1
            kind: Ingress
            metadata:
              name: portal
            spec:
              defaultBackend:
                resource:
                  apiGroup: example.com
                  kind: StorageBucket
                  name: current
            """;

        var restorationManifest = ManifestRecovery.ConvertRestorationApiVersions(
            previousManifest,
            attemptedManifest,
            "test-ns");
        var baselineManifest = ManifestRecovery.ComposeAtomicRestorationBaseline(restorationManifest, string.Empty, string.Empty, "test-ns");
        var restored = HelmYaml.DeserializeDictionary(baselineManifest);

        Assert.Equal("networking.k8s.io/v1", HelmYaml.GetString(restored, "apiVersion"));
        var spec = Assert.IsType<Dictionary<string, object?>>(restored["spec"]);
        var rules = Assert.IsType<List<object?>>(spec["rules"]);
        var rule = Assert.IsType<Dictionary<string, object?>>(rules[0]);
        var http = Assert.IsType<Dictionary<string, object?>>(rule["http"]);
        var paths = Assert.IsType<List<object?>>(http["paths"]);
        var path = Assert.IsType<Dictionary<string, object?>>(paths[0]);
        Assert.Equal("ImplementationSpecific", HelmYaml.GetString(path, "pathType"));
        var backend = Assert.IsType<Dictionary<string, object?>>(path["backend"]);
        var service = Assert.IsType<Dictionary<string, object?>>(backend["service"]);
        Assert.Equal("portal", HelmYaml.GetString(service, "name"));
        var port = Assert.IsType<Dictionary<string, object?>>(service["port"]);
        Assert.Equal(8080L, port["number"]);
        Assert.False(spec.ContainsKey("defaultBackend"));
    }

    [Fact]
    public void ComposeAtomicRestorationBaseline_IncludesWritesFromEarlierFailedRevisions()
    {
        const string restorationManifest = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: retry-state
            data:
              value: deployed
            """;
        const string priorAppliedManifest = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: retry-state
            data:
              value: failed
            """;

        var baselineManifest = ManifestRecovery.ComposeAtomicRestorationBaseline(
            restorationManifest,
            priorAppliedManifest,
            string.Empty,
            "test-ns");
        var baseline = HelmYaml.DeserializeDictionary(baselineManifest, StringComparer.Ordinal);

        var data = Assert.IsType<Dictionary<string, object?>>(baseline["data"]);
        Assert.Equal("failed", data["value"]);
    }

    [Fact]
    public void ConvertRestorationApiVersions_UsesFinalDuplicateAttemptedIdentity()
    {
        const string previousManifest = """
            apiVersion: autoscaling/v2
            kind: HorizontalPodAutoscaler
            metadata:
              name: scaler
            spec:
              minReplicas: 1
              maxReplicas: 3
              metrics:
                - type: Resource
                  resource:
                    name: cpu
                    target:
                      type: Utilization
                      averageUtilization: 70
            """;
        const string attemptedManifest = """
            apiVersion: autoscaling/v1
            kind: HorizontalPodAutoscaler
            metadata:
              name: scaler
            spec:
              minReplicas: 1
              maxReplicas: 3
              targetCPUUtilizationPercentage: 60
            ---
            apiVersion: autoscaling/v2
            kind: HorizontalPodAutoscaler
            metadata:
              name: scaler
            spec:
              minReplicas: 1
              maxReplicas: 3
              metrics:
                - type: Resource
                  resource:
                    name: cpu
                    target:
                      type: Utilization
                      averageUtilization: 50
            """;

        var restoration = ManifestRecovery.ConvertRestorationApiVersions(previousManifest, attemptedManifest, "test-ns");

        Assert.Contains("apiVersion: autoscaling/v2", restoration, StringComparison.Ordinal);
        Assert.DoesNotContain("targetCPUUtilizationPercentage", restoration, StringComparison.Ordinal);
    }

    [Fact]
    public void ConvertRestorationApiVersions_PreservesBetaIngressWhenNoTargetWasAttempted()
    {
        const string previousManifest = "apiVersion: extensions/v1beta1\nkind: Ingress\nmetadata:\n  name: legacy\n";

        var restored = ManifestRecovery.ConvertRestorationApiVersions(previousManifest, string.Empty, "test-ns");
        var document = HelmYaml.DeserializeDictionary(restored, StringComparer.Ordinal);

        Assert.Equal("extensions/v1beta1", HelmYaml.GetString(document, "apiVersion"));
    }

    [Fact]
    public void ConvertRestorationApiVersions_MatchesClusterScopedBetaResourcesWithoutNamespace()
    {
        const string previousManifest = """
            apiVersion: rbac.authorization.k8s.io/v1beta1
            kind: ClusterRole
            metadata:
              name: reader
            rules: []
            """;
        const string attemptedManifest = """
            apiVersion: rbac.authorization.k8s.io/v1
            kind: ClusterRole
            metadata:
              name: reader
            rules: []
            """;

        var restored = HelmYaml.DeserializeDictionary(ManifestRecovery.ConvertRestorationApiVersions(
            previousManifest,
            attemptedManifest,
            "test-ns"));

        Assert.Equal("rbac.authorization.k8s.io/v1", HelmYaml.GetString(restored, "apiVersion"));
    }

    [Fact]
    public void ConvertRestorationApiVersions_AddsRequiredSelectorForLegacyDeployment()
    {
        const string previousManifest = """
            apiVersion: extensions/v1beta1
            kind: Deployment
            metadata:
              name: portal
            spec:
              template:
                metadata:
                  labels:
                    app: portal
                spec:
                  containers:
                    - name: portal
                      image: example/portal:old
            """;
        const string attemptedManifest = """
            apiVersion: apps/v1
            kind: Deployment
            metadata:
              name: portal
            spec:
              selector:
                matchLabels:
                  app: portal
              template:
                metadata:
                  labels:
                    app: portal
                spec:
                  containers:
                    - name: portal
                      image: example/portal:new
            """;

        var restored = HelmYaml.DeserializeDictionary(ManifestRecovery.ConvertRestorationApiVersions(
            previousManifest,
            attemptedManifest,
            "test-ns"));
        var spec = Assert.IsType<Dictionary<string, object?>>(restored["spec"]);
        var selector = Assert.IsType<Dictionary<string, object?>>(spec["selector"]);
        var labels = Assert.IsType<Dictionary<string, object?>>(selector["matchLabels"]);

        Assert.Equal("apps/v1", HelmYaml.GetString(restored, "apiVersion"));
        Assert.Equal("portal", HelmYaml.GetString(labels, "app"));
    }

    [Fact]
    public void ConvertRestorationApiVersions_LeavesUnknownCustomResourceSchemaUntouched()
    {
        const string previousManifest = """
            apiVersion: example.com/v1alpha1
            kind: CustomWidget
            metadata:
              name: widget
            spec:
              legacySetting: keep
            """;
        const string attemptedManifest = """
            apiVersion: example.com/v1
            kind: CustomWidget
            metadata:
              name: widget
            spec:
              currentSetting: changed
            """;

        var restoredManifest = ManifestRecovery.ConvertRestorationApiVersions(
            previousManifest,
            attemptedManifest,
            "test-ns");
        var restored = HelmYaml.DeserializeDictionary(restoredManifest);

        Assert.Equal("example.com/v1alpha1", HelmYaml.GetString(restored, "apiVersion"));
        Assert.Contains("legacySetting: keep", restoredManifest, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetAttemptedOnlyManifestAsync_DoesNotClassifyLegacyIngressMigrationAsNew()
    {
        const string previousManifest = """
            apiVersion: extensions/v1beta1
            kind: Ingress
            metadata:
              name: portal
            """;
        const string attemptedManifest = """
            apiVersion: networking.k8s.io/v1
            kind: Ingress
            metadata:
              name: portal
            """;
        var applier = new KubernetesManifestApplier(
            KubernetesTestClientBuilder.Create(new KubernetesApiHandler()),
            "helmsharp-test");

        var attemptedOnly = await ManifestRecovery.GetAttemptedOnlyManifestAsync(
            applier,
            previousManifest,
            attemptedManifest,
            "test-ns",
            CancellationToken.None);

        Assert.True(string.IsNullOrWhiteSpace(attemptedOnly));
    }

    [Fact]
    public async Task GetAttemptedOnlyManifestAsync_DoesNotClassifyLegacyPodSecurityPolicyMigrationAsNew()
    {
        const string previousManifest = """
            apiVersion: extensions/v1beta1
            kind: PodSecurityPolicy
            metadata:
              name: restricted
            """;
        const string attemptedManifest = """
            apiVersion: policy/v1beta1
            kind: PodSecurityPolicy
            metadata:
              name: restricted
            """;
        var applier = new KubernetesManifestApplier(
            KubernetesTestClientBuilder.Create(new KubernetesApiHandler()),
            "helmsharp-test");

        var attemptedOnly = await ManifestRecovery.GetAttemptedOnlyManifestAsync(
            applier,
            previousManifest,
            attemptedManifest,
            "test-ns",
            CancellationToken.None);

        Assert.True(string.IsNullOrWhiteSpace(attemptedOnly));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
            Directory.Delete(_tempDirectory, recursive: true);
    }

    private static string? ReadValue(string configMap)
        => JsonDocument.Parse(configMap).RootElement.GetProperty("data").GetProperty("value").GetString();

    private static string? ReadDataValue(string configMap, string key)
        => JsonDocument.Parse(configMap).RootElement.GetProperty("data").GetProperty(key).GetString();

    private static async Task DrainAsync(IAsyncEnumerable<string> output)
    {
        await foreach (var _ in output)
        {
        }
    }

    private sealed class ClusterHandler(ClusterState state) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (request.Method == HttpMethod.Get && path.EndsWith("/secrets", StringComparison.Ordinal))
                return Respond(request, HttpStatusCode.OK, $$"""
                    { "kind": "SecretList", "apiVersion": "v1", "metadata": {}, "items": [{{string.Join(',', state.Secrets.Values)}}] }
                    """);

            if (request.Method == HttpMethod.Get && path.Contains("/secrets/", StringComparison.Ordinal))
            {
                var name = path[(path.LastIndexOf('/') + 1)..];
                return state.Secrets.TryGetValue(name, out var secret)
                    ? Respond(request, HttpStatusCode.OK, secret)
                    : Respond(request, HttpStatusCode.NotFound, "{ \"code\": 404 }");
            }

            if (request.Method == HttpMethod.Post && path.EndsWith("/secrets", StringComparison.Ordinal))
            {
                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                var secretName = JsonDocument.Parse(body).RootElement.GetProperty("metadata").GetProperty("name").GetString()!;
                state.Secrets[secretName] = body;
                return Respond(request, HttpStatusCode.Created, body);
            }

            if (request.Method == HttpMethod.Put && path.Contains("/secrets/", StringComparison.Ordinal))
            {
                if (state.ReleaseSecretReplaceFailuresRemaining > 0)
                {
                    state.ReleaseSecretReplaceFailuresRemaining--;
                    return Respond(request, HttpStatusCode.InternalServerError, "{ \"code\": 500 }");
                }

                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                var secretName = JsonDocument.Parse(body).RootElement.GetProperty("metadata").GetProperty("name").GetString()!;
                state.Secrets[secretName] = body;
                return Respond(request, HttpStatusCode.OK, body);
            }

            if (request.Method == HttpMethod.Get && path.Contains("/configmaps/", StringComparison.Ordinal))
            {
                var name = path[(path.LastIndexOf('/') + 1)..];
                return state.ConfigMaps.TryGetValue(name, out var liveConfigMap)
                    ? Respond(request, HttpStatusCode.OK, liveConfigMap)
                    : Respond(request, HttpStatusCode.NotFound, "{ \"code\": 404 }");
            }

            if ((request.Method == HttpMethod.Post || request.Method == HttpMethod.Put) &&
                path.Contains("/configmaps", StringComparison.Ordinal))
            {
                var configMap = await request.Content!.ReadAsStringAsync(cancellationToken);
                var name = JsonDocument.Parse(configMap).RootElement.GetProperty("metadata").GetProperty("name").GetString()!;
                if (request.Method == HttpMethod.Post && state.ConfigMapCreateFailuresWithForeignObject.Remove(name))
                {
                    var concurrentObject = JsonNode.Parse(configMap)!.AsObject();
                    concurrentObject["data"]!["value"] = "concurrent";
                    concurrentObject["metadata"]!["resourceVersion"] = (++state.ConfigMapResourceVersion).ToString();
                    state.ConfigMaps[name] = concurrentObject.ToJsonString();
                    return Respond(request, HttpStatusCode.InternalServerError, "{ \"code\": 500 }");
                }

                if (state.ConfigMapWriteFailuresToSkip.TryGetValue(name, out var successfulWritesBeforeFailure))
                {
                    if (successfulWritesBeforeFailure == 0)
                    {
                        state.ConfigMapWriteFailuresToSkip.Remove(name);
                        return Respond(request, HttpStatusCode.InternalServerError, "{ \"code\": 500 }");
                    }

                    state.ConfigMapWriteFailuresToSkip[name] = successfulWritesBeforeFailure - 1;
                }

                var configMapNode = JsonNode.Parse(configMap)!.AsObject();
                if (state.ConfigMapWriteFailuresWithConcurrentVersionUpdate.Remove(name))
                {
                    var liveConfigMap = JsonNode.Parse(state.ConfigMaps[name])!.AsObject();
                    liveConfigMap["metadata"]!["resourceVersion"] = (++state.ConfigMapResourceVersion).ToString();
                    state.ConfigMaps[name] = liveConfigMap.ToJsonString();
                    return Respond(request, HttpStatusCode.InternalServerError, "{ \"code\": 500 }");
                }

                configMapNode["metadata"]!["resourceVersion"] = (++state.ConfigMapResourceVersion).ToString();
                configMap = configMapNode.ToJsonString();
                state.ConfigMaps[name] = configMap;
                if (state.ConfigMapWriteFailuresAfterCommit.Remove(name))
                    return Respond(request, HttpStatusCode.InternalServerError, "{ \"code\": 500 }");

                return Respond(request, request.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK, configMap);
            }

            return Respond(request, HttpStatusCode.OK, "{}");
        }

        private static HttpResponseMessage Respond(HttpRequestMessage request, HttpStatusCode statusCode, string body)
            => new(statusCode)
            {
                RequestMessage = request,
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
    }

    private sealed class ClusterState
    {
        internal Dictionary<string, string> Secrets { get; } = new(StringComparer.Ordinal);
        internal Dictionary<string, string> ConfigMaps { get; } = new(StringComparer.Ordinal);
        internal Dictionary<string, int> ConfigMapWriteFailuresToSkip { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> ConfigMapWriteFailuresAfterCommit { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> ConfigMapWriteFailuresWithConcurrentVersionUpdate { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> ConfigMapCreateFailuresWithForeignObject { get; } = new(StringComparer.Ordinal);
        internal int ConfigMapResourceVersion { get; set; }
        internal int ReleaseSecretReplaceFailuresRemaining { get; set; }
    }

    private sealed class TestOptionsProvider : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(new HelmExecutionOptions { DefaultNamespace = "test-ns" });
    }

}
