using System.Net;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.Chart;
using HelmSharp.Release;
using k8s.Models;

namespace HelmSharp.Tests;

public sealed class DeploymentResultTests : IDisposable
{
    private const string Marker = "fixture-private-data";
    private const string Secrets = "/api/v1/namespaces/team/secrets";
    private const string Maps = "/api/v1/namespaces/team/configmaps";
    private const string Jobs = "/apis/batch/v1/namespaces/team/jobs";
    private const string Map = "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: sample\ndata:\n  key: " + Marker;
    private const string Denied = """{"code":403,"message":"fixture-private-data"}""";
    private readonly DirectoryInfo _chart = Directory.CreateTempSubdirectory("deployment-result-");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Dispose() => _chart.Delete(recursive: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpgradeDispatchPreservesValuesLabelsAndTerminalWriteOrder(bool reuse)
    {
        var request = Request();
        request.ResetValues = !reuse;
        request.ReuseValues = reuse;
        request.ValuesContent = "current: supplied";
        request.Labels = new() { ["team"] = "blue" };
        request.MaxHistory = 1;
        var previous = Record(2) with
        {
            ValuesYaml = "original: retained",
            Labels = new() { ["owner-id"] = "fixture", ["team"] = "red" }
        };
        var history = new[] { Record(1, "superseded"), previous };
        KubernetesApiHandler Scenario()
        {
            static string Items(IEnumerable<HelmReleaseRecord> records)
                => JsonSerializer.Serialize(new
                {
                    items = records.Select(record => HelmReleaseStore.BuildSecret(record, null, record.UpdatedAt))
                }, Json);

            return Cluster(history)
                .Respond(HttpMethod.Get, Secrets, HttpStatusCode.OK, Items(history))
                .Respond(HttpMethod.Get, Secrets, HttpStatusCode.OK,
                    Items([history[0], previous with { Status = "superseded" }, Record(3)]))
                .Respond(HttpMethod.Post, Maps, HttpStatusCode.Created)
                .Respond(HttpMethod.Delete, Secrets + "/sh.helm.release.v1.demo.v2", HttpStatusCode.OK)
                .Respond(HttpMethod.Delete, Secrets + "/sh.helm.release.v1.demo.v1", HttpStatusCode.OK);
        }

        var handler = Scenario();
        var stream = Client(handler).UpgradeInstallStreamAsync(request);
        Assert.Empty(handler.Requests);
        var lines = await AsyncEnumerableTestExtensions.CollectAsync(stream);
        Assert.Equal([$"Loading chart {request.Chart}", "Applied ConfigMap/team/sample",
            "Release demo revision 3 deployed (1 resources)"], lines);
        var release = Assert.Single(CreatedReleases(handler));
        Assert.Equal((3, "deployed", "Upgrade complete"), (release.Revision, release.Status, release.Description));
        Assert.Equal("fixture", release.Labels!["owner-id"]);
        Assert.Equal("blue", release.Labels["team"]);
        var values = HelmYaml.DeserializeDictionary(release.ValuesYaml);
        Assert.Equal("supplied", values["current"]);
        Assert.Equal(reuse, values.ContainsKey("original"));
        if (reuse)
            Assert.Equal("retained", values["original"]);

        static string[] Writes(KubernetesApiHandler h) => h.Requests
            .Where(r => r.Method != HttpMethod.Get)
            .Select(r => r.Method + " " + r.PathAndQuery.Split('?')[0]).ToArray();
        var v2 = Secrets + "/sh.helm.release.v1.demo.v2";
        Assert.Equal(["POST " + Maps, "POST " + Secrets, "PUT " + v2, "DELETE " + v2,
            "DELETE " + Secrets + "/sh.helm.release.v1.demo.v1"], Writes(handler));

        var buffered = Scenario();
        var command = await Client(buffered).UpgradeInstallAsync(request);
        Assert.Equal(0, command.ExitCode);
        Assert.Empty(command.StandardError);
        Assert.Equal(string.Concat(lines.Select(line => line + Environment.NewLine)), command.StandardOutput);
        Assert.Equal(Writes(handler), Writes(buffered));

        var typed = Scenario();
        var result = await Client(typed).UpgradeInstallResultAsync(request);
        Assert.True(result.Succeeded);
        Assert.True(result.Value!.IsUpgrade);
        Assert.Equal(3, result.Evidence!.PersistedRevision);
        Assert.Equal(Writes(handler), Writes(typed));
    }

    [Fact]
    public async Task DispatcherAndDirectUpgradeShareTheSameHistoryAndEffects()
    {
        var request = Request();
        request.ReuseValues = true;
        var previous = Record(1) with { ValuesYaml = "stored: value" };
        KubernetesApiHandler Scenario() => Cluster(previous)
            .Respond(HttpMethod.Post, Maps, HttpStatusCode.Created);

        var dispatched = Scenario();
        var contexts = new OperationContextFactory(new Options());
        var charts = new ChartResolver(contexts, _ => throw new Xunit.Sdk.XunitException("Unexpected repository."));
        var sessions = new ReleaseSessionFactory((_, _, _, _) =>
            Task.FromResult(KubernetesTestClientBuilder.Create(dispatched)));
        var dispatcher = new UpgradeInstallOperation(contexts, charts, sessions);
        var output = await AsyncEnumerableTestExtensions.CollectAsync(dispatcher.ExecuteStreamAsync(request, default));

        var direct = Scenario();
        var client = KubernetesTestClientBuilder.Create(direct);
        using var session = new ReleaseSession(client, new HelmReleaseStore(client));
        var history = await session.Store.HistoryAsync("demo", "team", default);
        var chart = await HelmChartLoader.LoadAsync(request.Chart, default);
        var deployment = new DeploymentExecution(
            request, new HelmExecutionOptions(), chart, session, history, 2, "team", 15, null);
        var lines = await AsyncEnumerableTestExtensions.CollectAsync(
            UpgradeOperation.ExecuteAsync(deployment, new(), default));

        Assert.Equal(output.Skip(1), lines);
        Assert.Equal(dispatched.Requests.Select(r => (r.Method, r.PathAndQuery)),
            direct.Requests.Select(r => (r.Method, r.PathAndQuery)));
        var saved = Assert.Single(CreatedReleases(direct));
        Assert.Equal(Assert.Single(CreatedReleases(dispatched)).ValuesYaml, saved.ValuesYaml);
        Assert.Equal("value", HelmYaml.DeserializeDictionary(saved.ValuesYaml)["stored"]);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public async Task OnlyRestorationMetadataGetsASecondWrite(bool restoration, int expectedWrites)
    {
        var handler = Cluster().Respond(HttpMethod.Post, Secrets, HttpStatusCode.Forbidden, Denied);
        using var client = KubernetesTestClientBuilder.Create(handler);
        var store = new HelmReleaseStore(client);
        var record = Record(2, "failed") with { AppliedManifest = Map };
        if (restoration)
            await ReleaseLifecycleCoordinator.SaveRestorationEvidenceAsync(store, record, null);
        else
            await ReleaseLifecycleCoordinator.SaveFailureEvidenceAsync(store, record, null);

        var records = CreatedReleases(handler).ToArray();
        Assert.Equal(expectedWrites, records.Length);
        Assert.All(records, r => Assert.Equal((2, "failed", Map), (r.Revision, r.Status, r.AppliedManifest)));
    }

    [Fact]
    public async Task UpgradeStreamDisposalAfterApplyDoesNotCommitOrRecover()
    {
        var handler = Cluster(Record(1)).Respond(HttpMethod.Post, Maps, HttpStatusCode.Created);
        var request = Request();
        request.Atomic = true;
        await using (var iterator = Client(handler).UpgradeInstallStreamAsync(request).GetAsyncEnumerator())
        {
            Assert.True(await iterator.MoveNextAsync());
            Assert.Equal($"Loading chart {request.Chart}", iterator.Current);
            Assert.Empty(handler.Requests);
            Assert.True(await iterator.MoveNextAsync());
            Assert.Equal("Applied ConfigMap/team/sample", iterator.Current);
        }

        Assert.Equal(Maps, Assert.Single(handler.Requests, r => r.Method != HttpMethod.Get).PathAndQuery);
    }

    [Fact]
    public async Task UpgradeWaitFailureRecordsOnlyTheAttemptedRevision()
    {
        const string job = "apiVersion: batch/v1\nkind: Job\nmetadata:\n  name: probe";
        var handler = Cluster(Record(1) with { Manifest = job })
            .Respond(HttpMethod.Get, Jobs + "/probe", HttpStatusCode.NotFound, """{"code":404}""")
            .Respond(HttpMethod.Post, Jobs, HttpStatusCode.Created)
            .Respond(HttpMethod.Get, Jobs + "/probe", HttpStatusCode.OK, """
                {"metadata":{"name":"probe"},"status":{"conditions":[{"type":"Failed","status":"True","reason":"fixture"}]}}
                """);
        var request = Request(job);
        request.Wait = request.WaitForJobs = true;
        var result = await Client(handler).UpgradeInstallResultAsync(request);

        Assert.False(result.Succeeded);
        Assert.Equal(HelmOperationPhase.Wait, Assert.Single(result.Diagnostics).Phase);
        Assert.Equal(2, result.Evidence!.PersistedRevision);
        var failed = Assert.Single(CreatedReleases(handler));
        Assert.Equal((2, "failed"), (failed.Revision, failed.Status));
        Assert.StartsWith("Upgrade failed: ", failed.Description);
        Assert.DoesNotContain(handler.Requests, r => r.Method == HttpMethod.Put || r.Method == HttpMethod.Delete);
    }

    [Theory]
    [InlineData(HttpStatusCode.Created, 3, 0)]
    [InlineData(HttpStatusCode.Forbidden, 4, 2)]
    public async Task AtomicUpgradeRetriesOnlyTheRestorationRecordOnce(
        HttpStatusCode finalStatus, int writes, int saveErrors)
    {
        var handler = Cluster(Record(1))
            .Respond(HttpMethod.Post, Maps, HttpStatusCode.Forbidden, Denied)
            .Respond(HttpMethod.Post, Maps, HttpStatusCode.Created)
            .Respond(HttpMethod.Post, Secrets, HttpStatusCode.Created)
            .Respond(HttpMethod.Post, Secrets, HttpStatusCode.Created)
            .Respond(HttpMethod.Post, Secrets, finalStatus, Denied)
            .Respond(HttpMethod.Post, Secrets, finalStatus, Denied);
        var request = Request();
        request.Atomic = true;
        var result = await Client(handler).UpgradeInstallResultAsync(request);

        Assert.False(result.Succeeded);
        Assert.Equal("kube.forbidden", result.Diagnostics[0].Code);
        Assert.Equal(saveErrors, result.Diagnostics.Count(d => d.Code == "storage.save"));
        Assert.Equal(HelmRecoveryState.Succeeded, result.Evidence!.Recovery);
        var records = CreatedReleases(handler).ToArray();
        Assert.Equal(writes, records.Length);
        Assert.All(records, r => Assert.Equal((2, "failed"), (r.Revision, r.Status)));
        Assert.Contains(Marker, records[^1].AppliedManifest);
        Assert.Equal(2, handler.Requests.Count(r => r.Method == HttpMethod.Post && r.PathAndQuery == Maps));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 5)]
    public async Task FreshInstallStreamsOnlyInstallHooksAndCommitsOneTerminalRevision(bool retained, int revision)
    {
        var request = Request(Map + "\n---\n" + """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: check
              annotations:
                helm.sh/hook: pre-install,post-install
                helm.sh/hook-delete-policy: hook-failed
            """);
        request.DisableHooks = false;
        request.Labels = new() { ["current"] = "yes" };
        var history = retained
            ? new[] { Record(4, "uninstalled") with { Labels = new() { ["previous"] = "no" } } }
            : Array.Empty<HelmReleaseRecord>();
        var handler = Cluster(history).RespondAlways(HttpMethod.Post, Maps, HttpStatusCode.Created);
        var output = await AsyncEnumerableTestExtensions.CollectAsync(Client(handler).UpgradeInstallStreamAsync(request));

        string[] expected =
        [
            $"Loading chart {request.Chart}",
            "Applying hook PreInstall: ConfigMap/check",
            "  Hook resource applied: ConfigMap/team/check",
            "Applied ConfigMap/team/sample",
            "Applying hook PostInstall: ConfigMap/check",
            "  Hook resource applied: ConfigMap/team/check",
            $"Release demo revision {revision} deployed (1 resources)"
        ];
        Assert.Equal(expected, output);
        var release = Assert.Single(CreatedReleases(handler));
        Assert.Equal((revision, "deployed", "Install complete"), (release.Revision, release.Status, release.Description));
        Assert.Equal("Succeeded", Assert.Single(release.Hooks).LastRunPhase);
        Assert.Equal("yes", release.Labels!["current"]);
        Assert.False(release.Labels.ContainsKey("previous"));
        Assert.Contains(Marker, release.Manifest);
        Assert.DoesNotContain("helm.sh/hook", release.Manifest);
        Assert.Equal([Maps, Maps, Maps, Secrets],
            handler.Requests.Where(r => r.Method != HttpMethod.Get).Select(r => r.PathAndQuery));

        var direct = Cluster(history).RespondAlways(HttpMethod.Post, Maps, HttpStatusCode.Created);
        var client = KubernetesTestClientBuilder.Create(direct);
        using var session = new ReleaseSession(client, new HelmReleaseStore(client));
        var chart = await HelmChartLoader.LoadAsync(request.Chart, default);
        var deployment = new DeploymentExecution(
            request, new HelmExecutionOptions(), chart, session, history, revision, "team", 15, null);
        var directOutput = await AsyncEnumerableTestExtensions.CollectAsync(
            InstallOperation.ExecuteAsync(deployment, new(), default));
        Assert.Equal(expected.Skip(1), directOutput);
        Assert.Equal(release.Manifest, Assert.Single(CreatedReleases(direct)).Manifest);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FreshInstallCleanupStreamsAfterFailedSaveAndPreservesOriginalFailure(bool atomic)
    {
        var request = Request();
        request.Atomic = atomic;
        request.CleanupOnFail = !atomic;
        var handler = Cluster()
            .Respond(HttpMethod.Post, Maps, HttpStatusCode.Created)
            .Respond(HttpMethod.Post, Secrets, HttpStatusCode.Forbidden, Denied)
            .Respond(HttpMethod.Delete, Maps + "/sample", HttpStatusCode.OK);
        var lines = new List<string>();
        var failure = await Assert.ThrowsAsync<k8s.Autorest.HttpOperationException>(async () =>
        {
            await foreach (var line in Client(handler).UpgradeInstallStreamAsync(request))
                lines.Add(line);
        });

        Assert.Equal(HttpStatusCode.Forbidden, failure.Response.StatusCode);
        Assert.Equal("Applied ConfigMap/team/sample", lines[1]);
        Assert.Equal("Cleaned up ConfigMap/team/sample", lines[^1]);
        Assert.DoesNotContain(lines, line => line.Contains("deployed", StringComparison.Ordinal));
        Assert.Equal([Maps, Secrets, Secrets, Maps + "/sample", Secrets],
            handler.Requests.Where(r => r.Method != HttpMethod.Get).Select(r => r.PathAndQuery));
        var releases = CreatedReleases(handler).ToArray();
        Assert.Equal(["deployed", "failed", "failed"], releases.Select(r => r.Status));
        Assert.All(releases, r => Assert.Equal(1, r.Revision));
        Assert.StartsWith("Install failed: ", releases[1].Description);
        Assert.Contains(Marker, releases[1].AppliedManifest);
        Assert.Equal(string.Empty, releases[2].AppliedManifest);
        Assert.Null(releases[2].DeletedManifest);
    }

    [Fact]
    public async Task FailedPreInstallHookRecordsFailureWithoutDeletingTheMainManifest()
    {
        var request = Request(Map + "\n---\n" + """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: check
              annotations:
                helm.sh/hook: pre-install
                helm.sh/hook-delete-policy: hook-succeeded
            """);
        request.DisableHooks = false;
        request.Atomic = true;
        var handler = Cluster().Respond(HttpMethod.Post, Maps, HttpStatusCode.Forbidden, Denied);
        var result = await Client(handler).UpgradeInstallResultAsync(request);

        Assert.False(result.Succeeded);
        Assert.Equal(HelmOperationPhase.Hook, result.Diagnostics[0].Phase);
        Assert.Equal(HelmRecoveryState.NotAttempted, result.Evidence!.Recovery);
        Assert.Equal(1, result.Evidence.PersistedRevision);
        Assert.Equal([Maps, Secrets],
            handler.Requests.Where(r => r.Method != HttpMethod.Get).Select(r => r.PathAndQuery));
        var failed = Assert.Single(CreatedReleases(handler));
        Assert.Equal("failed", failed.Status);
        Assert.Equal("Failed", Assert.Single(failed.Hooks).LastRunPhase);
        Assert.Equal(string.Empty, failed.AppliedManifest);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public async Task CleanupRecordsDeletionEvidenceOnlyForAnUpgradeRetry(bool retry, int revision)
    {
        var handler = retry ? Cluster(Record(1, "failed")) : Cluster();
        handler.Respond(HttpMethod.Post, Maps, HttpStatusCode.Created)
            .Respond(HttpMethod.Post, Secrets, HttpStatusCode.Forbidden, Denied)
            .Respond(HttpMethod.Delete, Maps + "/sample", HttpStatusCode.OK);
        var request = Request();
        request.CleanupOnFail = true;
        var result = await Client(handler).UpgradeInstallResultAsync(request);

        Assert.False(result.Succeeded);
        Assert.Equal(HelmClusterMutation.Partial, result.ClusterMutation);
        Assert.Equal(HelmRecoveryState.Succeeded, result.Evidence!.Recovery);
        Assert.Equal(revision, result.Evidence.PersistedRevision);
        var failed = CreatedReleases(handler).Last();
        Assert.Equal("failed", failed.Status);
        Assert.Equal(string.Empty, failed.AppliedManifest);
        if (retry)
            Assert.Contains(Marker, failed.DeletedManifest);
        else
            Assert.Null(failed.DeletedManifest);
    }

    [Fact]
    public async Task FailedInstallEvidenceSurvivesARejectedRecordAndPreservesAttemptedState()
    {
        var handler = Cluster().Respond(HttpMethod.Post, Secrets, HttpStatusCode.Forbidden, Denied);
        using var client = KubernetesTestClientBuilder.Create(handler);
        var attempt = new DeploymentAttempt();
        attempt.Target("demo", "team", 1, isUpgrade: false, preview: false);
        attempt.Enter(DeploymentStage.Apply);
        var original = Record(1);
        var error = new InvalidOperationException("apply failed");
        var failed = await ReleaseLifecycleCoordinator.RecordFailureAsync(
            new HelmReleaseStore(client), original, attempt, error, isUpgrade: false, appliedManifest: Map);

        Assert.Equal("deployed", original.Status);
        Assert.Equal("failed", failed.Status);
        Assert.Equal("Install failed: apply failed", failed.Description);
        Assert.Equal(Map, failed.AppliedManifest);
        Assert.Equal(Map, Assert.Single(CreatedReleases(handler)).AppliedManifest);
        var result = attempt.Failed(attempt.Classify(error)!);
        Assert.Equal(["kube.failed", "storage.save"], result.Diagnostics.Select(d => d.Code));
        Assert.Null(result.Evidence!.PersistedRevision);
    }

    [Fact]
    public async Task FreshInstallReuseValuesIsRejectedBeforeMutation()
    {
        var request = Request();
        request.ReuseValues = true;
        var handler = Cluster();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Client(handler).UpgradeInstallAsync(request));
        Assert.Equal("ReuseValues requires an existing release.", error.Message);
        Assert.Equal(HttpMethod.Get, Assert.Single(handler.Requests).Method);

        var typed = Cluster();
        var result = await Client(typed).UpgradeInstallResultAsync(request);
        Assert.Equal("release.not_found", Assert.Single(result.Diagnostics).Code);
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        Assert.Equal(1, result.Evidence!.AttemptedRevision);
        Assert.Null(result.Evidence.PersistedRevision);
        Assert.Equal(HttpMethod.Get, Assert.Single(typed.Requests).Method);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 3)]
    public async Task ReturnsTheSelectedRevisionAndSavesOnce(bool upgrade, int revision)
    {
        var handler = upgrade ? Cluster(Record(1), Record(2, "failed")) : Cluster();
        handler.Respond(HttpMethod.Post, Maps, HttpStatusCode.Created);
        var result = await Client(handler).UpgradeInstallResultAsync(Request());

        Assert.True(result.Succeeded);
        var value = Assert.IsType<HelmDeployment>(result.Value);
        Assert.Equal(("demo", "team", revision), (value.Name, value.Namespace, value.Revision));
        Assert.Equal(upgrade, value.IsUpgrade);
        Assert.False(value.IsDryRun);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(HelmClusterMutation.Succeeded, result.ClusterMutation);
        Assert.Equal(revision, result.Evidence!.AttemptedRevision);
        Assert.Equal(revision, result.Evidence.PersistedRevision);
        Assert.Equal(HelmRecoveryState.NotAttempted, result.Evidence.Recovery);
        Assert.Equal("deployed", Assert.Single(CreatedReleases(handler)).Status);
        Assert.Single(handler.Requests, r => r.Method == HttpMethod.Post && r.PathAndQuery == Maps);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task PreviewIsNotAWriteReceiptAndBothLegacyFormsKeepTheirOutput()
    {
        var request = Request();
        request.DryRun = request.DryRunIsUpgrade = true;
        request.DryRunRevision = 7;
        var client = OfflineClient();
        var preview = await client.UpgradeInstallResultAsync(request);
        Assert.True(preview.Succeeded);
        Assert.True(preview.Value!.IsDryRun);
        Assert.True(preview.Value.IsUpgrade);
        Assert.Equal(7, preview.Value.Revision);
        Assert.Null(preview.Evidence!.AttemptedRevision);
        Assert.Null(preview.Evidence.PersistedRevision);
        Assert.Equal(HelmClusterMutation.None, preview.ClusterMutation);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(preview));

        var lines = await AsyncEnumerableTestExtensions.CollectAsync(client.UpgradeInstallStreamAsync(request));
        var output = await client.UpgradeInstallAsync(request);
        Assert.Equal($"Loading chart {request.Chart}", lines.First());
        Assert.Contains(Marker, lines[1]);
        Assert.Equal("Release demo dry run complete", lines.Last());
        Assert.Equal(string.Concat(lines.Select(line => line + Environment.NewLine)), output.StandardOutput);
        Assert.Empty(output.StandardError);
    }

    [Fact]
    public async Task ValidationAndCallerCancellationPrecedeSessionCreation()
    {
        var client = OfflineClient();
        var request = Request();
        request.Force = true;
        var result = await client.UpgradeInstallResultAsync(request);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(("validation.unsupported", "Force"), (diagnostic.Code, diagnostic.Field));
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        await Assert.ThrowsAsync<NotSupportedException>(() => client.UpgradeInstallAsync(request));
        request.Force = false;
        request.TimeoutSeconds = 0;
        var invalid = await client.UpgradeInstallResultAsync(request);
        Assert.Equal("TimeoutSeconds", Assert.Single(invalid.Diagnostics).Field);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.UpgradeInstallResultAsync(request, new CancellationToken(true)));
        await Assert.ThrowsAsync<ArgumentNullException>(() => client.UpgradeInstallResultAsync(null!));
    }

