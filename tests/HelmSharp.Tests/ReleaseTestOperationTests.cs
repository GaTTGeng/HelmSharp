using System.Net;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.Release;
using k8s;
using k8s.Models;

namespace HelmSharp.Tests;

public sealed class ReleaseTestOperationTests
{
    private const string Secrets = "/api/v1/namespaces/team/secrets";
    private const string Secret = Secrets + "/sh.helm.release.v1.demo.v2";
    private const string Jobs = "/apis/batch/v1/namespaces/team/jobs";
    private const string Pods = "/api/v1/namespaces/team/pods";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CommandWaitsForJobAndPodAndPersistsBothPhases(bool podSucceeded)
    {
        var handler = Responses(podSucceeded);
        var direct = Responses(podSucceeded);
        var result = await RunAsync(handler, default, viaClient: true);
        var command = await RunAsync(direct, default, viaClient: false);

        Assert.Equal(result.ExitCode, command.ExitCode);
        Assert.Equal(result.StandardOutput, command.StandardOutput);
        Assert.Equal(result.StandardError, command.StandardError);
        Assert.Equal(handler.Requests.Select(r => (r.Method, r.PathAndQuery)),
            direct.Requests.Select(r => (r.Method, r.PathAndQuery)));

        Assert.Equal(podSucceeded ? 0 : 1, result.ExitCode);
        Assert.Empty(podSucceeded ? result.StandardError : result.StandardOutput);
        var output = podSucceeded ? result.StandardOutput : result.StandardError;
        Assert.Contains("All 1 resources are ready", output);
        Assert.Contains("PASSED: migration", output);
        Assert.Contains(podSucceeded ? "Pod/probe completed" : "FAILED: probe: Pod hook failed: Rejected", output);
        Assert.EndsWith((podSucceeded ? "TEST RESULTS: 2 passed, 0 failed" : "TEST RESULTS: 1 passed, 1 failed")
            + ", 2 total" + Environment.NewLine, output);
        Assert.Equal([Jobs, Pods], handler.Requests.Where(r => r.Method == HttpMethod.Post).Select(r => r.PathAndQuery));
        Assert.DoesNotContain(handler.Requests, request => request.PathAndQuery.Contains("/log", StringComparison.Ordinal));

        var saved = ReadSave(handler);
        Assert.Equal(saved.Hooks.Select(h => h.LastRunPhase), ReadSave(direct).Hooks.Select(h => h.LastRunPhase));
        Assert.Equal(["Succeeded", podSucceeded ? "Succeeded" : "Failed"], saved.Hooks.Select(h => h.LastRunPhase));
        Assert.All(saved.Hooks, hook =>
        {
            Assert.NotNull(hook.LastRunStartedAt);
            Assert.NotNull(hook.LastRunCompletedAt);
            Assert.Equal(["hook-failed"], hook.OutputLogPolicies);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancellationDuringJobStillFinalizesMetadataAndSkipsPod(bool viaClient)
    {
        using var caller = new CancellationTokenSource();
        var handler = Responses(podSucceeded: true);
        handler.CancelAfterRequestMethod = HttpMethod.Post;
        handler.CancellationToTrigger = caller;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(handler, caller.Token, viaClient));

        Assert.DoesNotContain(handler.Requests, request => request.PathAndQuery.StartsWith(Pods, StringComparison.Ordinal));
        var saved = ReadSave(handler);
        Assert.Equal("Failed", saved.Hooks[0].LastRunPhase);
        Assert.Null(saved.Hooks[1].LastRunStartedAt);
    }

    [Fact]
    public async Task OperationRechecksOptionsBeforeOpeningAndBorrowsTheCallerForZeroTimeout()
    {
        using var caller = new CancellationTokenSource();
        var settings = new Options();
        var handler = new KubernetesApiHandler().Respond(HttpMethod.Get, Secrets, HttpStatusCode.OK, """{"items":[]}""");
        var opened = 0;
        var sessions = new ReleaseSessionFactory((_, path, content, token) =>
        {
            opened++;
            Assert.Null(path);
            Assert.Null(content);
            Assert.Equal(caller.Token, token);
            return Task.FromResult(KubernetesTestClientBuilder.Create(handler));
        });
        var operation = new ReleaseTestOperation(new OperationContextFactory(settings), sessions);
        settings.Value.ServerSideApply = true;
        await Assert.ThrowsAsync<NotSupportedException>(() => operation.TestAsync("demo"));
        Assert.Equal(0, opened);

        settings.Value = new HelmExecutionOptions { DefaultNamespace = "other" };
        var result = await operation.TestAsync("demo", "team", timeoutSeconds: 0, cancellationToken: caller.Token);
        Assert.Equal("release: not found: demo", result.StandardError);
        Assert.Equal(1, opened);
        Assert.StartsWith(Secrets + "?", Assert.Single(handler.Requests).PathAndQuery);
    }

    private static Task<CommandResult> RunAsync(KubernetesApiHandler handler, CancellationToken token, bool viaClient)
    {
        var provider = new Options();
        Task<Kubernetes> Open(HelmExecutionOptions options, string? path, string? content, CancellationToken operation)
            => Task.FromResult(KubernetesTestClientBuilder.Create(handler));

        if (viaClient)
            return new HelmClient(provider, Open).TestAsync("demo", showLogs: true, cancellationToken: token);

        var operation = new ReleaseTestOperation(new OperationContextFactory(provider), new ReleaseSessionFactory(Open));
        return operation.TestAsync("demo", showLogs: true, cancellationToken: token);
    }

    private static HelmReleaseRecord ReadSave(KubernetesApiHandler handler)
    {
        var request = Assert.Single(handler.Requests, r => r.Method == HttpMethod.Put && r.PathAndQuery == Secret);
        return HelmReleaseStore.ReadRecord(JsonSerializer.Deserialize<V1Secret>(request.Content!, Json)!);
    }

    private static KubernetesApiHandler Responses(bool podSucceeded)
    {
        static HelmReleaseHookRecord Hook(string api, string kind, string name) => new()
        {
            Name = name, Kind = kind, Events = ["test"], OutputLogPolicies = ["hook-failed"],
            Manifest = $"apiVersion: {api}\nkind: {kind}\nmetadata:\n  name: {name}\n"
        };
        var record = new HelmReleaseRecord
        {
            Name = "demo", Namespace = "team", Revision = 2, ChartName = "fixture", ChartVersion = "1.0.0",
            UpdatedAt = DateTimeOffset.UtcNow,
            Hooks = [Hook("batch/v1", "Job", "migration"), Hook("v1", "Pod", "probe")]
        };
        var secret = HelmReleaseStore.BuildSecret(record, null, record.UpdatedAt);
        var body = JsonSerializer.Serialize(secret, Json);
        var list = JsonSerializer.Serialize(new { items = new[] { secret } }, Json);
        var podStatus = podSucceeded ? "Succeeded" : "Failed";
        return new KubernetesApiHandler()
            .RespondAlways(HttpMethod.Get, Secrets, HttpStatusCode.OK, list)
            .Respond(HttpMethod.Get, Secret, HttpStatusCode.OK, body)
            .Respond(HttpMethod.Put, Secret, HttpStatusCode.OK, body)
            .Respond(HttpMethod.Get, Jobs + "/migration", HttpStatusCode.NotFound, """{"code":404}""")
            .Respond(HttpMethod.Post, Jobs, HttpStatusCode.Created)
            .Respond(HttpMethod.Get, Jobs + "/migration", HttpStatusCode.OK, """
                {"metadata":{"name":"migration"},"status":{"conditions":[{"type":"Complete","status":"True"}]}}
                """)
            .Respond(HttpMethod.Get, Pods + "/probe", HttpStatusCode.NotFound, """{"code":404}""")
            .Respond(HttpMethod.Post, Pods, HttpStatusCode.Created)
            .Respond(HttpMethod.Get, Pods + "/probe", HttpStatusCode.OK, $$$"""
                {"metadata":{"name":"probe"},"status":{"phase":"{{{podStatus}}}","reason":"Rejected"}}
                """);
    }

    private sealed class Options : IHelmOptionsProvider
    {
        internal HelmExecutionOptions Value { get; set; } = new() { DefaultNamespace = "team" };

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(Value);
    }
}
