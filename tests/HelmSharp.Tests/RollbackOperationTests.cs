using System.Net;
using HelmSharp.Action;
using HelmSharp.Kube;

namespace HelmSharp.Tests;

public partial class ChartOperationsTests
{
    [Fact]
    public async Task RollbackOperation_UsesOneSessionPerCallAndStopsAtConflictingReservation()
    {
        var contexts = new OperationContextFactory(
            new StaticHelmOptionsProvider(new HelmExecutionOptions { DefaultNamespace = "test-ns" }));
        var calls = new List<(string? Path, KubernetesApiHandler Handler)>();
        var sessions = new ReleaseSessionFactory((_, path, _, _) =>
        {
            var handler = History(LifecycleRecord(1, "superseded"), LifecycleRecord(2))
                .Respond(HttpMethod.Post, TestSecrets, HttpStatusCode.Conflict, """{"code":409}""");
            calls.Add((path, handler));
            return Task.FromResult(KubernetesTestClientBuilder.Create(handler));
        });
        var operation = new RollbackOperation(contexts, sessions);

        var command = await operation.RollbackAsync("demo", 0);
        Assert.Equal(1, command.ExitCode);
        Assert.Equal("release revision 3 already exists for demo", command.StandardError);
        var request = RollbackRequest(1);
        request.KubeConfigPath = "request-only";
        var result = await operation.RollbackResultAsync(request);
        Assert.Equal("release.revision_conflict", Assert.Single(result.Diagnostics).Code);
        Assert.Null(result.Evidence!.PersistedRevision);
        Assert.Equal(HelmRecoveryState.NotAttempted, result.Evidence.Recovery);

        Assert.Equal([null, "request-only"], calls.Select(c => c.Path));
        Assert.All(calls, call =>
        {
            Assert.Equal([HttpMethod.Get, HttpMethod.Get, HttpMethod.Get, HttpMethod.Post],
                call.Handler.Requests.Select(r => r.Method));
            Assert.All(call.Handler.Requests, r => Assert.StartsWith(TestSecrets, r.PathAndQuery));
        });
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    public async Task RollbackOperation_UsesTheSelectedHooksButNumbersFromAllHistory(int revision, int target)
    {
        static ReleaseLifecycleState Fixture()
        {
            var state = new ReleaseLifecycleState();
            const string hooks = """
                ---
                apiVersion: v1
                kind: ConfigMap
                metadata:
                  name: before
                  annotations:
                    helm.sh/hook: pre-rollback
                ---
                apiVersion: v1
                kind: ConfigMap
                metadata:
                  name: after
                  annotations:
                    helm.sh/hook: post-rollback
                """;
            foreach (var number in new[] { 1, 2 })
            {
                var manifest = TestMap.Replace("item", $"target-{number}") + "\n" + hooks;
                state.AddRecord(LifecycleRecord(number, "superseded", manifest) with { Notes = $"v{number}" });
            }
            state.AddRecord(LifecycleRecord(3, "uninstalled"));
            state.AddRecord(LifecycleRecord(4));
            state.AddRecord(LifecycleRecord(5, "failed"));
            return state;
        }

        var commandState = Fixture();
        var command = await CreateLifecycleClient(commandState).RollbackAsync("demo", revision);
        Assert.True(command.Succeeded);
        Assert.Empty(command.StandardError);
        Assert.Equal(string.Join(Environment.NewLine,
            "Applying hook PreRollback: ConfigMap/before",
            "  Hook resource applied: ConfigMap/test-ns/before",
            $"Rolled back ConfigMap/test-ns/target-{target}",
            "Removed rollback resource ConfigMap/test-ns/item",
            "Applying hook PostRollback: ConfigMap/after",
            "  Hook resource applied: ConfigMap/test-ns/after",
            $"Rollback to revision {target} was successful.", ""), command.StandardOutput);

        var typedState = Fixture();
        var request = new HelmRollbackRequest { ReleaseName = "demo", Revision = revision, Wait = false };
        var result = await CreateLifecycleClient(typedState).RollbackResultAsync(request);
        var value = Assert.IsType<HelmRollback>(result.Value);
        Assert.Equal((target, 6), (value.TargetRevision, value.Revision));
        Assert.Equal(commandState.RequestedPaths, typedState.RequestedPaths);
        Assert.Equal(commandState.DeleteRequestBodies, typedState.DeleteRequestBodies);
        Assert.Equal(["before", $"target-{target}", "after"], typedState.AppliedConfigMapNames);
        var records = typedState.Records("demo");
        Assert.Equal(["superseded", "superseded", "uninstalled", "superseded", "failed", "deployed"],
            records.Select(r => r.Status));
        var saved = records[^1];
        Assert.Equal($"v{target}", saved.Notes);
        Assert.DoesNotContain("helm.sh/hook", saved.Manifest);
        Assert.Equal(["before", "after"], saved.Hooks.Select(h => h.Name));
        Assert.All(saved.Hooks, hook => Assert.Equal("Succeeded", hook.LastRunPhase));
    }

    [Fact]
    public async Task RollbackOperation_CleanupFailureRecordsOnlyCompletedWorkAndSkipsPruning()
    {
        static ReleaseLifecycleState Fixture()
        {
            var state = new ReleaseLifecycleState { FailConfigMapDeletePath = TestMaps + "/blocked" };
            state.AddRecord(LifecycleRecord(1, "superseded"));
            // Deletes run in reverse manifest order.
            state.AddRecord(LifecycleRecord(2, manifest:
                TestMap.Replace("item", "blocked") + "\n---\n" + TestMap.Replace("item", "removed")));
            return state;
        }

        var request = RollbackRequest();
        request.MaxHistory = 1;
        var commandState = Fixture();
        await Assert.ThrowsAsync<KubernetesResourceOperationException>(
            () => CreateLifecycleClient(commandState).RollbackAsync(request));

        var typedState = Fixture();
        var result = await CreateLifecycleClient(typedState).RollbackResultAsync(request);
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        var failure = Assert.Single(result.Diagnostics);
        Assert.Equal(nameof(IHelmClient.RollbackAsync), failure.Operation);
        Assert.Equal(HelmOperationPhase.Cleanup, failure.Phase);
        Assert.Equal(HelmClusterMutation.Unknown, result.ClusterMutation);
        Assert.Equal(HelmRecoveryState.Succeeded, result.Evidence!.Recovery);
        Assert.Equal(3, result.Evidence.PersistedRevision);
        Assert.Equal(commandState.RequestedPaths, typedState.RequestedPaths);
        Assert.Equal([TestMaps + "/removed", TestMaps + "/blocked"], typedState.DeletedPaths);
        var records = typedState.Records("demo");
        Assert.Equal(["superseded", "deployed", "failed"], records.Select(r => r.Status));
        Assert.Contains("name: item", records[^1].AppliedManifest);
        Assert.Contains("name: removed", records[^1].DeletedManifest);
        Assert.DoesNotContain("name: blocked", records[^1].DeletedManifest);
    }
}