    [Theory]
    [InlineData(false, "release.not_found")]
    [InlineData(true, "release.pending")]
    public async Task ConflictAndMissingReleaseAreReadOnly(bool pending, string code)
    {
        var handler = pending ? Cluster(Record(3, "pending-upgrade")) : Cluster();
        var request = Request();
        request.Install = false;
        var result = await Client(handler).UpgradeInstallResultAsync(request);
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        Assert.Null(result.Evidence!.AttemptedRevision);
        Assert.Null(result.Evidence.PersistedRevision);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(code, diagnostic.Code);
        Assert.Equal(pending ? 3 : (int?)null, diagnostic.Revision);
        Assert.Equal(HttpMethod.Get, Assert.Single(handler.Requests).Method);
    }

    [Theory]
    [InlineData(HttpStatusCode.Created, HelmRecoveryState.Succeeded, HelmClusterMutation.Partial)]
    [InlineData(HttpStatusCode.Forbidden, HelmRecoveryState.Failed, HelmClusterMutation.Partial)]
    [InlineData(HttpStatusCode.InternalServerError, HelmRecoveryState.Unknown, HelmClusterMutation.Unknown)]
    public async Task AtomicUpgradeObservesActualRestorationNotTheRequestFlag(
        HttpStatusCode restoreResponse, HelmRecoveryState recovery, HelmClusterMutation mutation)
    {
        var handler = Cluster(Record(1))
            .Respond(HttpMethod.Post, Maps, HttpStatusCode.Forbidden, Denied)
            .Respond(HttpMethod.Post, Maps, restoreResponse);
        var request = Request();
        request.Atomic = true;
        var result = await Client(handler).UpgradeInstallResultAsync(request);

        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Equal(mutation, result.ClusterMutation);
        Assert.Equal(2, result.Evidence!.AttemptedRevision);
        Assert.Equal(2, result.Evidence.PersistedRevision);
        Assert.Equal(recovery, result.Evidence.Recovery);
        Assert.Equal(HelmOperationPhase.Apply, result.Diagnostics[0].Phase);
        Assert.Equal("kube.forbidden", result.Diagnostics[0].Code);
        Assert.Equal(2, handler.Requests.Count(r => r.Method == HttpMethod.Post && r.PathAndQuery == Maps));
        Assert.Equal("failed", CreatedReleases(handler).First().Status);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task WaitFailurePersistsAFailedAttemptWithoutReportingADeployment()
    {
        var handler = Cluster()
            .Respond(HttpMethod.Get, Jobs + "/probe", HttpStatusCode.NotFound, """{"code":404}""")
            .Respond(HttpMethod.Post, Jobs, HttpStatusCode.Created)
            .Respond(HttpMethod.Get, Jobs + "/probe", HttpStatusCode.OK, """
                {"metadata":{"name":"probe"},"status":{"conditions":[{"type":"Failed","status":"True","reason":"fixture-private-data"}]}}
                """);
        var request = Request("apiVersion: batch/v1\nkind: Job\nmetadata:\n  name: probe");
        request.Wait = request.WaitForJobs = true;
        var result = await Client(handler).UpgradeInstallResultAsync(request);

        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Equal(HelmOperationPhase.Wait, Assert.Single(result.Diagnostics).Phase);
        Assert.Equal(HelmClusterMutation.Partial, result.ClusterMutation);
        Assert.Equal(1, result.Evidence!.PersistedRevision);
        Assert.Equal(HelmRecoveryState.NotAttempted, result.Evidence.Recovery);
        Assert.Equal("failed", Assert.Single(CreatedReleases(handler)).Status);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, HttpStatusCode.Created, HelmClusterMutation.Partial, 1)]
    [InlineData(HttpStatusCode.InternalServerError, HttpStatusCode.Created, HelmClusterMutation.Unknown, 1)]
    [InlineData(HttpStatusCode.Forbidden, HttpStatusCode.InternalServerError, HelmClusterMutation.Unknown, null)]
    public async Task FailedSaveSeparatesAttemptedFromConfirmedRevision(
        HttpStatusCode finalStatus, HttpStatusCode failureStatus, HelmClusterMutation mutation, int? persisted)
    {
        var handler = Cluster()
            .Respond(HttpMethod.Post, Maps, HttpStatusCode.Created)
            .Respond(HttpMethod.Post, Secrets, finalStatus, """{"message":"fixture-private-data"}""")
            .Respond(HttpMethod.Post, Secrets, failureStatus);
        var result = await Client(handler).UpgradeInstallResultAsync(Request());

        Assert.False(result.Succeeded);
        Assert.Equal(mutation, result.ClusterMutation);
        Assert.Equal("storage.save", result.Diagnostics[0].Code);
        Assert.Equal(1, result.Evidence!.AttemptedRevision);
        Assert.Equal(persisted, result.Evidence.PersistedRevision);
        Assert.Equal(["deployed", "failed"], CreatedReleases(handler).Select(record => record.Status));
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task ARejectedFirstApplyAndRejectedFailureRecordConfirmNoWriteTookEffect()
    {
        var handler = Cluster()
            .Respond(HttpMethod.Post, Maps, HttpStatusCode.Forbidden, Denied)
            .Respond(HttpMethod.Post, Secrets, HttpStatusCode.Forbidden, Denied);
        var result = await Client(handler).UpgradeInstallResultAsync(Request());
        Assert.False(result.Succeeded);
        Assert.Equal(HelmClusterMutation.Failed, result.ClusterMutation);
        Assert.Null(result.Evidence!.PersistedRevision);
        Assert.Equal(["kube.forbidden", "storage.save"], result.Diagnostics.Select(d => d.Code));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "kube.crd_skipped", HelmClusterMutation.Succeeded)]
    [InlineData(HttpStatusCode.InternalServerError, "kube.unconfirmed", HelmClusterMutation.Unknown)]
    public async Task OptionalCrdFailureDistinguishesAWarningFromAnUnconfirmedWrite(
        HttpStatusCode response, string code, HelmClusterMutation mutation)
    {
        var request = Request();
        request.SkipCRDs = false;
        var crds = _chart.CreateSubdirectory("crds");
        File.WriteAllText(Path.Combine(crds.FullName, "item.yaml"), Map.Replace("sample", "optional"));
        var handler = Cluster()
            .Respond(HttpMethod.Post, Maps, response, """{"message":"fixture-private-data"}""")
            .Respond(HttpMethod.Post, Maps, HttpStatusCode.Created);
        var result = await Client(handler).UpgradeInstallResultAsync(request);

        Assert.Equal(mutation == HelmClusterMutation.Succeeded, result.Succeeded);
        Assert.Equal(mutation, result.ClusterMutation);
        Assert.Equal(code, Assert.Single(result.Diagnostics).Code);
        Assert.Equal(1, result.Evidence!.PersistedRevision);
        Assert.Equal("deployed", Assert.Single(CreatedReleases(handler)).Status);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, HelmClusterMutation.Partial)]
    [InlineData(HttpStatusCode.InternalServerError, HelmClusterMutation.Unknown)]
    public async Task FinalizationFailureKeepsTheConfirmedNewRevision(HttpStatusCode response, HelmClusterMutation mutation)
    {
        var handler = Cluster(Record(1))
            .Respond(HttpMethod.Post, Maps, HttpStatusCode.Created)
            .Respond(HttpMethod.Put, Secrets + "/sh.helm.release.v1.demo.v1", response);
        var result = await Client(handler).UpgradeInstallResultAsync(Request());

        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Equal(mutation, result.ClusterMutation);
        Assert.Equal("storage.save", Assert.Single(result.Diagnostics).Code);
        Assert.Equal(2, result.Evidence!.PersistedRevision);
        Assert.Equal("deployed", Assert.Single(CreatedReleases(handler)).Status);
    }

    [Fact]
    public void OnlyAnOwnedDeadlineMapsCancellationToTimeout()
    {
        var attempt = new DeploymentAttempt();
        attempt.Start("team", new CancellationToken(true));
        Assert.Equal("operation.timeout", attempt.Classify(new OperationCanceledException())!.Code);
        var independent = new DeploymentAttempt();
        independent.Start("team", default);
        Assert.Null(independent.Classify(new OperationCanceledException()));
        Assert.Null(independent.Classify(new NullReferenceException()));
    }

    [Fact]
    public async Task CallerCancellationDuringApplyStillPropagatesAfterFailurePersistence()
    {
        using var caller = new CancellationTokenSource();
        var handler = Cluster();
        handler.CancelAfterRequestMethod = HttpMethod.Post;
        handler.CancellationToTrigger = caller;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Client(handler).UpgradeInstallResultAsync(Request(), caller.Token));
        Assert.Equal("failed", Assert.Single(CreatedReleases(handler)).Status);
    }

    private HelmUpgradeInstallRequest Request(string manifest = Map)
    {
        Directory.CreateDirectory(Path.Combine(_chart.FullName, "templates"));
        File.WriteAllText(Path.Combine(_chart.FullName, "Chart.yaml"), "apiVersion: v2\nname: fixture\nversion: 1.0.0\n");
        File.WriteAllText(Path.Combine(_chart.FullName, "templates", "item.yaml"), manifest);
        return new HelmUpgradeInstallRequest
        {
            Chart = _chart.FullName, ReleaseName = "demo", Wait = false, CreateNamespace = false,
            DisableHooks = true, SkipCRDs = true, TimeoutSeconds = 15
        };
    }

    private static HelmReleaseRecord Record(int revision, string status = "deployed")
        => new()
        {
            Name = "demo", Namespace = "team", Revision = revision, Status = status,
            ChartName = "fixture", ChartVersion = "1.0.0", Manifest = Map, UpdatedAt = DateTimeOffset.UtcNow
        };

    private static IEnumerable<HelmReleaseRecord> CreatedReleases(KubernetesApiHandler handler)
        => handler.Requests.Where(r => r.Method == HttpMethod.Post && r.PathAndQuery == Secrets)
            .Select(r => HelmReleaseStore.ReadRecord(JsonSerializer.Deserialize<V1Secret>(r.Content!, Json)!));

    private static KubernetesApiHandler Cluster(params HelmReleaseRecord[] records)
    {
        var items = records.Select(record => HelmReleaseStore.BuildSecret(record, null, record.UpdatedAt)).ToArray();
        var handler = new KubernetesApiHandler()
            .RespondAlways(HttpMethod.Get, Secrets, HttpStatusCode.OK, JsonSerializer.Serialize(new { items }, Json))
            .RespondAlways(HttpMethod.Post, Secrets, HttpStatusCode.Created);
        foreach (var secret in items)
        {
            var path = Secrets + "/" + secret.Metadata.Name;
            handler.RespondAlways(HttpMethod.Get, path, HttpStatusCode.OK, JsonSerializer.Serialize(secret, Json))
                .RespondAlways(HttpMethod.Put, path, HttpStatusCode.OK);
        }
        return handler;
    }

    private static HelmClient Client(KubernetesApiHandler handler)
        => new(new Options(), (_, _, _, _) => Task.FromResult(KubernetesTestClientBuilder.Create(handler)));

    private static HelmClient OfflineClient()
        => new(new Options(), (_, _, _, _) => throw new Xunit.Sdk.XunitException("Unexpected session."));

    private sealed class Options : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(new HelmExecutionOptions { DefaultNamespace = "team" });
    }
}
