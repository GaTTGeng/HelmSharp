using System.Net;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.Release;
using k8s;
using k8s.Models;

namespace HelmSharp.Tests;

public sealed class HelmReleaseTestOperationsTests
{
    private const string Marker = "private-test-marker";

    [Fact]
    public async Task RunsOnceInExecutionOrderAndPreservesTheReloadedRecord()
    {
        var cluster = new Cluster(Hook("beta"), Hook("alpha"), Hook("zeta", -1),
            Hook("skip") with { Events = ["pre-install"] });
        var result = await cluster.Typed.TestResultAsync("demo", showLogs: true);

        Assert.True(result.Succeeded);
        Assert.Equal(HelmClusterMutation.Succeeded, result.ClusterMutation);
        Assert.Equal("test.logs_unavailable", Assert.Single(result.Diagnostics).Code);
        var run = Assert.IsType<HelmTestRun>(result.Value);
        Assert.Equal(("demo", "team", 2), (run.Name, run.Namespace, run.Revision));
        Assert.Equal(["zeta", "alpha", "beta"], run.Tests.Select(test => test.Name));
        Assert.Equal(cluster.Applied, run.Tests.Select(test => test.Name));
        Assert.All(run.Tests, test =>
        {
            Assert.Equal("ConfigMap", test.Kind);
            Assert.NotNull(test.StartedAt);
            Assert.NotNull(test.CompletedAt);
        });
        Assert.Throws<NotSupportedException>(() => ((IList<HelmPassedTest>)run.Tests).Clear());
        Assert.Equal(2, result.Evidence!.PersistedRevision);
        Assert.Equal(HelmStepOutcome.Succeeded, result.Evidence.Steps.Last().Outcome);
        Assert.Equal(2, cluster.Lists);
        Assert.Equal("updated", cluster.Saved!.Description);
        Assert.Equal(["beta", "alpha", "zeta", "skip"], cluster.Saved.Hooks.Select(h => h.Name));
        Assert.All(cluster.Saved.Hooks, hook => Assert.Equal(["hook-succeeded"], hook.OutputLogPolicies));
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task FailureKeepsOnlyIndexedOutcomesContinuesAndSavesMetadata()
    {
        var cluster = new Cluster(Hook("first", -1), Hook(Marker), Hook("zeta")) { FailName = Marker };
        var result = await cluster.Typed.TestResultAsync("demo");

        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Equal(HelmClusterMutation.Unknown, result.ClusterMutation);
        Assert.Equal("test.failed", Assert.Single(result.Diagnostics).Code);
        Assert.Equal(2, result.Evidence!.AttemptedRevision);
        Assert.Equal(2, result.Evidence.PersistedRevision);
        Assert.Equal(["first", Marker, "zeta"], cluster.Applied);
        Assert.Equal(["Succeeded", "Failed", "Succeeded"], cluster.Saved!.Hooks.Select(h => h.LastRunPhase));
        Assert.Equal(
            [(HelmOperationPhase.Test, HelmStepOutcome.Succeeded, (int?)0),
             (HelmOperationPhase.Test, HelmStepOutcome.Failed, 1),
             (HelmOperationPhase.Test, HelmStepOutcome.Succeeded, 2),
             (HelmOperationPhase.Save, HelmStepOutcome.Succeeded, null)],
            result.Evidence.Steps.Select(step => (step.Phase, step.Outcome, step.ItemIndex)));
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task DeadlineStopsTheRunAndDoesNotReuseOldHookEvidence()
    {
        var cluster = new Cluster(Hook("slow"), Hook("untouched")) { Stall = true };
        var result = await cluster.Typed.TestResultAsync("demo", timeoutSeconds: 3);

        Assert.False(result.Succeeded);
        Assert.Equal("operation.timeout", Assert.Single(result.Diagnostics).Code);
        Assert.Equal(["slow"], cluster.Applied);
        Assert.Equal([HelmStepOutcome.TimedOut, HelmStepOutcome.NotRun, HelmStepOutcome.Succeeded],
            result.Evidence!.Steps.Select(step => step.Outcome));
        Assert.Equal(["Failed", "Succeeded"], cluster.Saved!.Hooks.Select(h => h.LastRunPhase));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CallerCancellationStillAttemptsTheMetadataWrite(bool rejectSave)
    {
        using var caller = new CancellationTokenSource();
        var cluster = new Cluster(Hook("alpha"), Hook("beta")) { Cancel = caller, RejectSave = rejectSave };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => cluster.Typed.TestResultAsync("demo", cancellationToken: caller.Token));
        Assert.Equal(["alpha"], cluster.Applied);
        Assert.Equal(1, cluster.Saves);
        if (!rejectSave)
            Assert.Equal("Failed", cluster.Saved!.Hooks[0].LastRunPhase);
    }

    [Theory]
    [InlineData(true, false, "storage.save", HelmStepOutcome.Failed)]
    [InlineData(false, true, "release.revision_missing", HelmStepOutcome.NotRun)]
    public async Task NoReceiptWhenFinalizationCannotSave(bool reject, bool gone, string code, HelmStepOutcome save)
    {
        var cluster = new Cluster(Hook("alpha")) { RejectSave = reject, GoneOnReload = gone };
        var result = await cluster.Typed.TestResultAsync("demo");

        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Null(result.Evidence!.PersistedRevision);
        Assert.Equal(HelmClusterMutation.Partial, result.ClusterMutation);
        var error = Assert.Single(result.Diagnostics);
        Assert.Equal((code, HelmOperationPhase.Save), (error.Code, error.Phase));
        Assert.Equal([HelmStepOutcome.Succeeded, save], result.Evidence.Steps.Select(step => step.Outcome));
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task DisconnectedSaveRetainsTestsButNotAPersistenceReceipt()
    {
        var cluster = new Cluster(Hook("alpha")) { DisconnectSave = true };
        var result = await cluster.Typed.TestResultAsync("demo");
        Assert.False(result.Succeeded);
        Assert.Equal("storage.save", Assert.Single(result.Diagnostics).Code);
        Assert.Equal(HelmClusterMutation.Unknown, result.ClusterMutation);
        Assert.Null(result.Evidence!.PersistedRevision);
        Assert.Equal([HelmStepOutcome.Succeeded, HelmStepOutcome.Unknown],
            result.Evidence.Steps.Select(step => step.Outcome));
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task RejectedReadDoesNotDispatchHooksOrEchoServerData()
    {
        var cluster = new Cluster(Hook("alpha")) { DenyRead = true };
        var result = await cluster.Typed.TestResultAsync("demo");
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("kube.forbidden", diagnostic.Code);
        Assert.Equal(403, diagnostic.HttpStatus);
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        Assert.Empty(cluster.Applied);
        Assert.Equal(0, cluster.Saves);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task UnclassifiedCancellationIsNotADeadlineOrTestFailure()
    {
        var cluster = new Cluster(Hook("alpha")) { UnrelatedCancellation = true };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cluster.Typed.TestResultAsync("demo"));
        Assert.Equal(1, cluster.Saves);
    }

    [Fact]
    public async Task NoDeployedReleaseAndNoTestsAreDifferentReadOnlyOutcomes()
    {
        var missing = new Cluster { Missing = true };
        var failure = await missing.Typed.TestResultAsync("demo");
        Assert.False(failure.Succeeded);
        Assert.Equal("release.not_found", Assert.Single(failure.Diagnostics).Code);
        Assert.Equal(HelmClusterMutation.None, failure.ClusterMutation);
        Assert.Equal(1, missing.Lists);
        var empty = new Cluster();
        var success = await empty.Typed.TestResultAsync("demo");
        Assert.True(success.Succeeded);
        Assert.Empty(success.Value!.Tests);
        Assert.Empty(success.Evidence!.Steps);
        Assert.Equal(HelmClusterMutation.None, success.ClusterMutation);
        Assert.Equal(1, empty.Lists);
        Assert.Equal("release: not found: demo", (await new Cluster { Missing = true }.Legacy.TestAsync("demo")).StandardError);
        Assert.Equal("No test hooks found for release demo", (await new Cluster().Legacy.TestAsync("demo")).StandardOutput);
    }

    [Fact]
    public async Task ValidationAndPreCancellationNeverOpenTheSession()
    {
        var cluster = new Cluster();
        Assert.Equal("ReleaseName", Assert.Single((await cluster.Typed.TestResultAsync(" ")).Diagnostics).Field);
        Assert.Equal("Namespace", Assert.Single((await cluster.Typed.TestResultAsync("demo", " ")).Diagnostics).Field);
        Assert.Equal("TimeoutSeconds", Assert.Single((await cluster.Typed.TestResultAsync("demo", timeoutSeconds: 0)).Diagnostics).Field);
        cluster.Options.ServerSideApply = true;
        Assert.Equal("ServerSideApply", Assert.Single((await cluster.Typed.TestResultAsync("demo")).Diagnostics).Field);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => cluster.Typed.TestResultAsync("demo", cancellationToken: new CancellationToken(true)));
        Assert.Equal(0, cluster.Opens);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LegacyCommandKeepsExactOutputAndNeverRequestsLogs(bool showLogs)
    {
        var cluster = new Cluster(Hook("alpha"));
        var command = await cluster.Legacy.TestAsync("demo", showLogs: showLogs);
        Assert.True(command.Succeeded);
        Assert.Empty(command.StandardError);
        Assert.Equal(string.Join(Environment.NewLine,
            "TESTING: demo", "Applying hook Test: ConfigMap/alpha", "  Hook resource applied: ConfigMap/team/alpha",
            "PASSED: alpha", "", "TEST RESULTS: 1 passed, 0 failed, 1 total", ""), command.StandardOutput);

        var failed = new Cluster(Hook("alpha"), Hook("beta")) { FailName = "alpha" };
        command = await failed.Legacy.TestAsync("demo", showLogs: showLogs);
        Assert.False(command.Succeeded);
        Assert.Empty(command.StandardOutput);
        Assert.Equal(string.Join(Environment.NewLine,
            "TESTING: demo", "Applying hook Test: ConfigMap/alpha",
            "  Hook failed: Kubernetes operation failed for v1 ConfigMap/team/alpha.",
            "FAILED: alpha: Kubernetes operation failed for v1 ConfigMap/team/alpha.",
            "Applying hook Test: ConfigMap/beta", "  Hook resource applied: ConfigMap/team/beta",
            "PASSED: beta", "", "TEST RESULTS: 1 passed, 1 failed, 2 total", ""), command.StandardError);
    }

    private static HelmReleaseHookRecord Hook(string name, int weight = 0) => new()
    {
        Name = name, Kind = "ConfigMap", Weight = weight, Events = ["test"],
        LastRunPhase = "Succeeded", OutputLogPolicies = ["hook-succeeded"],
        Manifest = $"apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: {name}\ndata:\n  sample: {Marker}\n"
    };

    // The terminal handler never delegates. It accepts only synthetic release storage
    // and ConfigMaps; an attempted pod log read or any other request fails the test.
    private sealed class Cluster(params HelmReleaseHookRecord[] hooks) : DelegatingHandler, IHelmOptionsProvider
    {
        private const string Root = "/api/v1/namespaces/team/";
        private const string Secret = Root + "secrets/sh.helm.release.v1.demo.v2";
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private readonly HelmReleaseRecord _release = new()
        {
            Name = "demo", Namespace = "team", Revision = 2, ChartName = "fixture", ChartVersion = "1.0.0",
            UpdatedAt = DateTimeOffset.UtcNow, Hooks = hooks
        };

        internal HelmExecutionOptions Options { get; } = new() { DefaultNamespace = "team" };
        internal HelmReleaseTestOperations Typed => new(this, new ReleaseSessionFactory(Open));
        internal HelmClient Legacy => new(this, Open);
        internal string? FailName { get; init; }
        internal bool Missing { get; init; }
        internal bool RejectSave { get; init; }
        internal bool DisconnectSave { get; init; }
        internal bool DenyRead { get; init; }
        internal bool UnrelatedCancellation { get; init; }
        internal bool GoneOnReload { get; init; }
        internal bool Stall { get; init; }
        internal CancellationTokenSource? Cancel { get; init; }
        internal List<string> Applied { get; } = [];
        internal int Opens { get; private set; }
        internal int Lists { get; private set; }
        internal int Saves { get; private set; }
        internal HelmReleaseRecord? Saved { get; private set; }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(Options);

        private Task<Kubernetes> Open(HelmExecutionOptions options, string? path, string? content, CancellationToken token)
        {
            Opens++;
            return Task.FromResult(new Kubernetes(new KubernetesClientConfiguration { Host = "https://helmsharp.test" }, this));
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            HttpResponseMessage Reply(HttpStatusCode status, object value)
                => new KubernetesResponse(status, JsonSerializer.Serialize(value, Json)).ToHttpResponse(request);
            HttpResponseMessage Denied() => Reply(HttpStatusCode.Forbidden, new { code = 403, message = Marker });
            V1Secret SecretFor(HelmReleaseRecord record) => HelmReleaseStore.BuildSecret(record, null, DateTimeOffset.UtcNow);

            if (request.Method == HttpMethod.Get && path == Root + "secrets")
            {
                Lists++;
                if (DenyRead)
                    return Denied();
                var absent = Missing || (Lists > 1 && GoneOnReload);
                var current = Lists > 1 ? _release with { Description = "updated" } : _release;
                V1Secret[] items = absent ? [] : [SecretFor(current), SecretFor(_release with { Revision = 3, Status = "failed" })];
                return Reply(HttpStatusCode.OK, new { items });
            }
            if (request.Method == HttpMethod.Get && path == Secret)
                return Reply(HttpStatusCode.OK, SecretFor(_release));
            if (request.Method == HttpMethod.Put && path == Secret)
            {
                Saves++;
                if (DisconnectSave)
                    throw new HttpRequestException(Marker);
                if (RejectSave)
                    return Denied();
                var secret = JsonSerializer.Deserialize<V1Secret>(await request.Content!.ReadAsStringAsync(cancellationToken), Json)!;
                Saved = HelmReleaseStore.ReadRecord(secret);
                return Reply(HttpStatusCode.OK, secret);
            }
            if (request.Method == HttpMethod.Get && path.StartsWith(Root + "configmaps/", StringComparison.Ordinal))
                return Reply(HttpStatusCode.NotFound, new { code = 404 });
            if (request.Method == HttpMethod.Post && path == Root + "configmaps")
            {
                var resource = JsonSerializer.Deserialize<V1ConfigMap>(await request.Content!.ReadAsStringAsync(cancellationToken), Json)!;
                Applied.Add(resource.Metadata.Name);
                Cancel?.Cancel();
                if (UnrelatedCancellation)
                    throw new OperationCanceledException();
                if (Stall)
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                return resource.Metadata.Name == FailName ? Denied() : Reply(HttpStatusCode.Created, resource);
            }
            throw new Xunit.Sdk.XunitException($"Unexpected request: {request.Method} {path}");
        }
    }
}
