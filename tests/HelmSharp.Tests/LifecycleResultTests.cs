using System.Net;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.Release;

namespace HelmSharp.Tests;

// Reuse the lifecycle fixture so command and typed calls see the same in-memory storage semantics.
public partial class ChartOperationsTests
{
    private const string PrivateMarker = "private-fixture-data";
    private const string TestSecrets = "/api/v1/namespaces/test-ns/secrets";
    private const string TestMaps = "/api/v1/namespaces/test-ns/configmaps";
    private const string TestMap = "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: item\ndata:\n  value: " + PrivateMarker;
    private const string KeptMap = "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: retained\n  annotations:\n    helm.sh/resource-policy: keep";
    private const string ErrorBody = """{"message":"private-fixture-data"}""";

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task TypedLifecycle_RollbackReturnsSourceAndNewIdentitySeparately(int revision)
    {
        var state = RollbackState();
        var result = await CreateLifecycleClient(state).RollbackResultAsync(RollbackRequest(revision));
        var value = Assert.IsType<HelmRollback>(result.Value);
        Assert.True(result.Succeeded);
        Assert.Equal(("demo", "test-ns", 1, 3), (value.Name, value.Namespace, value.TargetRevision, value.Revision));
        Assert.Equal(HelmClusterMutation.Succeeded, result.ClusterMutation);
        Assert.Equal(3, result.Evidence!.AttemptedRevision);
        Assert.Equal(3, result.Evidence.PersistedRevision);
        Assert.Equal(HelmRecoveryState.NotAttempted, result.Evidence.Recovery);
        Assert.Equal(["superseded", "superseded", "deployed"], state.Records("demo").Select(r => r.Status));
        Assert.Equal(["item"], state.AppliedConfigMapNames);
        Assert.DoesNotContain(PrivateMarker, JsonSerializer.Serialize(result));

        var legacy = RollbackState();
        var command = await CreateLifecycleClient(legacy).RollbackAsync("demo", revision);
        Assert.Equal(legacy.AppliedPaths, state.AppliedPaths);
        Assert.Equal(legacy.RequestedPaths, state.RequestedPaths);
        Assert.EndsWith("Rollback to revision 1 was successful." + Environment.NewLine, command.StandardOutput);
    }

    [Fact]
    public async Task TypedLifecycle_ReservationConflictDoesNotClaimTheOtherRevision()
    {
        var state = RollbackState();
        state.CreateNextSecretThenReturnConflict = true;
        var result = await CreateLifecycleClient(state).RollbackResultAsync(RollbackRequest());
        Assert.False(result.Succeeded);
        Assert.Equal(HelmClusterMutation.Failed, result.ClusterMutation);
        Assert.Equal("release.revision_conflict", Assert.Single(result.Diagnostics).Code);
        Assert.Equal(3, result.Evidence!.AttemptedRevision);
        Assert.Null(result.Evidence.PersistedRevision);
        Assert.Empty(state.AppliedPaths);
        Assert.Empty(state.DeletedPaths);
    }

