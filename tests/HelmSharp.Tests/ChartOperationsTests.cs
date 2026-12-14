using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using HelmSharp.Action;
using HelmSharp.Chart;
using HelmSharp.Kube;
using HelmSharp.PostRenderer;
using HelmSharp.Release;
using k8s;
using k8s.Autorest;

namespace HelmSharp.Tests;

/// <summary>
/// Chart scaffolding and filesystem operations (create/init layout, generated templates
/// and metadata) exercised against real temp directories.
/// </summary>
public partial class ChartOperationsTests : IDisposable
{
    private readonly string _tempDir;

    public ChartOperationsTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "helmsharp-ops-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task CreateAsync_CreatesChartStructure()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        var result = await client.CreateAsync("my-chart", _tempDir);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Created chart", result.StandardOutput);

        var chartDir = Path.Combine(_tempDir, "my-chart");
        Assert.True(Directory.Exists(chartDir));
        Assert.True(File.Exists(Path.Combine(chartDir, "Chart.yaml")));
        Assert.True(File.Exists(Path.Combine(chartDir, "values.yaml")));
        Assert.True(Directory.Exists(Path.Combine(chartDir, "templates")));
        Assert.True(Directory.Exists(Path.Combine(chartDir, "charts")));
        Assert.True(File.Exists(Path.Combine(chartDir, ".helmignore")));
    }

    [Fact]
    public async Task CreateAsync_ChartYaml_HasCorrectContent()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("test-app", _tempDir);

        var chartYaml = await File.ReadAllTextAsync(Path.Combine(_tempDir, "test-app", "Chart.yaml"));
        Assert.Contains("name: test-app", chartYaml);
        Assert.Contains("apiVersion: v2", chartYaml);
        Assert.Contains("version: 0.1.0", chartYaml);
    }

    [Fact]
    public async Task CreateAsync_TemplatesContainHelpers()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("my-app", _tempDir);

        var helpersPath = Path.Combine(_tempDir, "my-app", "templates", "_helpers.tpl");
        Assert.True(File.Exists(helpersPath));
        var helpers = await File.ReadAllTextAsync(helpersPath);
        Assert.Contains("define", helpers);
        Assert.Contains("fullname", helpers);
        Assert.Contains("labels", helpers);
    }

    [Fact]
    public async Task CreateAsync_TemplatesContainDeployment()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("my-app", _tempDir);

        var deployPath = Path.Combine(_tempDir, "my-app", "templates", "deployment.yaml");
        Assert.True(File.Exists(deployPath));
        var deploy = await File.ReadAllTextAsync(deployPath);
        Assert.Contains("kind: Deployment", deploy);
        Assert.Contains("{{ include", deploy);
    }

    [Fact]
    public async Task CreateAsync_TemplatesContainService()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("my-app", _tempDir);

        var svcPath = Path.Combine(_tempDir, "my-app", "templates", "service.yaml");
        Assert.True(File.Exists(svcPath));
        var svc = await File.ReadAllTextAsync(svcPath);
        Assert.Contains("kind: Service", svc);
    }

    [Fact]
    public async Task CreateAsync_TemplatesContainNOTES()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("my-app", _tempDir);

        var notesPath = Path.Combine(_tempDir, "my-app", "templates", "NOTES.txt");
        Assert.True(File.Exists(notesPath));
    }

    [Fact]
    public async Task CreateAsync_CreatedChartPassesLint()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("lint-test", _tempDir);

        var result = await client.LintAsync(Path.Combine(_tempDir, "lint-test"));
        Assert.NotNull(result);
    }

    [Fact]
    public async Task CreateAsync_CreatedChartTemplatesSuccessfully()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("template-test", _tempDir);

        var chartResult = await client.ShowChartAsync(Path.Combine(_tempDir, "template-test"));
        Assert.Equal(0, chartResult.ExitCode);
        Assert.Contains("template-test", chartResult.StandardOutput);

        var valuesResult = await client.ShowValuesAsync(Path.Combine(_tempDir, "template-test"));
        Assert.Equal(0, valuesResult.ExitCode);
        Assert.Contains("nginx", valuesResult.StandardOutput);
    }

    [Fact]
    public async Task PackageAsync_CreatesTgz()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("pkg-test", _tempDir);

        var result = await client.PackageAsync(
            Path.Combine(_tempDir, "pkg-test"),
            _tempDir);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Successfully packaged", result.StandardOutput);

        var tgzPath = Path.Combine(_tempDir, "pkg-test-0.1.0.tgz");
        Assert.True(File.Exists(tgzPath));
        Assert.True(new FileInfo(tgzPath).Length > 0);
    }

    [Fact]
    public async Task PackageAsync_WithCustomVersion()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("ver-test", _tempDir);

        var result = await client.PackageAsync(
            Path.Combine(_tempDir, "ver-test"),
            _tempDir,
            version: "2.0.0");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("2.0.0", result.StandardOutput);
        var tgzPath = Path.Combine(_tempDir, "ver-test-2.0.0.tgz");
        Assert.True(File.Exists(tgzPath));

        var packagedChart = await HelmChartLoader.LoadAsync(tgzPath, CancellationToken.None);
        Assert.Equal("2.0.0", packagedChart.Version);
    }

    [Fact]
    public async Task PackageAsync_TgzLoadsSubcharts()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("parent", _tempDir);

        var subchartDir = Path.Combine(_tempDir, "parent", "charts", "child");
        Directory.CreateDirectory(Path.Combine(subchartDir, "templates"));
        await File.WriteAllTextAsync(Path.Combine(subchartDir, "Chart.yaml"), """
            apiVersion: v2
            name: child
            version: 0.2.0
            """);
        await File.WriteAllTextAsync(Path.Combine(subchartDir, "values.yaml"), "enabled: true\n");
        await File.WriteAllTextAsync(Path.Combine(subchartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: child-config
            """);

        await client.PackageAsync(Path.Combine(_tempDir, "parent"), _tempDir);

        var chart = await HelmChartLoader.LoadAsync(Path.Combine(_tempDir, "parent-0.1.0.tgz"), CancellationToken.None);
        Assert.True(chart.Subcharts.ContainsKey("child"));
        Assert.True(chart.Subcharts["child"].Templates.ContainsKey("templates/configmap.yaml"));
    }

    [Fact]
    public async Task UpgradeInstallAsync_PreservesStreamChunksAndTrailingNewline()
    {
        var chart = await CreateMinimalChartAsync("stream-contract");
        var request = new HelmUpgradeInstallRequest
        {
            ReleaseName = "preview",
            Chart = chart,
            DryRun = true,
            PostRenderer = new FixedOutputRenderer()
        };
        IHelmClient client = new HelmClient(new StaticHelmOptionsProvider());

        var chunks = new List<string>();
        await foreach (var line in client.UpgradeInstallStreamAsync(request))
            chunks.Add(line);

        string[] expected = [$"Loading chart {chart}", "first\nsecond", "Release preview dry run complete"];
        Assert.Equal(expected, chunks);
        var result = await client.UpgradeInstallAsync(request);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(string.Empty, result.StandardError);
        Assert.Equal(string.Join(Environment.NewLine, expected) + Environment.NewLine, result.StandardOutput);
    }

    private sealed class FixedOutputRenderer : IPostRenderer
    {
        public Task<string> RunAsync(string renderedManifest, CancellationToken cancellationToken = default)
            => Task.FromResult("first\nsecond  \n");
    }

    [Fact]
    public async Task UpgradeInstallStreamAsync_ValidatesWhenEnumerationBegins()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        var stream = client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest());
        await using var iterator = stream.GetAsyncEnumerator();

        var error = await Assert.ThrowsAsync<ArgumentException>(() => iterator.MoveNextAsync().AsTask());
        Assert.Equal("request", error.ParamName);
        Assert.StartsWith("ReleaseName is required.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpgradeInstallStreamAsync_EnumeratorCancellationStopsBeforeClusterAccess()
    {
        var chart = await CreateMinimalChartAsync("cancel-stream");
        var client = new HelmClient(new StaticHelmOptionsProvider(),
            (_, _, _, _) => throw new InvalidOperationException("Unexpected cluster access."));
        var stream = client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "cancel",
            Chart = chart
        });
        using var cancellation = new CancellationTokenSource();
        await using var iterator = stream.GetAsyncEnumerator(cancellation.Token);
        Assert.True(await iterator.MoveNextAsync());
        Assert.Equal($"Loading chart {chart}", iterator.Current);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => iterator.MoveNextAsync().AsTask());
    }

    [Fact]
    public async Task UpgradeInstallStreamAsync_EarlyDisposalClosesClientWithoutFinishingInstall()
    {
        var chart = await CreateMinimalChartAsync("dispose-stream");
        var handler = new RecordingKubernetesHandler();
        var client = new HelmClient(
            new StaticHelmOptionsProvider(new HelmExecutionOptions { DefaultNamespace = "test-ns" }),
            (_, _, _, _) => Task.FromResult(new Kubernetes(
                new KubernetesClientConfiguration { Host = "https://helmsharp.test" }, handler)));
        var stream = client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "stop",
            Chart = chart,
            CreateNamespace = true
        });

        await using (var iterator = stream.GetAsyncEnumerator())
        {
            Assert.True(await iterator.MoveNextAsync());
            Assert.Equal($"Loading chart {chart}", iterator.Current);
            Assert.Empty(handler.Requests);
            Assert.True(await iterator.MoveNextAsync());
            Assert.Equal("Namespace test-ns is ready", iterator.Current);
            Assert.Equal(0, handler.DisposeCount);
        }

        Assert.Equal(1, handler.DisposeCount);
        Assert.DoesNotContain(handler.Requests, r =>
            r.Method == HttpMethod.Post && r.PathAndQuery.Contains("/secrets", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UpgradeInstallStreamAsync_DryRunDoesNotRequireKubernetesClient()
    {
        var chartDir = Path.Combine(_tempDir, "dry-run-chart");
        Directory.CreateDirectory(Path.Combine(chartDir, "templates"));
        await File.WriteAllTextAsync(Path.Combine(chartDir, "Chart.yaml"), """
            apiVersion: v2
            name: dry-run-chart
            version: 0.1.0
            """);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "values.yaml"), string.Empty);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: dry-run-config
            data:
              kubeVersion: {{ .Capabilities.KubeVersion.Version | quote }}
              hasCustomApi: {{ .Capabilities.APIVersions.Has "example.test/v1" | quote }}
              isInstall: {{ .Release.IsInstall | quote }}
              isUpgrade: {{ .Release.IsUpgrade | quote }}
              revision: {{ .Release.Revision | quote }}
            """);

        var client = new HelmClient(new StaticHelmOptionsProvider(new HelmExecutionOptions
        {
            DefaultNamespace = "default",
            KubeVersion = "1.31",
            ApiVersions = ["example.test/v1"]
        }));
        var lines = new List<string>();
        await foreach (var line in client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "dry-run",
            Chart = chartDir,
            DryRun = true
        }))
        {
            lines.Add(line);
        }

        var output = string.Join('\n', lines);
        Assert.Contains("kind: ConfigMap", output);
        Assert.Contains("kubeVersion: \"v1.31.0\"", output);
        Assert.Contains("hasCustomApi: \"true\"", output);
        Assert.Contains("isInstall: \"true\"", output);
        Assert.Contains("isUpgrade: \"false\"", output);
        Assert.Contains("revision: \"1\"", output);
        Assert.Contains("Release dry-run dry run complete", output);
    }

    [Fact]
    public async Task UpgradeInstallStreamAsync_DryRunUsesRequestedReleaseState()
    {
        var chartDir = Path.Combine(_tempDir, "dry-run-upgrade-chart");
        Directory.CreateDirectory(Path.Combine(chartDir, "templates"));
        await File.WriteAllTextAsync(Path.Combine(chartDir, "Chart.yaml"), """
            apiVersion: v2
            name: dry-run-upgrade-chart
            version: 0.1.0
            """);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "values.yaml"), string.Empty);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: dry-run-upgrade-config
            data:
              isInstall: {{ .Release.IsInstall | quote }}
              isUpgrade: {{ .Release.IsUpgrade | quote }}
              revision: {{ .Release.Revision | quote }}
            """);

        var client = new HelmClient(new StaticHelmOptionsProvider());
        var lines = new List<string>();
        await foreach (var line in client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "dry-run-upgrade",
            Chart = chartDir,
            DryRun = true,
            DryRunIsUpgrade = true,
            DryRunRevision = 7
        }))
        {
            lines.Add(line);
        }

        var output = string.Join('\n', lines);
        Assert.Contains("isInstall: \"false\"", output);
        Assert.Contains("isUpgrade: \"true\"", output);
        Assert.Contains("revision: \"7\"", output);
    }

    [Fact]
    public async Task PostRenderer_TransformsTemplateDryRunInstallAndUpgrade()
    {
        var chartDir = await CreateMinimalChartAsync("post-render-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "resources.yaml"), """
            apiVersion: apps/v1
            kind: StatefulSet
            metadata:
              name: workload
            spec:
              replicas: 1
              serviceName: workload
              selector:
                matchLabels: { app: workload }
              template:
                metadata:
                  labels: { app: workload }
                spec:
                  containers:
                    - name: app
                      image: example
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: hook
              annotations:
                helm.sh/hook: post-delete
            data:
              marker: original
            """);
        var state = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(state);
        var renderer = new ReplacingPostRenderer();
        var template = await client.TemplateAsync(new HelmTemplateRequest { ReleaseName = "post-render", Chart = chartDir, PostRenderer = renderer });
        Assert.Contains("replicas: 2", template.StandardOutput);
        Assert.Contains("marker: transformed", template.StandardOutput);
        var notes = await client.TemplateWithNotesAsync(new HelmTemplateRequest { ReleaseName = "post-render", Chart = chartDir, PostRenderer = renderer });
        Assert.Contains("replicas: 2", notes.StandardOutput);
        var dryRun = await client.UpgradeInstallAsync(new HelmUpgradeInstallRequest { ReleaseName = "post-render", Chart = chartDir, DryRun = true, PostRenderer = renderer });
        Assert.Contains("replicas: 2", dryRun.StandardOutput);
        Assert.Contains("marker: transformed", dryRun.StandardOutput);
        for (var revision = 1; revision <= 2; revision++)
        {
            await client.UpgradeInstallAsync(new HelmUpgradeInstallRequest { ReleaseName = "post-render", Chart = chartDir, Wait = false, PostRenderer = renderer });
            var record = state.Records("post-render")[revision - 1];
            Assert.Contains("replicas: 2", record.Manifest);
            Assert.Contains("marker: transformed", Assert.Single(record.Hooks).Manifest);
        }
        Assert.Equal(5, renderer.Calls);
        Assert.All(state.StatefulSetWrites, body => Assert.Contains("\"replicas\":2", body));
        Assert.Equal(2, state.StatefulSetWrites.Count);
    }

    [Fact]
    public async Task PostRenderer_FailureAndCancellationPrecedeClusterMutations()
    {
        var chartDir = await CreateMinimalChartAsync("post-render-failure");
        var state = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(state);
        var renderer = new ReplacingPostRenderer { Fail = true };
        var request = new HelmUpgradeInstallRequest { ReleaseName = "failure", Chart = chartDir, PostRenderer = renderer };
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.UpgradeInstallAsync(request));
        Assert.Empty(state.Secrets);
        Assert.Empty(state.AppliedPaths);
        using var cancellation = new CancellationTokenSource();
        renderer.Fail = false;
        renderer.Cancel = cancellation;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.UpgradeInstallAsync(request, cancellation.Token));
        Assert.Empty(state.Secrets);
        Assert.Empty(state.AppliedPaths);
    }

    private sealed class ReplacingPostRenderer : IPostRenderer
    {
        public int Calls { get; private set; }
        public bool Fail { get; set; }
        public CancellationTokenSource? Cancel { get; set; }

        public Task<string> RunAsync(string renderedManifest, CancellationToken cancellationToken = default)
        {
            Calls++;
            if (Fail) throw new InvalidOperationException("post-render failed");
            Cancel?.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(renderedManifest.Replace("replicas: 1", "replicas: 2").Replace("marker: original", "marker: transformed"));
        }
    }

    [Fact]
    public async Task UpgradeInstallStreamAsync_RenderFailureDoesNotCreateNamespace()
    {
        var chartDir = Path.Combine(_tempDir, "broken-install-chart");
        Directory.CreateDirectory(Path.Combine(chartDir, "templates"));
        await File.WriteAllTextAsync(Path.Combine(chartDir, "Chart.yaml"), """
            apiVersion: v2
            name: broken-install-chart
            version: 0.1.0
            """);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "values.yaml"), string.Empty);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: broken-install-config
            data:
              value: {{ fail "render failed" }}
            """);

        var handler = new RecordingKubernetesHandler(secretListStatus: HttpStatusCode.NotFound);
        var client = new HelmClient(
            new StaticHelmOptionsProvider(new HelmExecutionOptions { DefaultNamespace = "test-ns" }),
            (_, _, _, _) => Task.FromResult(new Kubernetes(
                new KubernetesClientConfiguration
                {
                    Host = "https://helmsharp.test",
                    SkipTlsVerify = true
                },
                handler)));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await foreach (var _ in client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "broken-install",
                Chart = chartDir,
                CreateNamespace = true
            }))
            {
            }
        });

        Assert.Contains("render failed", ex.Message);
        Assert.Contains(handler.Requests, request =>
            request.Method == HttpMethod.Get &&
            request.PathAndQuery.StartsWith("/api/v1/namespaces/test-ns/secrets", StringComparison.Ordinal));
        Assert.DoesNotContain(handler.Requests, request =>
            request.Method == HttpMethod.Post &&
            string.Equals(request.PathAndQuery, "/api/v1/namespaces", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UpgradeInstallStreamAsync_CreateNamespaceTreatsMissingNamespaceHistoryAsInstall()
    {
        var chartDir = Path.Combine(_tempDir, "missing-namespace-chart");
        Directory.CreateDirectory(Path.Combine(chartDir, "templates"));
        await File.WriteAllTextAsync(Path.Combine(chartDir, "Chart.yaml"), """
            apiVersion: v2
            name: missing-namespace-chart
            version: 0.1.0
            """);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "values.yaml"), string.Empty);

        var handler = new RecordingKubernetesHandler(secretListStatus: HttpStatusCode.NotFound);
        var client = new HelmClient(
            new StaticHelmOptionsProvider(new HelmExecutionOptions { DefaultNamespace = "test-ns" }),
            (_, _, _, _) => Task.FromResult(new Kubernetes(
                new KubernetesClientConfiguration
                {
                    Host = "https://helmsharp.test",
                    SkipTlsVerify = true
                },
                handler)));

        var lines = new List<string>();
        await foreach (var line in client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "missing-namespace",
            Chart = chartDir,
            CreateNamespace = true
        }))
        {
            lines.Add(line);
        }

        Assert.Contains("Namespace test-ns is ready", lines);
        Assert.Contains("Release missing-namespace revision 1 deployed (0 resources)", lines);
        Assert.Contains(handler.Requests, request =>
            request.Method == HttpMethod.Get &&
            request.PathAndQuery.StartsWith("/api/v1/namespaces/test-ns/secrets", StringComparison.Ordinal));
        Assert.Contains(handler.Requests, request =>
            request.Method == HttpMethod.Post &&
            string.Equals(request.PathAndQuery, "/api/v1/namespaces", StringComparison.Ordinal));
    }

    [Fact]
    public void ResolveReleaseRenderState_UsesHistoryForUpgradeAndRevision()
    {
        var history = new List<HelmReleaseRecord>
        {
            new() { Revision = 1, Status = "superseded" },
            new() { Revision = 3, Status = "deployed" }
        };

        var state = ReleaseHistoryPolicy.ResolveReleaseRenderState(history);

        Assert.True(state.IsUpgrade);
        Assert.Equal(4, state.Revision);
    }

    [Fact]
    public void ResolveReleaseLabels_InheritsLatestAndAppliesRequestedOverrides()
    {
        var history = new List<HelmReleaseRecord>
        {
            new()
            {
                Revision = 1,
                Labels = new Dictionary<string, string> { ["old"] = "ignored" }
            },
            new()
            {
                Revision = 2,
                Labels = new Dictionary<string, string>
                {
                    ["team"] = "platform",
                    ["environment"] = "staging"
                }
            }
        };

        var labels = ReleaseHistoryPolicy.ResolveReleaseLabels(
            history,
            isUpgrade: true,
            new Dictionary<string, string>
            {
                ["environment"] = "production",
                ["requested"] = "true"
            });

        Assert.Equal("platform", labels!["team"]);
        Assert.Equal("production", labels["environment"]);
        Assert.Equal("true", labels["requested"]);
        Assert.False(labels.ContainsKey("old"));
        Assert.Null(ReleaseHistoryPolicy.ResolveReleaseLabels(history, isUpgrade: false, requestedLabels: null));
    }

    [Fact]
    public void ResolveReleaseRenderState_UninstalledHistoryStartsInstallWithNextRevision()
    {
        var history = new List<HelmReleaseRecord>
        {
            new() { Revision = 2, Status = "uninstalled" }
        };

        var state = ReleaseHistoryPolicy.ResolveReleaseRenderState(history);

        Assert.False(state.IsUpgrade);
        Assert.Equal(3, state.Revision);
    }

    [Fact]
    public void GetAttemptedOnlyManifest_ReturnsResourcesAbsentFromPreviousRevision()
    {
        const string previous = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: retained
            """;
        const string attempted = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: retained
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: introduced
            """;

        var attemptedOnly = ManifestRecovery.GetAttemptedOnlyManifest(previous, attempted, "test-ns");

        Assert.DoesNotContain("name: retained", attemptedOnly);
        Assert.Contains("name: introduced", attemptedOnly);
    }

    [Fact]
    public void GetAttemptedOnlyManifest_DistinguishesApiGroups()
    {
        const string previous = """
            apiVersion: apps/v1
            kind: Deployment
            metadata:
              name: same-name
            """;
        const string attempted = """
            apiVersion: example.com/v1
            kind: Deployment
            metadata:
              name: same-name
            """;

        var attemptedOnly = ManifestRecovery.GetAttemptedOnlyManifest(previous, attempted, "test-ns");

        Assert.Contains("apiVersion: example.com/v1", attemptedOnly);
        Assert.Contains("kind: Deployment", attemptedOnly);
        Assert.Contains("name: same-name", attemptedOnly);
    }

    [Fact]
    public void GetAttemptedOnlyManifest_TreatsVersionsWithinOneApiGroupAsTheSameResource()
    {
        const string previous = """
            apiVersion: autoscaling/v1
            kind: HorizontalPodAutoscaler
            metadata:
              name: scaler
            """;
        const string attempted = """
            apiVersion: autoscaling/v2
            kind: HorizontalPodAutoscaler
            metadata:
              name: scaler
            """;

        var attemptedOnly = ManifestRecovery.GetAttemptedOnlyManifest(previous, attempted, "test-ns");

        Assert.True(string.IsNullOrWhiteSpace(attemptedOnly));
    }

    [Fact]
    public async Task GetAttemptedOnlyManifestAsync_UsesDiscoveredClusterScope()
    {
        var handler = new KubernetesApiHandler()
            .Respond(HttpMethod.Get, "/apis/example.com/v1", HttpStatusCode.OK, """
                {
                  "kind": "APIResourceList",
                  "apiVersion": "v1",
                  "groupVersion": "example.com/v1",
                  "resources": [{ "name": "clustersettings", "kind": "ClusterSetting", "namespaced": false }]
                }
                """);
        var applier = new KubernetesManifestApplier(
            KubernetesTestClientBuilder.Create(handler),
            "helmsharp-test");
        const string previous = """
            apiVersion: example.com/v1
            kind: ClusterSetting
            metadata:
              name: shared
              namespace: first-ignored
            """;
        const string attempted = """
            apiVersion: example.com/v1
            kind: ClusterSetting
            metadata:
              name: shared
              namespace: second-ignored
            """;

        var attemptedOnly = await ManifestRecovery.GetAttemptedOnlyManifestAsync(
            applier,
            previous,
            attempted,
            "test-ns",
            CancellationToken.None);

        Assert.True(string.IsNullOrWhiteSpace(attemptedOnly));
        Assert.Equal(1, handler.Requests.Count(request =>
            request.Method == HttpMethod.Get && request.PathAndQuery == "/apis/example.com/v1"));
    }

    [Fact]
    public async Task GetAttemptedOnlyManifestAsync_UsesServedVersionWhenOtherVersionIsUnavailable()
    {
        var handler = new KubernetesApiHandler()
            .Respond(HttpMethod.Get, "/apis/example.com/v1", HttpStatusCode.NotFound, "{ \"code\": 404 }")
            .Respond(HttpMethod.Get, "/apis/example.com/v2", HttpStatusCode.OK, """
                {
                  "kind": "APIResourceList",
                  "apiVersion": "v1",
                  "groupVersion": "example.com/v2",
                  "resources": [{ "name": "clustersettings", "kind": "ClusterSetting", "namespaced": false }]
                }
                """);
        var applier = new KubernetesManifestApplier(
            KubernetesTestClientBuilder.Create(handler),
            "helmsharp-test");
        const string previous = """
            apiVersion: example.com/v1
            kind: ClusterSetting
            metadata:
              name: shared
              namespace: target-version-ignored
            """;
        const string attempted = """
            apiVersion: example.com/v2
            kind: ClusterSetting
            metadata:
              name: shared
              namespace: current-version-ignored
            """;

        var attemptedOnly = await ManifestRecovery.GetAttemptedOnlyManifestAsync(
            applier,
            previous,
            attempted,
            "test-ns",
            CancellationToken.None);

        Assert.True(string.IsNullOrWhiteSpace(attemptedOnly));
        Assert.Contains(handler.Requests, request =>
            request.Method == HttpMethod.Get && request.PathAndQuery == "/apis/example.com/v1");
        Assert.Contains(handler.Requests, request =>
            request.Method == HttpMethod.Get && request.PathAndQuery == "/apis/example.com/v2");
    }

    [Fact]
    public async Task ReleaseLifecycle_RollbackDoesNotDeleteSameResourceThroughAnotherApiVersion()
    {
        var chartDir = await CreateMinimalChartAsync("rollback-api-version-chart");
        var templatePath = Path.Combine(chartDir, "templates", "hpa.yaml");
        await File.WriteAllTextAsync(templatePath, """
            apiVersion: autoscaling/v1
            kind: HorizontalPodAutoscaler
            metadata:
              name: scaler
            spec:
              minReplicas: 1
              maxReplicas: 2
              targetCPUUtilizationPercentage: 80
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-api-version",
            Chart = chartDir,
            Wait = false
        }));

        await File.WriteAllTextAsync(templatePath, """
            apiVersion: autoscaling/v2
            kind: HorizontalPodAutoscaler
            metadata:
              name: scaler
            spec:
              minReplicas: 1
              maxReplicas: 2
              scaleTargetRef:
                apiVersion: apps/v1
                kind: Deployment
                name: app
              metrics: []
            """);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-api-version",
            Chart = chartDir,
            Wait = false
        }));
        releaseState.DeletedPaths.Clear();

        var rollback = await client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "rollback-api-version",
            Namespace = "test-ns",
            Revision = 1,
            Wait = false
        });

        Assert.Equal(0, rollback.ExitCode);
        Assert.DoesNotContain(releaseState.DeletedPaths, path =>
            path.Contains("horizontalpodautoscalers/scaler", StringComparison.Ordinal));
    }

    [Fact]
    public void FilterManifestForDeletion_SeparatesHelmKeepResources()
    {
        const string manifest = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: delete-me
            ---
            apiVersion: v1
            kind: Secret
            metadata:
              name: retain-me
              annotations:
                helm.sh/resource-policy: keep
            """;

        var filtered = ManifestRecovery.FilterManifestForDeletion(manifest, "test-ns");

        Assert.Contains("name: delete-me", filtered.Manifest);
        Assert.DoesNotContain("name: retain-me", filtered.Manifest);
        Assert.Equal(["Secret/test-ns/retain-me"], filtered.KeptResources);
    }

    [Fact]
    public async Task ReleaseLifecycle_RollbackDeletesOnlyCurrentRevisionResourcesAndHonorsKeepPolicy()
    {
        var chartDir = await CreateMinimalChartAsync("rollback-cleanup-chart");
        var templatePath = Path.Combine(chartDir, "templates", "configmaps.yaml");
        await File.WriteAllTextAsync(templatePath, """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: shared
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: post-rollback-hook
              annotations:
                helm.sh/hook: post-rollback
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-cleanup",
            Chart = chartDir
        }));

        await File.WriteAllTextAsync(templatePath, """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: shared
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: remove-on-rollback
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: retain-on-rollback
              annotations:
                helm.sh/resource-policy: keep
            """);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-cleanup",
            Chart = chartDir
        }));
        releaseState.DeletedPaths.Clear();

        var rollback = await client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "rollback-cleanup",
            Namespace = "test-ns",
            Revision = 1,
            Wait = false
        });

        Assert.Equal(0, rollback.ExitCode);
        Assert.Contains("Removed rollback resource ConfigMap/test-ns/remove-on-rollback", rollback.StandardOutput);
        Assert.Contains("Kept rollback resource ConfigMap/test-ns/retain-on-rollback", rollback.StandardOutput);
        Assert.True(
            rollback.StandardOutput.IndexOf("Removed rollback resource", StringComparison.Ordinal) <
            rollback.StandardOutput.IndexOf("Applying hook PostRollback", StringComparison.Ordinal));
        Assert.Contains(releaseState.DeletedPaths, path =>
            path.EndsWith("/configmaps/remove-on-rollback", StringComparison.Ordinal));
        Assert.DoesNotContain(releaseState.DeletedPaths, path =>
            path.EndsWith("/configmaps/shared", StringComparison.Ordinal));
        Assert.DoesNotContain(releaseState.DeletedPaths, path =>
            path.EndsWith("/configmaps/retain-on-rollback", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReleaseLifecycle_SuccessfulUpgradeAndRollbackKeepOneDeployedRevision()
    {
        var chartDir = await CreateMinimalChartAsync("lifecycle-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);

        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "lifecycle",
            Chart = chartDir
        }));
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "lifecycle",
            Chart = chartDir
        }));

        Assert.Collection(
            releaseState.Records("lifecycle"),
            record => Assert.Equal((1, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "deployed"), (record.Revision, record.Status)));

        var rollback = await client.RollbackAsync("lifecycle", 1, "test-ns");

        Assert.Equal(0, rollback.ExitCode);
        Assert.DoesNotContain("Waiting for resources", rollback.StandardOutput);
        Assert.Collection(
            releaseState.Records("lifecycle"),
            record => Assert.Equal((1, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((3, "deployed"), (record.Revision, record.Status)));
    }

    [Fact]
    public async Task ReleaseLifecycle_ControlledKubernetesDependencyTracksResourceAndRevisionTransitions()
    {
        var chartDir = await CreateMinimalChartAsync("controlled-lifecycle-chart");
        var configMapPath = Path.Combine(chartDir, "templates", "configmap.yaml");
        await File.WriteAllTextAsync(configMapPath, """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: controlled-lifecycle
            data:
              marker: first
            """);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "NOTES.txt"), "controlled lifecycle note\n");

        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);

        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "controlled-lifecycle",
            Chart = chartDir,
            Wait = true
        }));

        Assert.Contains(releaseState.AppliedConfigMapNames, name => name == "controlled-lifecycle");
        Assert.Contains(releaseState.ConfigMapWrites, write =>
            write.Method == HttpMethod.Post && write.Content.Contains("\"marker\":\"first\"", StringComparison.Ordinal));
        var installed = Assert.Single(releaseState.Records("controlled-lifecycle"));
        Assert.Equal((1, "deployed"), (installed.Revision, installed.Status));
        Assert.Equal("controlled lifecycle note", installed.Notes);
        Assert.Contains("marker: first", installed.Manifest);

        await File.WriteAllTextAsync(configMapPath, """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: controlled-lifecycle
            data:
              marker: second
            """);
        releaseState.AppliedConfigMapNames.Clear();
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "controlled-lifecycle",
            Chart = chartDir,
            Wait = true
        }));

        Assert.Contains(releaseState.AppliedConfigMapNames, name => name == "controlled-lifecycle");
        Assert.Contains(releaseState.ConfigMapWrites, write =>
            write.Method == HttpMethod.Put && write.Content.Contains("\"marker\":\"second\"", StringComparison.Ordinal));
        Assert.Collection(
            releaseState.Records("controlled-lifecycle"),
            record => Assert.Equal((1, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "deployed"), (record.Revision, record.Status)));

        releaseState.AppliedConfigMapNames.Clear();
        var rollback = await client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "controlled-lifecycle",
            Namespace = "test-ns",
            Revision = 1,
            Wait = true
        });

        Assert.Equal(0, rollback.ExitCode);
        Assert.Contains(releaseState.AppliedConfigMapNames, name => name == "controlled-lifecycle");
        Assert.Contains(releaseState.ConfigMapWrites, write =>
            write.Method == HttpMethod.Put && write.Content.Contains("\"marker\":\"first\"", StringComparison.Ordinal));
        var rolledBack = Assert.Single(releaseState.Records("controlled-lifecycle"), record => record.Revision == 3);
        Assert.Equal("deployed", rolledBack.Status);
        Assert.Contains("marker: first", rolledBack.Manifest);

        releaseState.DeletedPaths.Clear();
        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "controlled-lifecycle",
            Namespace = "test-ns",
            KeepHistory = true,
            Wait = true
        });

        Assert.Equal(0, uninstall.ExitCode);
        Assert.Contains(releaseState.DeletedPaths, path =>
            path.EndsWith("/configmaps/controlled-lifecycle", StringComparison.Ordinal));
        Assert.Collection(
            releaseState.Records("controlled-lifecycle"),
            record => Assert.Equal((1, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((3, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((4, "uninstalled"), (record.Revision, record.Status)));

        var history = await client.HistoryAsync("controlled-lifecycle", "test-ns");
        Assert.Equal(0, history.ExitCode);
        using var historyJson = JsonDocument.Parse(history.StandardOutput);
        Assert.Equal([1, 2, 3, 4], historyJson.RootElement.EnumerateArray()
            .Select(record => record.GetProperty("revision").GetInt32()));
    }

    [Fact]
    public async Task ReleaseLifecycle_UpgradePreservesLiveOnlyFieldsAndAppliesChartChangesAndRemovals()
    {
        var chartDir = await CreateMinimalChartAsync("upgrade-preservation-chart");
        var templatePath = Path.Combine(chartDir, "templates", "configmap.yaml");
        const string resourcePath = "/api/v1/namespaces/test-ns/configmaps/upgrade-preservation";
        await File.WriteAllTextAsync(templatePath, """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: upgrade-preservation
            data:
              chartOwned: before
              liveDeleted: retain-delete
              chartRemoved: obsolete
            """);

        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "upgrade-preservation",
            Chart = chartDir
        }));

        var liveResource = JsonNode.Parse(releaseState.ConfigMaps[resourcePath])!;
        liveResource["data"]!["operatorAdded"] = "retain";
        liveResource["data"]!.AsObject().Remove("liveDeleted");
        liveResource["metadata"]!["annotations"] = new JsonObject
        {
            ["operator.example/managed"] = "retain"
        };
        releaseState.ConfigMaps[resourcePath] = liveResource.ToJsonString(ReleaseLifecycleState.JsonDefaults);

        await File.WriteAllTextAsync(templatePath, """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: upgrade-preservation
            data:
              chartOwned: after
              liveDeleted: retain-delete
            """);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "upgrade-preservation",
            Chart = chartDir
        }));

        using var applied = JsonDocument.Parse(releaseState.ConfigMaps[resourcePath]);
        var root = applied.RootElement;
        var data = root.GetProperty("data");
        Assert.Equal("after", data.GetProperty("chartOwned").GetString());
        Assert.False(data.TryGetProperty("chartRemoved", out _));
        Assert.False(data.TryGetProperty("liveDeleted", out _));
        Assert.Equal("retain", data.GetProperty("operatorAdded").GetString());
        Assert.Equal("retain", root.GetProperty("metadata").GetProperty("annotations")
            .GetProperty("operator.example/managed").GetString());
    }

    [Fact]
    public async Task ReleaseLifecycle_InstallDisabledDoesNotCreateMissingRelease()
    {
        var chartDir = await CreateMinimalChartAsync("install-disabled-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "install-disabled",
                Chart = chartDir,
                Install = false
            })));

        Assert.Equal("release: not found: install-disabled", ex.Message);
        Assert.Empty(releaseState.Records("install-disabled"));
    }

    [Fact]
    public async Task ReleaseLifecycle_ReuseValuesMergesStoredOverridesWithNewOverrides()
    {
        var chartDir = await CreateMinimalChartAsync("reuse-values-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "values.yaml"), "marker: chart-default\nnested:\n  default: true\n");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);

        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "reuse-values",
            Chart = chartDir,
            ValuesContent = "marker: retained\nnested:\n  previous: true\n"
        }));
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "reuse-values",
            Chart = chartDir,
            ReuseValues = true,
            ValuesContent = "nested:\n  current: true\n"
        }));

        var current = Assert.Single(releaseState.Records("reuse-values"), record => record.Revision == 2);
        Assert.Contains("marker: retained", current.ValuesYaml);
        Assert.Contains("previous: true", current.ValuesYaml);
        Assert.Contains("current: true", current.ValuesYaml);
    }

    [Fact]
    public async Task ReleaseLifecycle_ReuseValuesPrefersTheLatestDeployedRevisionOverAFailedRevision()
    {
        var chartDir = await CreateMinimalChartAsync("reuse-deployed-values-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);

        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "reuse-deployed-values",
            Chart = chartDir,
            ValuesContent = "marker: deployed\n"
        }));
        releaseState.FailNextSecretCreate = true;
        await Assert.ThrowsAsync<HttpOperationException>(async () =>
            await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "reuse-deployed-values",
                Chart = chartDir,
                ValuesContent = "marker: failed\n"
            })));

        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "reuse-deployed-values",
            Chart = chartDir,
            ReuseValues = true,
            ValuesContent = "extra: retry\n"
        }));

        var retry = Assert.Single(releaseState.Records("reuse-deployed-values"), record => record.Revision == 3);
        Assert.Contains("marker: deployed", retry.ValuesYaml);
        Assert.DoesNotContain("marker: failed", retry.ValuesYaml);
    }

    [Fact]
    public async Task ReleaseLifecycle_RollbackRequestPersistsOptions()
    {
        var chartDir = await CreateMinimalChartAsync("rollback-options-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-options",
            Chart = chartDir,
            Labels = new Dictionary<string, string> { ["source"] = "install" }
        }));
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-options",
            Chart = chartDir
        }));

        var rollback = await client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "rollback-options",
            Revision = 1,
            Namespace = "test-ns",
            Wait = false,
            MaxHistory = 2,
            Description = "restored because of regression",
            Labels = new Dictionary<string, string> { ["reason"] = "regression" }
        });

        Assert.Equal(0, rollback.ExitCode);
        var restored = Assert.Single(releaseState.Records("rollback-options"), record => record.Revision == 3);
        Assert.Equal("restored because of regression", restored.Description);
        Assert.Equal("regression", releaseState.Labels("rollback-options", 3)["reason"]);
        Assert.Collection(
            releaseState.Records("rollback-options"),
            record => Assert.Equal(2, record.Revision),
            record => Assert.Equal(3, record.Revision));
    }

    [Fact]
    public async Task ReleaseLifecycle_RollbackWaitFailurePersistsAFailedRevision()
    {
        var chartDir = await CreateMinimalChartAsync("rollback-wait-failure-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "deployment.yaml"), """
            apiVersion: apps/v1
            kind: Deployment
            metadata:
              name: rollback-wait-failure
            spec:
              replicas: 1
              selector:
                matchLabels:
                  app: rollback-wait-failure
              template:
                metadata:
                  labels:
                    app: rollback-wait-failure
                spec:
                  containers:
                  - name: app
                    image: nginx
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-wait-failure",
            Chart = chartDir,
            Wait = false
        }));
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-wait-failure",
            Chart = chartDir,
            Wait = false
        }));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "rollback-wait-failure",
            Revision = 1,
            Namespace = "test-ns",
            Wait = true,
            TimeoutSeconds = 1
        }));

        var records = releaseState.Records("rollback-wait-failure");
        Assert.Equal((1, "superseded"), (records[0].Revision, records[0].Status));
        Assert.Equal((2, "deployed"), (records[1].Revision, records[1].Status));
        Assert.Equal((3, "failed"), (records[2].Revision, records[2].Status));
        Assert.StartsWith("Rollback failed:", records[2].Description);
        Assert.Contains("kind: Deployment", records[2].AppliedManifest, StringComparison.Ordinal);
        Assert.Contains("name: rollback-wait-failure", records[2].AppliedManifest, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReleaseLifecycle_RollbackFinalSaveFailurePersistsAppliedManifest()
    {
        var chartDir = await CreateMinimalChartAsync("rollback-final-save-failure-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: rollback-final-save-failure
            data:
              value: {{ .Values.marker | quote }}
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-final-save-failure",
            Chart = chartDir,
            ValuesContent = "marker: previous\n"
        }));
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: rollback-final-save-failure
            data:
              value: current
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: removed-during-failed-rollback
            """);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-final-save-failure",
            Chart = chartDir,
            ValuesContent = "marker: current\n"
        }));
        releaseState.FailNextSecretUpdate = true;

        await Assert.ThrowsAsync<HttpOperationException>(() => client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "rollback-final-save-failure",
            Namespace = "test-ns",
            Revision = 1,
            Wait = false
        }));

        var failedRollback = Assert.Single(releaseState.Records("rollback-final-save-failure"), record => record.Revision == 3);
        Assert.Equal("failed", failedRollback.Status);
        Assert.Contains("value: \"previous\"", failedRollback.AppliedManifest, StringComparison.Ordinal);
        Assert.Contains("name: removed-during-failed-rollback", failedRollback.DeletedManifest, StringComparison.Ordinal);
        Assert.Contains(releaseState.ConfigMaps.Values, value => value.Contains("\"value\":\"previous\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReleaseLifecycle_RollbackFinalSaveCompletesAfterOperationCancellation()
    {
        var chartDir = await CreateMinimalChartAsync("rollback-final-save-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: rollback-final-save
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-final-save",
            Chart = chartDir
        }));
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-final-save",
            Chart = chartDir
        }));

        using var cancellationSource = new CancellationTokenSource();
        releaseState.CancelOnNextReleaseSecretRead = cancellationSource;
        var result = await client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "rollback-final-save",
            Namespace = "test-ns",
            Revision = 1,
            Wait = false
        }, cancellationSource.Token);

        Assert.Equal(0, result.ExitCode);
        Assert.True(cancellationSource.IsCancellationRequested);
        Assert.Collection(
            releaseState.Records("rollback-final-save"),
            record => Assert.Equal((1, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((3, "deployed"), (record.Revision, record.Status)));
    }

    [Fact]
    public async Task ReleaseLifecycle_RollbackCancellationAfterReservationCreateMarksOwnedReservationFailed()
    {
        var chartDir = await CreateMinimalChartAsync("rollback-reservation-cancellation-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: rollback-reservation-cancellation
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-reservation-cancellation",
            Chart = chartDir
        }, CancellationToken.None));
        releaseState.AppliedPaths.Clear();

        using var cancellationSource = new CancellationTokenSource();
        releaseState.CancelAfterNextSecretCreate = cancellationSource;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "rollback-reservation-cancellation",
            Namespace = "test-ns",
            Revision = 1,
            Wait = false
        }, cancellationSource.Token));

        Assert.True(cancellationSource.IsCancellationRequested);
        Assert.Empty(releaseState.AppliedPaths);
        Assert.Collection(
            releaseState.Records("rollback-reservation-cancellation"),
            record => Assert.Equal((1, "deployed"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "failed"), (record.Revision, record.Status)));

        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-reservation-cancellation",
            Chart = chartDir
        }, CancellationToken.None));

        Assert.Contains(releaseState.Records("rollback-reservation-cancellation"),
            record => record is { Revision: 3, Status: "deployed" });
    }

    [Fact]
    public async Task ReleaseLifecycle_RollbackCancellationBeforeReservationVisibilityCreatesAndFailsReservation()
    {
        var chartDir = await CreateMinimalChartAsync("rollback-reservation-delayed-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: rollback-reservation-delayed
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-reservation-delayed",
            Chart = chartDir
        }));
        releaseState.AppliedPaths.Clear();

        using var cancellationSource = new CancellationTokenSource();
        releaseState.CancelNextSecretCreateBeforePersisting = cancellationSource;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "rollback-reservation-delayed",
            Namespace = "test-ns",
            Revision = 1,
            Wait = false
        }, cancellationSource.Token));

        Assert.Empty(releaseState.AppliedPaths);
        Assert.Collection(
            releaseState.Records("rollback-reservation-delayed"),
            record => Assert.Equal((1, "deployed"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "failed"), (record.Revision, record.Status)));
    }

    [Fact]
    public async Task ReleaseLifecycle_RollbackReservationConflictDoesNotApplyManifests()
    {
        var chartDir = await CreateMinimalChartAsync("rollback-conflict-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: rollback-conflict
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-conflict",
            Chart = chartDir
        }));
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-conflict",
            Chart = chartDir
        }));

        releaseState.CreateNextSecretThenReturnConflict = true;
        releaseState.AppliedPaths.Clear();
        var result = await client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "rollback-conflict",
            Namespace = "test-ns",
            Revision = 1,
            Wait = false
        });

        Assert.NotEqual(0, result.ExitCode);
        Assert.Empty(releaseState.AppliedPaths);
        Assert.Collection(
            releaseState.Records("rollback-conflict"),
            record => Assert.Equal((1, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "deployed"), (record.Revision, record.Status)),
            record => Assert.Equal((3, "pending-rollback"), (record.Revision, record.Status)));
    }

    [Fact]
    public async Task ReleaseLifecycle_RollbackRejectsExistingPendingOperationBeforeApply()
    {
        var chartDir = await CreateMinimalChartAsync("rollback-pending-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: rollback-pending
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "rollback-pending",
            Chart = chartDir
        }));
        var deployed = Assert.Single(releaseState.Records("rollback-pending"));
        releaseState.AddRecord(deployed with { Revision = 2, Status = "pending-rollback" });
        releaseState.AppliedPaths.Clear();

        var result = await client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "rollback-pending",
            Namespace = "test-ns",
            Wait = false
        });

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("another operation is in progress", result.StandardError);
        Assert.Empty(releaseState.AppliedPaths);
    }

    [Fact]
    public async Task ReleaseLifecycle_UpgradeRejectsActivePendingOperationBeforeApply()
    {
        var chartDir = await CreateMinimalChartAsync("upgrade-pending-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: upgrade-pending
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "upgrade-pending",
            Chart = chartDir
        }));
        var deployed = Assert.Single(releaseState.Records("upgrade-pending"));
        releaseState.AddRecord(deployed with { Revision = 2, Status = "pending-rollback" });
        releaseState.AppliedPaths.Clear();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "upgrade-pending",
                Chart = chartDir
            })));

        Assert.Contains("another operation is in progress", exception.Message);
        Assert.Empty(releaseState.AppliedPaths);
    }

    [Fact]
    public async Task ReleaseLifecycle_RollbackIgnoresHistoricalPendingOperation()
    {
        var chartDir = await CreateMinimalChartAsync("historical-pending-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: historical-pending
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "historical-pending",
            Chart = chartDir
        }));
        var firstRevision = Assert.Single(releaseState.Records("historical-pending"));
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "historical-pending",
            Chart = chartDir
        }));
        releaseState.AddRecord(firstRevision with { Status = "pending-rollback" });
        releaseState.AppliedPaths.Clear();

        var result = await client.RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = "historical-pending",
            Namespace = "test-ns",
            Revision = 1,
            Wait = false
        });

        Assert.Equal(0, result.ExitCode);
        Assert.NotEmpty(releaseState.AppliedPaths);
        Assert.Collection(
            releaseState.Records("historical-pending"),
            record => Assert.Equal((1, "pending-rollback"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((3, "deployed"), (record.Revision, record.Status)));
    }

    [Fact]
    public async Task ReleaseLifecycle_RejectsConflictingAndUnsupportedOptionsBeforeMutation()
    {
        var chartDir = await CreateMinimalChartAsync("invalid-options-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);

        var conflicting = await Assert.ThrowsAsync<ArgumentException>(async () =>
            await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "invalid-options",
                Chart = chartDir,
                ReuseValues = true,
                ResetValues = true
            })));
        var unsupported = await Assert.ThrowsAsync<NotSupportedException>(async () =>
            await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "invalid-options",
                Chart = chartDir,
                Force = true
            })));

        Assert.Contains("ReuseValues and ResetValues", conflicting.Message);
        Assert.Contains("Force", unsupported.Message);
        Assert.Empty(releaseState.Records("invalid-options"));
    }

    [Fact]
    public async Task ReleaseLifecycle_RejectsConfiguredServerSideApplyBeforeCreatingAKubernetesClient()
    {
        var chartDir = await CreateMinimalChartAsync("server-side-apply-chart");
        var kubernetesClientCreated = false;
        var client = new HelmClient(
            new StaticHelmOptionsProvider(new HelmExecutionOptions
            {
                DefaultNamespace = "test-ns",
                ServerSideApply = true
            }),
            (_, _, _, _) =>
            {
                kubernetesClientCreated = true;
                throw new InvalidOperationException("Kubernetes client should not be created.");
            });

        var exception = await Assert.ThrowsAsync<NotSupportedException>(async () =>
            await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "server-side-apply",
                Chart = chartDir
            })));

        Assert.Contains("ServerSideApply", exception.Message);
        Assert.False(kubernetesClientCreated);

        var rollbackException = await Assert.ThrowsAsync<NotSupportedException>(() =>
            client.RollbackAsync(new HelmRollbackRequest
            {
                ReleaseName = "server-side-apply",
                Revision = 1
            }));

        Assert.Contains("ServerSideApply", rollbackException.Message);
        Assert.False(kubernetesClientCreated);

        var uninstallException = await Assert.ThrowsAsync<NotSupportedException>(() =>
            client.UninstallAsync(new HelmUninstallRequest { ReleaseName = "server-side-apply" }));
        var testException = await Assert.ThrowsAsync<NotSupportedException>(() =>
            client.TestAsync("server-side-apply"));

        Assert.Contains("ServerSideApply", uninstallException.Message);
        Assert.Contains("ServerSideApply", testException.Message);
        Assert.False(kubernetesClientCreated);
    }

    [Fact]
    public async Task ReleaseLifecycle_ReinstallAfterRetainedUninstallStartsAnInstallAtTheNextRevision()
    {
        var chartDir = await CreateMinimalChartAsync("reinstall-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);

        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "reinstall",
            Chart = chartDir
        }));
        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "reinstall",
            Namespace = "test-ns",
            KeepHistory = true
        });
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "reinstall",
            Chart = chartDir
        }));

        Assert.Equal(0, uninstall.ExitCode);
        Assert.Collection(
            releaseState.Records("reinstall"),
            record => Assert.Equal((1, "superseded"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "uninstalled"), (record.Revision, record.Status)),
            record => Assert.Equal((3, "deployed"), (record.Revision, record.Status)));
    }

    [Fact]
    public async Task ReleaseLifecycle_RetainedUninstallPreservesPostDeleteHookExecution()
    {
        var chartDir = await CreateMinimalChartAsync("retained-hook-state-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "post-delete-hook.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: retained-delete-hook
              annotations:
                helm.sh/hook: post-delete
            data:
              key: value
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "retained-hook-state",
            Chart = chartDir
        }));

        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "retained-hook-state",
            Namespace = "test-ns",
            KeepHistory = true
        });

        Assert.Equal(0, uninstall.ExitCode);
        var uninstalled = Assert.Single(releaseState.Records("retained-hook-state"), record =>
            record.Status == "uninstalled");
        var hook = Assert.Single(uninstalled.Hooks);
        Assert.Equal("Succeeded", hook.LastRunPhase);
        Assert.NotNull(hook.LastRunStartedAt);
        Assert.NotNull(hook.LastRunCompletedAt);
    }

    [Fact]
    public async Task TestAsync_PreservesStoredHookOutputLogPolicies()
    {
        var chartDir = await CreateMinimalChartAsync("test-hook-output-policy-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "test-hook.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: output-policy-hook
              annotations:
                helm.sh/hook: test
            data:
              key: value
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "test-hook-output-policy",
            Chart = chartDir
        }));
        var deployed = Assert.Single(releaseState.Records("test-hook-output-policy"));
        releaseState.AddRecord(deployed with
        {
            Hooks = deployed.Hooks.Select(hook => hook with
            {
                OutputLogPolicies = ["hook-succeeded"]
            }).ToList()
        });

        var result = await client.TestAsync("test-hook-output-policy", "test-ns");

        Assert.Equal(0, result.ExitCode);
        var hook = Assert.Single(Assert.Single(releaseState.Records("test-hook-output-policy")).Hooks);
        Assert.Equal(["hook-succeeded"], hook.OutputLogPolicies);
        Assert.Equal("Succeeded", hook.LastRunPhase);
    }

    [Fact]
    public async Task TestAsync_TimeoutCancelsStalledHookApply()
    {
        var chartDir = await CreateMinimalChartAsync("test-hook-timeout-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "test-hook.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: timeout-hook
              annotations:
                helm.sh/hook: test
                helm.sh/hook-weight: "-1"
            data:
              key: value
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: skipped-after-timeout-hook
              annotations:
                helm.sh/hook: test
                helm.sh/hook-weight: "1"
            data:
              key: value
            """);
        var releaseState = new ReleaseLifecycleState
        {
            StallNextConfigMapWrite = true
        };
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "test-hook-timeout",
            Chart = chartDir
        }));

        var result = await client.TestAsync("test-hook-timeout", "test-ns", timeoutSeconds: 1);

        Assert.NotEqual(0, result.ExitCode);
        Assert.True(releaseState.ConfigMapWriteWasCanceled);
        Assert.DoesNotContain("skipped-after-timeout-hook", releaseState.AppliedConfigMapNames);
    }

    [Fact]
    public async Task TestAsync_OrdersHooksByWeight()
    {
        var chartDir = await CreateMinimalChartAsync("ordered-test-hooks-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "test-hooks.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: higher-weight-hook
              annotations:
                helm.sh/hook: test
                helm.sh/hook-weight: "5"
            data:
              key: value
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: lower-weight-hook
              annotations:
                helm.sh/hook: test
                helm.sh/hook-weight: "-1"
            data:
              key: value
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "ordered-test-hooks",
            Chart = chartDir
        }));

        var result = await client.TestAsync("ordered-test-hooks", "test-ns");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["lower-weight-hook", "higher-weight-hook"], releaseState.AppliedConfigMapNames);
    }

    [Fact]
    public async Task ReleaseLifecycle_UninstallDefaultsToPurge()
    {
        var chartDir = await CreateMinimalChartAsync("retained-uninstall-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "retained-uninstall",
            Chart = chartDir
        }));

        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "retained-uninstall",
            Namespace = "test-ns"
        });

        Assert.Equal(0, uninstall.ExitCode);
        Assert.Empty(releaseState.Records("retained-uninstall"));
    }

    [Fact]
    public async Task ReleaseLifecycle_UninstallHonorsKeepPolicyAndDeletesOtherResources()
    {
        var chartDir = await CreateMinimalChartAsync("uninstall-keep-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmaps.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: delete-on-uninstall
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: retain-on-uninstall
              annotations:
                helm.sh/resource-policy: keep
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "uninstall-keep",
            Chart = chartDir
        }));
        releaseState.DeletedPaths.Clear();

        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "uninstall-keep",
            Namespace = "test-ns"
        });

        Assert.Equal(0, uninstall.ExitCode);
        Assert.Contains("Kept ConfigMap/test-ns/retain-on-uninstall", uninstall.StandardOutput);
        Assert.Contains(releaseState.DeletedPaths, path =>
            path.EndsWith("/configmaps/delete-on-uninstall", StringComparison.Ordinal));
        Assert.DoesNotContain(releaseState.DeletedPaths, path =>
            path.EndsWith("/configmaps/retain-on-uninstall", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReleaseLifecycle_DisableHooksSkipsDeleteHooksAndTheirCleanup()
    {
        var chartDir = await CreateMinimalChartAsync("uninstall-no-hooks-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "resources.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: uninstall-main
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: uninstall-hook
              annotations:
                helm.sh/hook: pre-delete,post-delete
                helm.sh/hook-delete-policy: before-hook-creation,hook-succeeded
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "uninstall-no-hooks",
            Chart = chartDir
        }));
        releaseState.DeletedPaths.Clear();
        releaseState.AppliedConfigMapNames.Clear();

        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "uninstall-no-hooks",
            Namespace = "test-ns",
            DisableHooks = true
        });

        Assert.Equal(0, uninstall.ExitCode);
        Assert.Contains(releaseState.DeletedPaths, path =>
            path.EndsWith("/configmaps/uninstall-main", StringComparison.Ordinal));
        Assert.DoesNotContain(releaseState.DeletedPaths, path =>
            path.EndsWith("/configmaps/uninstall-hook", StringComparison.Ordinal));
        Assert.DoesNotContain("uninstall-hook", releaseState.AppliedConfigMapNames);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReleaseLifecycle_UninstallRejectsActivePendingOperationBeforeMutation(bool keepHistory)
    {
        var chartDir = await CreateMinimalChartAsync("uninstall-pending-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: uninstall-pending
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "uninstall-pending",
            Chart = chartDir
        }));
        var deployed = Assert.Single(releaseState.Records("uninstall-pending"));
        releaseState.AddRecord(deployed with { Revision = 2, Status = "pending-rollback" });
        releaseState.DeletedPaths.Clear();

        var result = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "uninstall-pending",
            Namespace = "test-ns",
            KeepHistory = keepHistory
        });

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("another operation is in progress", result.StandardError);
        Assert.Empty(releaseState.DeletedPaths);
        Assert.Collection(
            releaseState.Records("uninstall-pending"),
            record => Assert.Equal((1, "deployed"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "pending-rollback"), (record.Revision, record.Status)));
    }

    [Fact]
    public async Task ReleaseLifecycle_UninstallPurgesPreviouslyRetainedHistory()
    {
        var chartDir = await CreateMinimalChartAsync("purge-retained-history-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "retained-history",
            Chart = chartDir
        }));
        await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "retained-history",
            Namespace = "test-ns",
            KeepHistory = true
        });

        var purge = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "retained-history",
            Namespace = "test-ns"
        });

        Assert.Equal(0, purge.ExitCode);
        Assert.Empty(releaseState.Records("retained-history"));
    }

    [Fact]
    public async Task ReleaseLifecycle_PurgeRemovesOnlyTheRequestedReleaseHistory()
    {
        var chartDir = await CreateMinimalChartAsync("purge-uninstall-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "purged-release",
            Chart = chartDir
        }));
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "unrelated-release",
            Chart = chartDir
        }));

        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "purged-release",
            Namespace = "test-ns",
            KeepHistory = false
        });

        Assert.Equal(0, uninstall.ExitCode);
        Assert.Empty(releaseState.Records("purged-release"));
        Assert.Single(releaseState.Records("unrelated-release"));
    }

    [Fact]
    public async Task ReleaseLifecycle_UninstallForwardsDeletionPropagation()
    {
        var chartDir = await CreateMinimalChartAsync("propagation-uninstall-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: propagation-config
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "propagation-uninstall",
            Chart = chartDir
        }));

        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "propagation-uninstall",
            Namespace = "test-ns",
            Wait = true,
            DeletionPropagation = HelmDeletionPropagation.Foreground
        });

        Assert.Equal(0, uninstall.ExitCode);
        Assert.Contains(releaseState.DeleteRequestBodies, body => body.Contains("Foreground", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReleaseLifecycle_UninstallRejectsUndefinedDeletionPropagationBeforeCreatingClient()
    {
        var kubernetesClientCreated = false;
        var client = new HelmClient(
            new StaticHelmOptionsProvider(new HelmExecutionOptions { DefaultNamespace = "test-ns" }),
            (_, _, _, _) =>
            {
                kubernetesClientCreated = true;
                throw new InvalidOperationException("Kubernetes client should not be created.");
            });

        var result = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "invalid-propagation",
            DeletionPropagation = (HelmDeletionPropagation)99
        });

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("unsupported Kubernetes deletion propagation value: 99", result.StandardError);
        Assert.False(kubernetesClientCreated);
    }

    [Fact]
    public async Task ReleaseLifecycle_FailedNewRevisionSavePersistsFailedRevisionAndKeepsPreviousRevisionDeployed()
    {
        var chartDir = await CreateMinimalChartAsync("save-failure-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);

        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "save-failure",
            Chart = chartDir
        }));
        releaseState.FailNextSecretCreate = true;

        await Assert.ThrowsAsync<HttpOperationException>(async () =>
            await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "save-failure",
                Chart = chartDir
            })));

        var records = releaseState.Records("save-failure");
        Assert.Equal((1, "deployed"), (records[0].Revision, records[0].Status));
        Assert.Equal((2, "failed"), (records[1].Revision, records[1].Status));
        Assert.StartsWith("Upgrade failed:", records[1].Description);
    }

    [Fact]
    public async Task ReleaseLifecycle_AtomicUpgradeRestoresPreviousManifestAfterCleanupDiscoveryFailure()
    {
        var chartDir = await CreateMinimalChartAsync("atomic-discovery-recovery-chart");
        var templatePath = Path.Combine(chartDir, "templates", "resource.yaml");
        await File.WriteAllTextAsync(templatePath, """
            apiVersion: example.com/v1
            kind: Widget
            metadata:
              name: restorable-widget
            spec:
              value: previous
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "atomic-discovery-recovery",
            Chart = chartDir,
            Wait = false
        }));

        await File.WriteAllTextAsync(templatePath, """
            apiVersion: example.com/v1
            kind: Widget
            metadata:
              name: attempted-widget
            spec:
              value: attempted
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: failing-upgrade-resource
            """);
        releaseState.FailNextConfigMapWrite = true;
        releaseState.FailWidgetDiscoveryRequestNumber = 2;

        var progress = new List<string>();
        await Assert.ThrowsAsync<KubernetesResourceOperationException>(async () =>
        {
            await foreach (var line in client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "atomic-discovery-recovery",
                Chart = chartDir,
                Atomic = true
            }))
                progress.Add(line);
        });

        Assert.Equal(
            [
                $"Loading chart {chartDir}",
                "Namespace test-ns is ready",
                "Unable to fully clean up resources from the failed upgrade.",
                "Restored Widget/test-ns/restorable-widget"
            ],
            progress);

        Assert.Equal(
            ["restorable-widget", "restorable-widget"],
            releaseState.AppliedWidgetNames);
        Assert.Collection(
            releaseState.Records("atomic-discovery-recovery"),
            record => Assert.Equal((1, "deployed"), (record.Revision, record.Status)),
            record => Assert.Equal((2, "failed"), (record.Revision, record.Status)));
    }

    [Fact]
    public async Task ReleaseInspection_UsesDurableRevisionRecordsAcrossUpgradeRollbackAndUninstall()
    {
        var chartDir = await CreateMinimalChartAsync("revision-inspection-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "values.yaml"), "marker: default\n");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: revision-inspection
            data:
              marker: {{ .Values.marker | quote }}
            """);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "NOTES.txt"), "marker note: {{ .Values.marker }}\n");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "hook.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: revision-inspection-hook
              annotations:
                helm.sh/hook: pre-install,pre-upgrade
            """);

        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "revision-inspection",
            Chart = chartDir,
            ValuesContent = "marker: first\n"
        }));
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "revision-inspection",
            Chart = chartDir,
            ValuesContent = "marker: second\n"
        }));

        var firstManifest = await client.GetManifestAsync("revision-inspection", "test-ns", revision: 1);
        var firstValues = await client.GetValuesRevisionAsync("revision-inspection", revision: 1, @namespace: "test-ns");
        var firstNotes = await client.GetNotesAsync("revision-inspection", "test-ns", revision: 1);
        var firstHooks = await client.GetHooksAsync("revision-inspection", "test-ns", revision: 1);
        var firstAll = await client.GetAllAsync("revision-inspection", "test-ns", revision: 1);
        var firstStatus = await client.StatusRevisionAsync("revision-inspection", revision: 1, @namespace: "test-ns");
        var legacyDefaultStatus = await client.StatusAsync("revision-inspection");
        var history = await client.HistoryAsync("revision-inspection", "test-ns");

        Assert.All([firstManifest, firstValues, firstNotes, firstHooks, firstAll, firstStatus, legacyDefaultStatus, history], result => Assert.Equal(0, result.ExitCode));
        Assert.Contains("marker: \"first\"", firstManifest.StandardOutput);
        Assert.Contains("marker: first", firstValues.StandardOutput);
        Assert.Equal("marker note: first", firstNotes.StandardOutput);
        Assert.Contains("revision-inspection-hook", firstHooks.StandardOutput);
        Assert.Contains("REVISION: 1", firstAll.StandardOutput);
        Assert.Contains("marker: \"first\"", firstAll.StandardOutput);
        using (var statusJson = JsonDocument.Parse(firstStatus.StandardOutput))
        {
            Assert.Equal(1, statusJson.RootElement.GetProperty("revision").GetInt32());
            Assert.Equal("superseded", statusJson.RootElement.GetProperty("status").GetString());
            Assert.Equal("marker note: first", statusJson.RootElement.GetProperty("notes").GetString());
        }
        using (var historyJson = JsonDocument.Parse(history.StandardOutput))
        {
            Assert.Collection(
                historyJson.RootElement.EnumerateArray().ToArray(),
                record => Assert.Equal(1, record.GetProperty("revision").GetInt32()),
                record => Assert.Equal(2, record.GetProperty("revision").GetInt32()));
        }

        var rollback = await client.RollbackAsync("revision-inspection", 1, "test-ns");
        var secondManifest = await client.GetManifestAsync("revision-inspection", "test-ns", revision: 2);
        var latestAfterRollback = await client.StatusAsync("revision-inspection", "test-ns");

        Assert.Equal(0, rollback.ExitCode);
        Assert.Contains("marker: \"second\"", secondManifest.StandardOutput);
        using (var rollbackStatusJson = JsonDocument.Parse(latestAfterRollback.StandardOutput))
        {
            Assert.Equal(3, rollbackStatusJson.RootElement.GetProperty("revision").GetInt32());
            Assert.Equal("deployed", rollbackStatusJson.RootElement.GetProperty("status").GetString());
        }

        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "revision-inspection",
            Namespace = "test-ns",
            KeepHistory = true
        });
        var latestManifest = await client.GetManifestAsync("revision-inspection", "test-ns");
        var latestAll = await client.GetAllAsync("revision-inspection", "test-ns");
        var latestStatus = await client.StatusAsync("revision-inspection", "test-ns");

        Assert.Equal(0, uninstall.ExitCode);
        Assert.Contains("marker: \"first\"", latestManifest.StandardOutput);
        Assert.Contains("REVISION: 4", latestAll.StandardOutput);
        Assert.Contains("STATUS: uninstalled", latestAll.StandardOutput);
        using var uninstalledStatusJson = JsonDocument.Parse(latestStatus.StandardOutput);
        Assert.Equal(4, uninstalledStatusJson.RootElement.GetProperty("revision").GetInt32());
        Assert.Equal("uninstalled", uninstalledStatusJson.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task ReleaseInspection_ReturnsConsistentMissingRevisionDiagnostics()
    {
        var chartDir = await CreateMinimalChartAsync("missing-revision-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "missing-revision",
            Chart = chartDir
        }));

        var missingManifest = await client.GetManifestAsync("missing-revision", "test-ns", revision: 99);
        var missingNotes = await client.GetNotesAsync("missing-revision", "test-ns", revision: 99);
        var missingHooks = await client.GetHooksAsync("missing-revision", "test-ns", revision: 99);
        var missingAll = await client.GetAllAsync("missing-revision", "test-ns", revision: 99);
        var missingStatus = await client.StatusRevisionAsync("missing-revision", revision: 99, @namespace: "test-ns");
        var missingValues = await client.GetValuesRevisionAsync("missing-revision", revision: 99, @namespace: "test-ns");
        var invalidRevision = await client.GetManifestAsync("missing-revision", "test-ns", revision: -1);
        var missingHistory = await client.HistoryAsync("does-not-exist", "test-ns");

        foreach (var result in new[] { missingManifest, missingNotes, missingHooks, missingAll, missingStatus, missingValues })
        {
            Assert.Equal(1, result.ExitCode);
            Assert.Equal("release: revision 99 not found: missing-revision", result.StandardError);
        }
        Assert.Equal("release: revision must be zero or a positive integer: -1", invalidRevision.StandardError);
        Assert.Equal("release: not found: does-not-exist", missingHistory.StandardError);
    }

    [Fact]
    public async Task ListReleasesAsync_AppliesSupportedSelectorsAndLimitsAfterStableOrdering()
    {
        var chartDir = await CreateMinimalChartAsync("release-list-chart");
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);

        foreach (var (releaseName, team) in new[]
                 {
                     ("zeta", "platform"),
                     ("alpha", "platform"),
                     ("beta", "application"),
                     ("empty", "")
                 })
        {
            await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = releaseName,
                Chart = chartDir,
                Labels = new Dictionary<string, string> { ["team"] = team }
            }));
        }

        var all = await client.ListReleasesAsync("test-ns");
        var selected = await client.ListReleasesAsync("test-ns", selector: "team=platform", limit: 1);
        var emptyValue = await client.ListReleasesAsync("test-ns", selector: "team=");
        var unsupported = await client.ListReleasesAsync("test-ns", selector: "team!=platform");

        Assert.Equal(0, all.ExitCode);
        using (var allJson = JsonDocument.Parse(all.StandardOutput))
        {
            Assert.Equal(
                ["alpha", "beta", "empty", "zeta"],
                allJson.RootElement.EnumerateArray()
                    .Select(record => record.GetProperty("name").GetString()!)
                    .ToArray());
        }

        Assert.Equal(0, selected.ExitCode);
        using (var selectedJson = JsonDocument.Parse(selected.StandardOutput))
        {
            var selectedRecord = Assert.Single(selectedJson.RootElement.EnumerateArray());
            Assert.Equal("alpha", selectedRecord.GetProperty("name").GetString());
        }

        Assert.Equal(0, emptyValue.ExitCode);
        using (var emptyValueJson = JsonDocument.Parse(emptyValue.StandardOutput))
        {
            var emptyValueRecord = Assert.Single(emptyValueJson.RootElement.EnumerateArray());
            Assert.Equal("empty", emptyValueRecord.GetProperty("name").GetString());
        }

        Assert.Equal(1, unsupported.ExitCode);
        Assert.Equal(
            "unsupported label selector: team!=platform. Only comma-separated exact key=value matches are supported.",
            unsupported.StandardError);
    }

    [Fact]
    public async Task RenderDiffManifest_UsesUpgradeReleaseStateAndCapabilities()
    {
        var chartDir = Path.Combine(_tempDir, "diff-chart");
        Directory.CreateDirectory(Path.Combine(chartDir, "templates"));
        await File.WriteAllTextAsync(Path.Combine(chartDir, "Chart.yaml"), """
            apiVersion: v2
            name: diff-chart
            version: 0.1.0
            """);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "values.yaml"), string.Empty);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: diff-config
            data:
              kubeVersion: {{ .Capabilities.KubeVersion.Version | quote }}
              hasCustomApi: {{ .Capabilities.APIVersions.Has "example.test/v1" | quote }}
              isUpgrade: {{ .Release.IsUpgrade | quote }}
              revision: {{ .Release.Revision | quote }}
            """);
        var chart = await HelmChartLoader.LoadAsync(chartDir, CancellationToken.None);
        var history = new List<HelmReleaseRecord>
        {
            new() { Revision = 2, Status = "deployed" }
        };

        var manifest = DiffOperation.RenderDiffManifest(
            chart,
            "diff-release",
            "default",
            new Dictionary<string, object?>(),
            new HelmExecutionOptions
            {
                KubeVersion = "1.31",
                ApiVersions = ["example.test/v1"]
            },
            history);

        Assert.Contains("kubeVersion: \"v1.31.0\"", manifest);
        Assert.Contains("hasCustomApi: \"true\"", manifest);
        Assert.Contains("isUpgrade: \"true\"", manifest);
        Assert.Contains("revision: \"3\"", manifest);
    }

    [Fact]
    public async Task PackageAsync_PackagedChartCanBeLoaded()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("load-test", _tempDir);

        await client.PackageAsync(Path.Combine(_tempDir, "load-test"), _tempDir);

        var tgzPath = Path.Combine(_tempDir, "load-test-0.1.0.tgz");
        Assert.True(File.Exists(tgzPath));

        var showResult = await client.ShowChartAsync(tgzPath);
        Assert.Equal(0, showResult.ExitCode);
        Assert.Contains("load-test", showResult.StandardOutput);
    }

    [Fact]
    public async Task ShowReadmeAsync_WhenNoReadme_ReturnsMessage()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("noreadme", _tempDir);

        var result = await client.ShowReadmeAsync(Path.Combine(_tempDir, "noreadme"));
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("No README", result.StandardOutput);
    }

    [Fact]
    public async Task ShowReadmeAsync_WhenReadmeExists_ReturnsContent()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("withreadme", _tempDir);

        var readmePath = Path.Combine(_tempDir, "withreadme", "README.md");
        await File.WriteAllTextAsync(readmePath, "# My Chart\n\nThis is a test chart.");

        var result = await client.ShowReadmeAsync(Path.Combine(_tempDir, "withreadme"));
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("# My Chart", result.StandardOutput);
        Assert.Contains("This is a test chart.", result.StandardOutput);
    }

    [Fact]
    public async Task ShowCrdsAsync_WhenNoCrds_ReturnsMessage()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("nocrds", _tempDir);

        var result = await client.ShowCrdsAsync(Path.Combine(_tempDir, "nocrds"));
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("No CRDs", result.StandardOutput);
    }

    [Fact]
    public async Task ShowCrdsAsync_WhenCrdsExist_ReturnsContent()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("withcrds", _tempDir);

        var crdsDir = Path.Combine(_tempDir, "withcrds", "crds");
        Directory.CreateDirectory(crdsDir);
        await File.WriteAllTextAsync(Path.Combine(crdsDir, "myresource.yaml"), """
            apiVersion: apiextensions.k8s.io/v1
            kind: CustomResourceDefinition
            metadata:
              name: myresources.example.com
            spec:
              group: example.com
              names:
                kind: MyResource
                plural: myresources
              scope: Namespaced
              versions:
              - name: v1
                served: true
                storage: true
            """);

        var result = await client.ShowCrdsAsync(Path.Combine(_tempDir, "withcrds"));
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("CustomResourceDefinition", result.StandardOutput);
        Assert.Contains("myresources.example.com", result.StandardOutput);
    }

    [Fact]
    public async Task VersionAsync_ReturnsVersion()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        var result = await client.VersionAsync();

        Assert.Equal(0, result.ExitCode);
        var expectedVersion = typeof(HelmClient).Assembly.GetName().Version?.ToString(3);
        Assert.Equal($"HelmSharp {expectedVersion}", result.StandardOutput);
    }

    [Fact]
    public async Task ShowChartAsync_ReturnsChartInfo()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("show-test", _tempDir);

        var result = await client.ShowChartAsync(Path.Combine(_tempDir, "show-test"));
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("show-test", result.StandardOutput);
        Assert.Contains("0.1.0", result.StandardOutput);
    }

    [Fact]
    public async Task ShowValuesAsync_ReturnsValues()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("values-test", _tempDir);

        var result = await client.ShowValuesAsync(Path.Combine(_tempDir, "values-test"));
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("replicaCount: 1", result.StandardOutput);
        Assert.Contains("nginx", result.StandardOutput);
    }

    [Fact]
    public async Task LintAsync_PassesForCreatedChart()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider());
        await client.CreateAsync("lint-pass", _tempDir);

        var result = await client.LintAsync(Path.Combine(_tempDir, "lint-pass"));
        Assert.NotNull(result);
    }

    [Fact]
    public void GenerateReleaseName_Default()
    {
        var name = HelmClient.GenerateReleaseName("my-chart");
        Assert.StartsWith("my-chart", name);
        Assert.Contains("-", name);
    }

    [Fact]
    public void GenerateReleaseName_WithTemplate()
    {
        var name = HelmClient.GenerateReleaseName("chart", "%RELEASE-NAME%-custom");
        Assert.Equal("chart-custom", name);
    }

    [Fact]
    public void GenerateReleaseName_LongName()
    {
        var name = HelmClient.GenerateReleaseName("very-long-chart-name-that-exceeds-limits");
        Assert.True(name.Length <= 35);
    }

    private async Task<string> CreateMinimalChartAsync(string chartName)
    {
        var chartDir = Path.Combine(_tempDir, chartName);
        Directory.CreateDirectory(Path.Combine(chartDir, "templates"));
        await File.WriteAllTextAsync(Path.Combine(chartDir, "Chart.yaml"), $"""
            apiVersion: v2
            name: {chartName}
            version: 0.1.0
            """);
        await File.WriteAllTextAsync(Path.Combine(chartDir, "values.yaml"), string.Empty);
        return chartDir;
    }

    private static HelmClient CreateLifecycleClient(ReleaseLifecycleState releaseState)
        => new(
            new StaticHelmOptionsProvider(new HelmExecutionOptions { DefaultNamespace = "test-ns" }),
            (_, _, _, _) => Task.FromResult(new Kubernetes(
                new KubernetesClientConfiguration
                {
                    Host = "https://helmsharp.test",
                    SkipTlsVerify = true
                },
                new ReleaseLifecycleHandler(releaseState))));

    private static async Task DrainAsync(IAsyncEnumerable<string> lines)
    {
        await foreach (var _ in lines)
        {
        }
    }

    private static Task WriteRetainedAndIntroducedConfigMapAsync(string templatePath, string introducedName)
        => File.WriteAllTextAsync(templatePath, $$"""
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: retained
            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: {{introducedName}}
            """);

    private sealed class ReleaseLifecycleHandler(ReleaseLifecycleState releaseState) : DelegatingHandler
    {

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            releaseState.RequestedPaths.Add(path);
            if (request.Method == HttpMethod.Delete && request.Content is not null)
                releaseState.DeleteRequestBodies.Add(await request.Content.ReadAsStringAsync(cancellationToken));
            if (request.Method == HttpMethod.Delete)
                releaseState.DeletedPaths.Add(path);
            if (request.Method == HttpMethod.Get && path.EndsWith("/secrets", StringComparison.Ordinal))
            {
                var selector = Uri.UnescapeDataString(request.RequestUri?.Query ?? string.Empty);
                IEnumerable<string> secrets = releaseState.Secrets.Values;
                if (selector.Contains("name=", StringComparison.Ordinal))
                {
                    var releaseName = selector[(selector.IndexOf("name=", StringComparison.Ordinal) + "name=".Length)..]
                        .Split('&', StringSplitOptions.RemoveEmptyEntries)[0];
                    secrets = secrets.Where(secret =>
                        string.Equals(
                            JsonSerializer.Deserialize<ReleaseLifecycleState.SecretEnvelope>(secret, ReleaseLifecycleState.JsonDefaults)!.Metadata.Labels["name"],
                            releaseName,
                            StringComparison.Ordinal));
                }
                return JsonResponse(request, HttpStatusCode.OK, $$"""
                    { "kind": "SecretList", "apiVersion": "v1", "metadata": {}, "items": [{{string.Join(',', secrets)}}] }
                    """);
            }

            if ((request.Method == HttpMethod.Post && path.EndsWith("/secrets", StringComparison.Ordinal)) ||
                request.Method == HttpMethod.Put && path.Contains("/secrets/", StringComparison.Ordinal))
            {
                var secret = await request.Content!.ReadAsStringAsync(cancellationToken);
                var envelope = JsonSerializer.Deserialize<ReleaseLifecycleState.SecretEnvelope>(secret, ReleaseLifecycleState.JsonDefaults)!;
                if (request.Method == HttpMethod.Post && releaseState.FailNextSecretCreate)
                {
                    releaseState.FailNextSecretCreate = false;
                    return JsonResponse(request, HttpStatusCode.InternalServerError, "{ \"code\": 500 }");
                }
                if (request.Method == HttpMethod.Put && releaseState.FailNextSecretUpdate)
                {
                    releaseState.FailNextSecretUpdate = false;
                    return JsonResponse(request, HttpStatusCode.InternalServerError, "{ \"code\": 500 }");
                }
                if (request.Method == HttpMethod.Post && releaseState.CreateNextSecretThenReturnConflict)
                {
                    releaseState.CreateNextSecretThenReturnConflict = false;
                    releaseState.Secrets[envelope.Metadata.Name] = secret;
                    return JsonResponse(request, HttpStatusCode.Conflict, "{ \"code\": 409 }");
                }
                if (request.Method == HttpMethod.Post && releaseState.Secrets.ContainsKey(envelope.Metadata.Name))
                    return JsonResponse(request, HttpStatusCode.Conflict, "{ \"code\": 409 }");
                if (request.Method == HttpMethod.Post && releaseState.CancelNextSecretCreateBeforePersisting is { } delayedCancellationSource)
                {
                    releaseState.CancelNextSecretCreateBeforePersisting = null;
                    await delayedCancellationSource.CancelAsync();
                    if (cancellationToken.IsCancellationRequested)
                        return await Task.FromCanceled<HttpResponseMessage>(cancellationToken);
                }
                releaseState.Secrets[envelope.Metadata.Name] = secret;
                if (request.Method == HttpMethod.Post && releaseState.CancelAfterNextSecretCreate is { } cancellationSource)
                {
                    releaseState.CancelAfterNextSecretCreate = null;
                    await cancellationSource.CancelAsync();
                    if (cancellationToken.IsCancellationRequested)
                        return await Task.FromCanceled<HttpResponseMessage>(cancellationToken);
                }
                return JsonResponse(request, request.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK, secret);
            }

            if (request.Method == HttpMethod.Get && path.Contains("/secrets/", StringComparison.Ordinal))
            {
                if (releaseState.CancelOnNextReleaseSecretRead is { } cancellationSource)
                {
                    releaseState.CancelOnNextReleaseSecretRead = null;
                    await cancellationSource.CancelAsync();
                    if (cancellationToken.IsCancellationRequested)
                        return await Task.FromCanceled<HttpResponseMessage>(cancellationToken);
                }

                var name = path[(path.LastIndexOf('/') + 1)..];
                return releaseState.Secrets.TryGetValue(name, out var secret)
                    ? JsonResponse(request, HttpStatusCode.OK, secret)
                    : JsonResponse(request, HttpStatusCode.NotFound, "{ \"code\": 404 }");
            }

            if (request.Method == HttpMethod.Delete && path.Contains("/secrets/", StringComparison.Ordinal))
            {
                var name = path[(path.LastIndexOf('/') + 1)..];
                releaseState.Secrets.Remove(name);
                return JsonResponse(request, HttpStatusCode.OK, "{}");
            }

            if (request.Method == HttpMethod.Delete && path.Contains("/configmaps/", StringComparison.Ordinal))
            {
                if (path == releaseState.FailConfigMapDeletePath)
                    return JsonResponse(request, HttpStatusCode.InternalServerError, """{"code":500}""");
                releaseState.ConfigMaps.Remove(path);
                return JsonResponse(request, HttpStatusCode.OK, "{}");
            }

            if (request.Method == HttpMethod.Get && path == "/apis/example.com/v1")
            {
                releaseState.WidgetDiscoveryRequestCount++;
                if (releaseState.WidgetDiscoveryRequestCount == releaseState.FailWidgetDiscoveryRequestNumber)
                {
                    return JsonResponse(request, HttpStatusCode.InternalServerError, "{ \"code\": 500 }");
                }
                return JsonResponse(request, HttpStatusCode.OK, """
                    {
                      "kind": "APIResourceList",
                      "apiVersion": "v1",
                      "groupVersion": "example.com/v1",
                      "resources": [{ "name": "widgets", "kind": "Widget", "namespaced": true }]
                    }
                    """);
            }

            if (request.Method == HttpMethod.Get && path == "/apis/example.com/v2")
                return JsonResponse(request, HttpStatusCode.NotFound, "{ \"code\": 404 }");

            if (request.Method == HttpMethod.Get && path.Contains("/widgets/", StringComparison.Ordinal))
                return JsonResponse(request, HttpStatusCode.NotFound, "{ \"code\": 404 }");

            if (request.Method == HttpMethod.Post && path.EndsWith("/widgets", StringComparison.Ordinal))
            {
                var widget = await request.Content!.ReadAsStringAsync(cancellationToken);
                var name = JsonDocument.Parse(widget).RootElement.GetProperty("metadata").GetProperty("name").GetString()!;
                releaseState.AppliedWidgetNames.Add(name);
                return JsonResponse(request, HttpStatusCode.Created, widget);
            }

            // ReSharper disable once MergeIntoPattern // HttpMethod instances cannot be used as constant-pattern values.
            if ((request.Method == HttpMethod.Post || request.Method == HttpMethod.Put) &&
                path.Contains("/configmaps", StringComparison.Ordinal))
            {
                if (releaseState.FailNextConfigMapWrite)
                {
                    releaseState.FailNextConfigMapWrite = false;
                    return JsonResponse(request, HttpStatusCode.InternalServerError, "{ \"code\": 500 }");
                }
                if (releaseState.StallNextConfigMapWrite)
                {
                    releaseState.StallNextConfigMapWrite = false;
                    try
                    {
                        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        releaseState.ConfigMapWriteWasCanceled = true;
                        throw;
                    }
                }
                releaseState.AppliedPaths.Add(path);
                var configMap = await request.Content!.ReadAsStringAsync(cancellationToken);
                var name = JsonDocument.Parse(configMap).RootElement.GetProperty("metadata").GetProperty("name").GetString()!;
                var resourcePath = request.Method == HttpMethod.Post ? $"{path}/{name}" : path;
                releaseState.AppliedConfigMapNames.Add(name);
                releaseState.ConfigMapWrites.Add((request.Method, resourcePath, configMap));
                releaseState.ConfigMaps[resourcePath] = configMap;
                return JsonResponse(request, request.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK, configMap);
            }

            // ReSharper disable once MergeIntoPattern // HttpMethod instances cannot be used as constant-pattern values.
            if ((request.Method == HttpMethod.Post || request.Method == HttpMethod.Put) &&
                path.Contains("/deployments", StringComparison.Ordinal))
            {
                var deployment = await request.Content!.ReadAsStringAsync(cancellationToken);
                return JsonResponse(request, request.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK, deployment);
            }

            if (request.Method == HttpMethod.Get && path.Contains("/statefulsets/", StringComparison.Ordinal))
                return JsonResponse(request, HttpStatusCode.NotFound, "{ \"code\": 404 }");

            if ((request.Method == HttpMethod.Post || request.Method == HttpMethod.Put) &&
                path.Contains("/statefulsets", StringComparison.Ordinal))
            {
                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                releaseState.StatefulSetWrites.Add(body);
                return JsonResponse(request, HttpStatusCode.Created, body);
            }
            if (request.Method == HttpMethod.Get && path.Contains("/deployments/", StringComparison.Ordinal))
                return JsonResponse(request, HttpStatusCode.NotFound, "{ \"code\": 404 }");

            if (request.Method == HttpMethod.Get && path.Contains("/horizontalpodautoscalers/", StringComparison.Ordinal))
                return JsonResponse(request, HttpStatusCode.NotFound, "{ \"code\": 404 }");

            // ReSharper disable once MergeIntoPattern // HttpMethod instances cannot be used as constant-pattern values.
            if ((request.Method == HttpMethod.Post || request.Method == HttpMethod.Put) &&
                path.Contains("/horizontalpodautoscalers", StringComparison.Ordinal))
            {
                var hpa = await request.Content!.ReadAsStringAsync(cancellationToken);
                return JsonResponse(request, request.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK, hpa);
            }

            if (request.Method == HttpMethod.Get && path.Contains("/configmaps/", StringComparison.Ordinal))
            {
                releaseState.WaitedPaths.Add(path);
                return releaseState.ConfigMaps.TryGetValue(path, out var configMap)
                    ? JsonResponse(request, HttpStatusCode.OK, configMap)
                    : JsonResponse(request, HttpStatusCode.NotFound, "{ \"code\": 404 }");
            }

            return JsonResponse(request, HttpStatusCode.OK, "{}");
        }

        private static HttpResponseMessage JsonResponse(HttpRequestMessage request, HttpStatusCode statusCode, string content)
            => new(statusCode)
            {
                RequestMessage = request,
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            };

    }

    private sealed class ReleaseLifecycleState
    {
        internal Dictionary<string, string> Secrets { get; } = new(StringComparer.Ordinal);
        internal List<string> DeleteRequestBodies { get; } = [];
        internal List<string> DeletedPaths { get; } = [];
        internal List<string> WaitedPaths { get; } = [];
        internal List<string> AppliedPaths { get; } = [];
        internal List<string> StatefulSetWrites { get; } = [];
        internal List<string> AppliedConfigMapNames { get; } = [];
        internal List<string> AppliedWidgetNames { get; } = [];
        internal List<string> RequestedPaths { get; } = [];
        internal List<(HttpMethod Method, string Path, string Content)> ConfigMapWrites { get; } = [];
        internal Dictionary<string, string> ConfigMaps { get; } = new(StringComparer.Ordinal);
        public bool FailNextSecretCreate { get; set; }
        public bool FailNextSecretUpdate { get; set; }
        public bool CreateNextSecretThenReturnConflict { get; set; }
        internal CancellationTokenSource? CancelOnNextReleaseSecretRead { get; set; }
        internal CancellationTokenSource? CancelAfterNextSecretCreate { get; set; }
        internal CancellationTokenSource? CancelNextSecretCreateBeforePersisting { get; set; }
        internal bool StallNextConfigMapWrite { get; set; }
        internal bool ConfigMapWriteWasCanceled { get; set; }
        internal bool FailNextConfigMapWrite { get; set; }
        internal string? FailConfigMapDeletePath { get; init; }
        internal int FailWidgetDiscoveryRequestNumber { get; set; }
        internal int WidgetDiscoveryRequestCount { get; set; }

        public IReadOnlyList<HelmReleaseRecord> Records(string releaseName)
            => Secrets.Values
                .Select(secret => JsonSerializer.Deserialize<SecretEnvelope>(secret, JsonDefaults)!)
                .Where(secret => string.Equals(secret.Metadata.Labels["name"], releaseName, StringComparison.Ordinal))
                .Select(secret => HelmV3ReleaseCodec.Decode(
                    Encoding.UTF8.GetString(Convert.FromBase64String(secret.Data["release"]))))
                .OrderBy(record => record.Revision)
                .ToList();

        public IReadOnlyDictionary<string, string> Labels(string releaseName, int revision)
            => Secrets.Values
                .Select(secret => JsonSerializer.Deserialize<SecretEnvelope>(secret, JsonDefaults)!)
                .Single(secret =>
                    string.Equals(secret.Metadata.Labels["name"], releaseName, StringComparison.Ordinal) &&
                    string.Equals(secret.Metadata.Labels["version"], revision.ToString(), StringComparison.Ordinal))
                .Metadata.Labels;

        internal void AddRecord(HelmReleaseRecord record)
        {
            var secretName = HelmReleaseStore.SecretName(record.Name, record.Revision);
            Secrets[secretName] = JsonSerializer.Serialize(new SecretEnvelope
            {
                Metadata = new SecretMetadata
                {
                    Name = secretName,
                    Labels = new Dictionary<string, string>
                    {
                        ["name"] = record.Name,
                        ["owner"] = "helm",
                        ["status"] = record.Status,
                        ["version"] = record.Revision.ToString()
                    }
                },
                Data = new Dictionary<string, string>
                {
                    ["release"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(HelmV3ReleaseCodec.Encode(record)))
                }
            }, JsonDefaults);
        }

        internal static readonly JsonSerializerOptions JsonDefaults = new(JsonSerializerDefaults.Web);

        internal sealed class SecretEnvelope
        {
            public required SecretMetadata Metadata { get; init; }
            public required Dictionary<string, string> Data { get; init; }
        }

        internal sealed class SecretMetadata
        {
            public required string Name { get; init; }
            public required Dictionary<string, string> Labels { get; init; }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReleaseLifecycle_UninstallDeletesResourcesIntroducedByAFailedRevision(bool keepHistory)
    {
        var chartDir = await CreateMinimalChartAsync("failed-revision-purge-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: retained
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "failed-revision-purge",
            Chart = chartDir
        }));

        await File.AppendAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """

            ---
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: introduced-by-failed-revision
            """);
        releaseState.FailNextSecretCreate = true;
        await Assert.ThrowsAsync<HttpOperationException>(async () =>
            await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "failed-revision-purge",
                Chart = chartDir
            })));

        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "failed-revision-purge",
            Namespace = "test-ns",
            KeepHistory = keepHistory
        });

        Assert.Equal(0, uninstall.ExitCode);
        Assert.Contains(releaseState.DeletedPaths, path =>
            path.EndsWith("/configmaps/introduced-by-failed-revision", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReleaseLifecycle_UninstallIgnoresObsoleteFailedRevisionApisThatNeedNoDelete()
    {
        var chartDir = await CreateMinimalChartAsync("obsolete-failed-api-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "widget.yaml"), """
            apiVersion: example.com/v1
            kind: Widget
            metadata:
              name: shared-widget
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "obsolete-failed-api",
            Chart = chartDir,
            Wait = false
        }));
        var deployed = Assert.Single(releaseState.Records("obsolete-failed-api"));
        releaseState.AddRecord(deployed with
        {
            Revision = 2,
            Status = "failed",
            Manifest = """
                apiVersion: example.com/v2
                kind: Widget
                metadata:
                  name: shared-widget
                ---
                apiVersion: example.com/v2
                kind: Widget
                metadata:
                  name: retained-obsolete-widget
                  annotations:
                    helm.sh/resource-policy: keep
                """
        });
        releaseState.RequestedPaths.Clear();

        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "obsolete-failed-api",
            Namespace = "test-ns"
        });

        Assert.Equal(0, uninstall.ExitCode);
        Assert.Contains("Kept Widget/test-ns/retained-obsolete-widget", uninstall.StandardOutput);
        Assert.DoesNotContain(releaseState.RequestedPaths, path =>
            string.Equals(path, "/apis/example.com/v2", StringComparison.Ordinal));
        Assert.Equal(1, releaseState.DeletedPaths.Count(path =>
            path.EndsWith("/widgets/shared-widget", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ReleaseLifecycle_UninstallWaitSeparatesMultipleFailedRevisionManifests()
    {
        var chartDir = await CreateMinimalChartAsync("failed-revision-wait-chart");
        var templatePath = Path.Combine(chartDir, "templates", "configmap.yaml");
        await File.WriteAllTextAsync(templatePath, """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: retained
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "failed-revision-wait",
            Chart = chartDir
        }));

        await WriteRetainedAndIntroducedConfigMapAsync(templatePath, "introduced-by-first-failure");
        releaseState.FailNextSecretCreate = true;
        await Assert.ThrowsAsync<HttpOperationException>(async () =>
            await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "failed-revision-wait",
                Chart = chartDir
            })));

        await WriteRetainedAndIntroducedConfigMapAsync(templatePath, "introduced-by-second-failure");
        releaseState.FailNextSecretCreate = true;
        await Assert.ThrowsAsync<HttpOperationException>(async () =>
            await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
            {
                ReleaseName = "failed-revision-wait",
                Chart = chartDir
            })));

        var uninstall = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "failed-revision-wait",
            Namespace = "test-ns",
            Wait = true,
            TimeoutSeconds = 1
        });

        Assert.Equal(0, uninstall.ExitCode);
        Assert.Contains(releaseState.WaitedPaths, path =>
            path.EndsWith("/configmaps/introduced-by-first-failure", StringComparison.Ordinal));
        Assert.Contains(releaseState.WaitedPaths, path =>
            path.EndsWith("/configmaps/introduced-by-second-failure", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ReleaseLifecycle_UninstallWaitFallsBackOnlyWhenTimeoutIsOmitted(int nonPositiveTimeout)
    {
        var chartDir = await CreateMinimalChartAsync("uninstall-timeout-contract-chart");
        await File.WriteAllTextAsync(Path.Combine(chartDir, "templates", "configmap.yaml"), """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: app-config
            """);
        var releaseState = new ReleaseLifecycleState();
        var client = CreateLifecycleClient(releaseState);
        await DrainAsync(client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
        {
            ReleaseName = "uninstall-timeout-contract",
            Namespace = "test-ns",
            Chart = chartDir
        }));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "uninstall-timeout-contract",
            Namespace = "test-ns",
            Wait = true,
            TimeoutSeconds = nonPositiveTimeout
        }));

        Assert.Contains(releaseState.DeletedPaths, path =>
            path.EndsWith("/configmaps/app-config", StringComparison.Ordinal));
        Assert.Single(releaseState.Secrets.Values);

        var completed = await client.UninstallAsync(new HelmUninstallRequest
        {
            ReleaseName = "uninstall-timeout-contract",
            Namespace = "test-ns",
            Wait = true,
            TimeoutSeconds = null
        });

        Assert.Equal(0, completed.ExitCode);
        Assert.Empty(releaseState.Secrets);
    }

    private sealed class StaticHelmOptionsProvider(HelmExecutionOptions options) : IHelmOptionsProvider
    {

        public StaticHelmOptionsProvider()
            : this(new HelmExecutionOptions { DefaultNamespace = "default" })
        {
        }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(options);
    }

    private sealed class RecordingKubernetesHandler(HttpStatusCode secretListStatus = HttpStatusCode.OK) : DelegatingHandler
    {
        private readonly List<(HttpMethod Method, string PathAndQuery)> _requests = [];

        public IReadOnlyList<(HttpMethod Method, string PathAndQuery)> Requests => _requests;

        public int DisposeCount { get; private set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeCount++;
            base.Dispose(disposing);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _requests.Add((request.Method, request.RequestUri?.PathAndQuery ?? string.Empty));

            if (request.Method == HttpMethod.Get &&
                request.RequestUri?.AbsolutePath.EndsWith("/secrets", StringComparison.Ordinal) == true)
            {
                var content = secretListStatus == HttpStatusCode.OK
                    ? """
                      {
                        "kind": "SecretList",
                        "apiVersion": "v1",
                        "metadata": {},
                        "items": []
                      }
                      """
                    : """
                      {
                        "kind": "Status",
                        "apiVersion": "v1",
                        "status": "Failure",
                        "code": 404
                      }
                      """;

                return Task.FromResult(JsonResponse(request, secretListStatus, content));
            }

            if (request.Method == HttpMethod.Post &&
                request.RequestUri?.AbsolutePath.EndsWith("/secrets", StringComparison.Ordinal) == true)
            {
                return Task.FromResult(JsonResponse(request, HttpStatusCode.Created, """
                    {
                      "kind": "Secret",
                      "apiVersion": "v1",
                      "metadata": { "name": "sh.helm.release.v1.test.v1" }
                    }
                    """));
            }

            if (request.Method == HttpMethod.Get &&
                request.RequestUri?.AbsolutePath.StartsWith("/api/v1/namespaces/", StringComparison.Ordinal) == true)
            {
                return Task.FromResult(JsonResponse(request, HttpStatusCode.NotFound, """
                    {
                      "kind": "Status",
                      "apiVersion": "v1",
                      "status": "Failure",
                      "code": 404
                    }
                    """));
            }

            if (request.Method == HttpMethod.Post &&
                string.Equals(request.RequestUri?.AbsolutePath, "/api/v1/namespaces", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse(request, HttpStatusCode.Created, """
                    {
                      "kind": "Namespace",
                      "apiVersion": "v1",
                      "metadata": { "name": "test-ns" }
                    }
                    """));
            }

            return Task.FromResult(JsonResponse(request, HttpStatusCode.OK, "{}"));
        }

        private static HttpResponseMessage JsonResponse(HttpRequestMessage request, HttpStatusCode statusCode, string content)
            => new(statusCode)
            {
                RequestMessage = request,
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            };
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