    [Theory]
    [InlineData(false, HelmOperationPhase.Apply)]
    [InlineData(true, HelmOperationPhase.Save)]
    public async Task TypedLifecycle_OwnedRollbackReservationRecoveredWithoutClaimingRestoration(
        bool failSave, HelmOperationPhase phase)
    {
        var state = RollbackState();
        state.FailNextConfigMapWrite = !failSave;
        state.FailNextSecretUpdate = failSave;
        var result = await CreateLifecycleClient(state).RollbackResultAsync(RollbackRequest());
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Equal(HelmClusterMutation.Unknown, result.ClusterMutation);
        Assert.Equal(phase, result.Diagnostics[0].Phase);
        Assert.Equal(1, result.Diagnostics[0].Revision);
        Assert.Equal(3, result.Evidence!.AttemptedRevision);
        Assert.Equal(3, result.Evidence.PersistedRevision);
        Assert.Equal(HelmRecoveryState.Succeeded, result.Evidence.Recovery);
        Assert.Equal(["superseded", "deployed", "failed"], state.Records("demo").Select(r => r.Status));
        Assert.Equal(failSave ? 1 : 0, state.AppliedConfigMapNames.Count);
        Assert.DoesNotContain(PrivateMarker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task TypedLifecycle_RecoveryFailureDoesNotEraseTheOriginalFailure()
    {
        var state = RollbackState();
        state.FailNextConfigMapWrite = state.FailNextSecretUpdate = true;
        var result = await CreateLifecycleClient(state).RollbackResultAsync(RollbackRequest());
        Assert.Equal(HelmRecoveryState.Unknown, result.Evidence!.Recovery);
        Assert.Equal(HelmClusterMutation.Unknown, result.ClusterMutation);
        Assert.Equal([HelmOperationPhase.Apply, HelmOperationPhase.Recover], result.Diagnostics.Select(d => d.Phase));
        Assert.Equal("pending-rollback", state.Records("demo").Last().Status);
    }

    [Fact]
    public async Task TypedLifecycle_TombstoneAndSubsequentHistoryOnlyPurgeAreSeparate()
    {
        var state = new ReleaseLifecycleState();
        state.AddRecord(LifecycleRecord(1, manifest: TestMap + "\n---\n" + KeptMap));
        var client = CreateLifecycleClient(state);
        var retained = await client.UninstallResultAsync(RemovalRequest(keep: true));
        var removal = Assert.IsType<HelmRemoval>(retained.Value);
        Assert.True(removal.HistoryRetained);
        Assert.False(removal.HistoryOnly);
        Assert.Equal(("demo", "test-ns", 1), (removal.Name, removal.Namespace, removal.Revision));
        Assert.Equal((1, 1, 0), (removal.DeletedCount, removal.RetainedCount, removal.AlreadyAbsentCount));
        Assert.Equal(2, removal.TombstoneRevision);
        Assert.Equal(2, retained.Evidence!.PersistedRevision);
        Assert.Equal(["superseded", "uninstalled"], state.Records("demo").Select(r => r.Status));
        Assert.Equal(TestMaps + "/item", Assert.Single(state.DeletedPaths));

        var purged = await client.UninstallResultAsync(RemovalRequest());
        var history = Assert.IsType<HelmRemoval>(purged.Value);
        Assert.True(history.HistoryOnly);
        Assert.False(history.HistoryRetained);
        Assert.Equal(2, history.Revision);
        Assert.Null(history.TombstoneRevision);
        Assert.Null(purged.Evidence!.PersistedRevision);
        Assert.Equal((0, 2), (history.DeletedCount, history.PurgedRevisionCount));
        Assert.Empty(state.Records("demo"));
        Assert.Equal(3, state.DeletedPaths.Count);
    }

    [Fact]
    public async Task TypedLifecycle_AlreadyAbsentIsNotCountedAsAConfirmedDelete()
    {
        var handler = History(LifecycleRecord(1))
            .Respond(HttpMethod.Delete, SecretPath(1), HttpStatusCode.OK);
        var result = await ScriptedClient(handler).UninstallResultAsync(RemovalRequest());
        Assert.True(result.Succeeded);
        Assert.Equal(HelmClusterMutation.Succeeded, result.ClusterMutation);
        Assert.Equal(1, result.Value!.AlreadyAbsentCount);
        Assert.Equal(0, result.Value.DeletedCount);
        Assert.Equal(1, result.Value.PurgedRevisionCount);
        Assert.DoesNotContain(PrivateMarker, JsonSerializer.Serialize(result));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, HttpStatusCode.Forbidden, HelmClusterMutation.Partial)]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.Forbidden, HelmClusterMutation.Failed)]
    [InlineData(HttpStatusCode.OK, HttpStatusCode.InternalServerError, HelmClusterMutation.Unknown)]
    public async Task TypedLifecycle_PartialDeletionKeepsCompletedStepsAndStopsBeforePurge(
        HttpStatusCode first, HttpStatusCode second, HelmClusterMutation expected)
    {
        var handler = History(LifecycleRecord(1, manifest: TestMap + "\n---\n" + TestMap.Replace("item", "extra")))
            .Respond(HttpMethod.Delete, TestMaps + "/extra", first)
            .Respond(HttpMethod.Delete, TestMaps + "/item", second, ErrorBody);
        var result = await ScriptedClient(handler).UninstallResultAsync(RemovalRequest());
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Equal(expected, result.ClusterMutation);
        Assert.Equal(HelmOperationPhase.Cleanup, Assert.Single(result.Diagnostics).Phase);
        Assert.Equal(HelmStepOutcome.Succeeded, result.Evidence!.Steps[0].Outcome);
        Assert.Equal(2, result.Evidence.Steps.Count);
        Assert.DoesNotContain(handler.Requests, r => r.Method == HttpMethod.Delete && r.PathAndQuery.StartsWith(TestSecrets));
        Assert.DoesNotContain(PrivateMarker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task TypedLifecycle_HistoryPurgeCanBePartialEvenWithoutResourceDeletes()
    {
        var handler = History(LifecycleRecord(1, "superseded"), LifecycleRecord(2, "uninstalled"))
            .Respond(HttpMethod.Delete, SecretPath(1), HttpStatusCode.OK)
            .Respond(HttpMethod.Delete, SecretPath(2), HttpStatusCode.Forbidden, ErrorBody);
        var result = await ScriptedClient(handler).UninstallResultAsync(RemovalRequest());
        Assert.Equal(HelmClusterMutation.Partial, result.ClusterMutation);
        Assert.Equal("storage.save", Assert.Single(result.Diagnostics).Code);
        Assert.Null(result.Evidence!.PersistedRevision);
        Assert.Equal([HelmStepOutcome.Succeeded, HelmStepOutcome.Failed], result.Evidence.Steps.Select(s => s.Outcome));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, HelmClusterMutation.Partial)]
    [InlineData(HttpStatusCode.InternalServerError, HelmClusterMutation.Unknown)]
    public async Task TypedLifecycle_TombstoneFailureOnlyReportsTheAcknowledgedSupersede(
        HttpStatusCode status, HelmClusterMutation mutation)
    {
        var handler = History(LifecycleRecord(1, manifest: KeptMap))
            .Respond(HttpMethod.Put, SecretPath(1), HttpStatusCode.OK)
            .Respond(HttpMethod.Post, TestSecrets, status, ErrorBody);
        var result = await ScriptedClient(handler).UninstallResultAsync(RemovalRequest(keep: true));
        Assert.False(result.Succeeded);
        Assert.Equal(mutation, result.ClusterMutation);
        Assert.Equal(2, result.Evidence!.AttemptedRevision);
        Assert.Equal(1, result.Evidence.PersistedRevision);
        Assert.Equal(HelmStepOutcome.NotRun, result.Evidence.Steps[0].Outcome);
        Assert.Equal("storage.save", Assert.Single(result.Diagnostics).Code);
        Assert.DoesNotContain(PrivateMarker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task TypedLifecycle_InertPreDeleteHookFailureStillRecordsItsMetadata()
    {
        const string hook = """
            apiVersion: v1
            kind: ConfigMap
            metadata:
              name: placeholder
              annotations:
                helm.sh/hook: pre-delete
                helm.sh/hook-delete-policy: hook-succeeded
            """;
        var handler = History(LifecycleRecord(1, manifest: TestMap + "\n---\n" + hook))
            .Respond(HttpMethod.Post, TestMaps, HttpStatusCode.Forbidden, ErrorBody)
            .Respond(HttpMethod.Put, SecretPath(1), HttpStatusCode.OK);
        var result = await ScriptedClient(handler).UninstallResultAsync(new HelmUninstallRequest { ReleaseName = "demo" });
        Assert.False(result.Succeeded);
        Assert.Equal(HelmOperationPhase.Hook, Assert.Single(result.Diagnostics).Phase);
        Assert.Equal(HelmClusterMutation.Unknown, result.ClusterMutation);
        Assert.Equal(1, result.Evidence!.PersistedRevision);
        Assert.DoesNotContain(handler.Requests, r => r.Method == HttpMethod.Delete);
        Assert.DoesNotContain(PrivateMarker, JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task TypedLifecycle_ValidationBeforeSessionAndReadOnlyConflicts()
    {
        var handler = History(LifecycleRecord(1), LifecycleRecord(2, "pending-rollback"));
        var client = ScriptedClient(handler);
        var invalid = RemovalRequest();
        invalid.DeletionPropagation = (HelmDeletionPropagation)99;
        var result = await client.UninstallResultAsync(invalid);
        Assert.Equal("DeletionPropagation", Assert.Single(result.Diagnostics).Field);
        var command = await client.UninstallAsync(invalid);
        Assert.Equal("unsupported Kubernetes deletion propagation value: 99", command.StandardError);
        var revision = await client.RollbackResultAsync(RollbackRequest(-1));
        Assert.Equal("Revision", Assert.Single(revision.Diagnostics).Field);
        Assert.Empty(handler.Requests);

        var pending = await client.UninstallResultAsync(RemovalRequest());
        Assert.Equal(HelmClusterMutation.None, pending.ClusterMutation);
        Assert.Equal("release.pending", Assert.Single(pending.Diagnostics).Code);
        Assert.Equal(2, pending.Diagnostics[0].Revision);
        Assert.All(handler.Requests, r => Assert.Equal(HttpMethod.Get, r.Method));
    }

    [Fact]
    public async Task TypedLifecycle_CancellationPropagatesEvenAfterReservation()
    {
        using var caller = new CancellationTokenSource();
        var state = RollbackState();
        state.CancelAfterNextSecretCreate = caller;
        var client = CreateLifecycleClient(state);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.RollbackResultAsync(RollbackRequest(), caller.Token));
        Assert.Equal("failed", state.Records("demo").Last().Status);
        Assert.Empty(state.AppliedPaths);
        var calls = state.RequestedPaths.Count;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.UninstallResultAsync(RemovalRequest(), caller.Token));
        Assert.Equal(calls, state.RequestedPaths.Count);
    }

    [Fact]
    public async Task TypedLifecycle_MissingReleaseOrRevisionDoesNotDispatchWrites()
    {
        var empty = History();
        var missing = await ScriptedClient(empty).UninstallResultAsync(RemovalRequest());
        Assert.Equal("release.not_found", Assert.Single(missing.Diagnostics).Code);
        Assert.Equal(HelmClusterMutation.None, missing.ClusterMutation);
        Assert.All(empty.Requests, r => Assert.Equal(HttpMethod.Get, r.Method));

        var single = History(LifecycleRecord(1));
        var result = await ScriptedClient(single).RollbackResultAsync(RollbackRequest(7));
        Assert.Equal("release.revision_missing", Assert.Single(result.Diagnostics).Code);
        Assert.Equal(7, result.Diagnostics[0].Revision);
        Assert.Null(result.Evidence!.AttemptedRevision);
        Assert.All(single.Requests, r => Assert.Equal(HttpMethod.Get, r.Method));
    }

    [Fact]
    public async Task TypedLifecycle_DeletionWaitFailureDoesNotUndoAnAcknowledgedDelete()
    {
        var request = RemovalRequest();
        request.Wait = true;
        var handler = History(LifecycleRecord(1))
            .Respond(HttpMethod.Delete, TestMaps + "/item", HttpStatusCode.OK)
            .Respond(HttpMethod.Get, TestMaps + "/item", HttpStatusCode.Forbidden, ErrorBody);
        var result = await ScriptedClient(handler).UninstallResultAsync(request);
        Assert.Equal(HelmOperationPhase.Wait, Assert.Single(result.Diagnostics).Phase);
        Assert.Equal(HelmClusterMutation.Partial, result.ClusterMutation);
        Assert.Equal(HelmOperationPhase.Cleanup, result.Evidence!.Steps[0].Phase);
        Assert.Null(result.Evidence.PersistedRevision);
    }

    [Fact]
    public async Task TypedLifecycle_DeletionCancellationDoesNotReturnAReceiptOrPurgeHistory()
    {
        using var caller = new CancellationTokenSource();
        var handler = History(LifecycleRecord(1));
        handler.CancellationToTrigger = caller;
        handler.CancelAfterRequestMethod = HttpMethod.Delete;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ScriptedClient(handler).UninstallResultAsync(RemovalRequest(), caller.Token));
        Assert.Equal(TestMaps + "/item", Assert.Single(handler.Requests, r => r.Method == HttpMethod.Delete).PathAndQuery);
    }

    [Fact]
    public async Task TypedLifecycle_PurgeAndCommandPerformTheSameRequestsOnce()
    {
        static ReleaseLifecycleState Fixture()
        {
            var state = new ReleaseLifecycleState();
            state.AddRecord(LifecycleRecord(1));
            return state;
        }

        var typed = Fixture();
        var result = await CreateLifecycleClient(typed).UninstallResultAsync(RemovalRequest());
        Assert.True(result.Succeeded);
        Assert.False(result.Value!.HistoryRetained);
        Assert.Equal(1, result.Value.PurgedRevisionCount);
        Assert.Equal(1, result.Value.DeletedCount);

        var legacy = Fixture();
        var command = await CreateLifecycleClient(legacy).UninstallAsync(RemovalRequest());
        Assert.Equal(legacy.RequestedPaths, typed.RequestedPaths);
        Assert.Equal(legacy.DeleteRequestBodies, typed.DeleteRequestBodies);
        Assert.Equal($"Deleted ConfigMap/test-ns/item{Environment.NewLine}release \"demo\" uninstalled{Environment.NewLine}",
            command.StandardOutput);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task TypedLifecycle_NonWaitingUninstallKeepsDisabledTimerAndHookFallback(int timeout)
    {
        static ReleaseLifecycleState Fixture()
        {
            const string hook = """
                apiVersion: v1
                kind: ConfigMap
                metadata:
                  name: placeholder
                  annotations:
                    helm.sh/hook: pre-delete
                    helm.sh/hook-delete-policy: hook-succeeded
                """;
            var state = new ReleaseLifecycleState();
            state.AddRecord(LifecycleRecord(1, manifest: TestMap + "\n---\n" + hook));
            return state;
        }

        var request = new HelmUninstallRequest { ReleaseName = "demo", Wait = false, TimeoutSeconds = timeout };
        var legacy = Fixture();
        var command = await CreateLifecycleClient(legacy).UninstallAsync(request);
        Assert.True(command.Succeeded);
        Assert.Equal(["placeholder"], legacy.AppliedConfigMapNames);

        var typed = Fixture();
        var result = await CreateLifecycleClient(typed).UninstallResultAsync(request);
        Assert.True(result.Succeeded);
        Assert.Equal(legacy.RequestedPaths, typed.RequestedPaths);
        Assert.Equal(legacy.DeleteRequestBodies, typed.DeleteRequestBodies);
        Assert.Equal(legacy.AppliedConfigMapNames, typed.AppliedConfigMapNames);
        Assert.Equal(1, result.Value!.DeletedCount);
        Assert.Equal(1, result.Value.PurgedRevisionCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task TypedLifecycle_WaitingUninstallAndRollbackStillRejectNonPositiveTimeouts(int timeout)
    {
        var handler = History(LifecycleRecord(1));
        var client = ScriptedClient(handler);
        var uninstall = RemovalRequest();
        uninstall.Wait = true;
        uninstall.TimeoutSeconds = timeout;
        var rollback = RollbackRequest();
        rollback.TimeoutSeconds = timeout;

        var removal = await client.UninstallResultAsync(uninstall);
        var restore = await client.RollbackResultAsync(rollback);
        Assert.Equal("TimeoutSeconds", Assert.Single(removal.Diagnostics).Field);
        Assert.Equal("TimeoutSeconds", Assert.Single(restore.Diagnostics).Field);
        Assert.Empty(handler.Requests);
    }

    private static ReleaseLifecycleState RollbackState()
    {
        var state = new ReleaseLifecycleState();
        state.AddRecord(LifecycleRecord(1, "superseded"));
        state.AddRecord(LifecycleRecord(2));
        return state;
    }

    private static HelmReleaseRecord LifecycleRecord(int revision, string status = "deployed", string manifest = TestMap)
        => new()
        {
            Name = "demo", Namespace = "test-ns", Revision = revision, Status = status,
            ChartName = "fixture", ChartVersion = "1.0.0", Manifest = manifest, UpdatedAt = DateTimeOffset.UtcNow
        };

    private static HelmRollbackRequest RollbackRequest(int revision = 0)
        => new() { ReleaseName = "demo", Revision = revision, Wait = false, DisableHooks = true };

    private static HelmUninstallRequest RemovalRequest(bool keep = false)
        => new() { ReleaseName = "demo", KeepHistory = keep, DisableHooks = true };

    private static string SecretPath(int revision) => TestSecrets + "/sh.helm.release.v1.demo.v" + revision;

    private static KubernetesApiHandler History(params HelmReleaseRecord[] records)
    {
        var items = records.Select(r => HelmReleaseStore.BuildSecret(r, null, r.UpdatedAt)).ToArray();
        var json = ReleaseLifecycleState.JsonDefaults;
        var handler = new KubernetesApiHandler()
            .RespondAlways(HttpMethod.Get, TestSecrets, HttpStatusCode.OK, JsonSerializer.Serialize(new { items }, json));
        foreach (var secret in items)
            handler.RespondAlways(HttpMethod.Get, TestSecrets + "/" + secret.Metadata.Name, HttpStatusCode.OK,
                JsonSerializer.Serialize(secret, json));
        return handler;
    }

    private static HelmClient ScriptedClient(KubernetesApiHandler handler)
        => new(new StaticHelmOptionsProvider(new HelmExecutionOptions { DefaultNamespace = "test-ns" }),
            (_, _, _, _) => Task.FromResult(KubernetesTestClientBuilder.Create(handler)));
}
