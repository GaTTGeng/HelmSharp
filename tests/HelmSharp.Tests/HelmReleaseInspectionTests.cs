using System.Net;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.DocsSnippets;
using HelmSharp.Release;

namespace HelmSharp.Tests;

public sealed class HelmReleaseInspectionTests
{
    private const string Marker = "SYNTHETIC_PRIVATE_MARKER";
    private static readonly DateTimeOffset Updated = new(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(-3));

    private static HelmReleaseRecord Record(int revision) => new()
    {
        Name = "demo",
        Namespace = "team",
        Revision = revision,
        ChartName = "demo-chart",
        ChartVersion = "2.1.0",
        AppVersion = "3",
        UpdatedAt = Updated,
        FirstDeployedAt = Updated.AddDays(-1),
        Description = "deployed",
        Notes = "Ready.\n",
        Manifest = $"kind: ConfigMap\nmetadata: {{name: demo-{revision}}}\n",
        ValuesYaml = $"revision: {revision}\n",
        ChartValuesYaml = "port: 80\nrevision: 0\n",
        ComputedValuesYaml = $"port: 80\nrevision: {revision}\n",
        RawChartJson = Marker,
        Labels = new() { ["tier"] = "web", ["track"] = "green", ["owner"] = Marker }
    };

    [Fact]
    public async Task List_AppliesExactSelectorsBeforeLimitAndNeverExposesRawRecords()
    {
        var first = Record(7) with { Notes = Marker, Manifest = Marker, ValuesYaml = Marker };
        var fixture = new Fixture(Record(6) with { Labels = null }, first, Record(2));
        var result = await fixture.Client.ListReleasesResultAsync(
            allNamespaces: true, selector: " tier=web,track=green ", limit: 1);
        var releases = Value(result);
        var selected = Assert.Single(releases);
        Assert.Equal(7, selected.Revision);
        Assert.True(fixture.Readers.Single().AllNamespaces);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
        Assert.Throws<NotSupportedException>(() => ((IList<HelmReleaseSummary>)releases).Clear());

        Assert.Empty(Value(await fixture.Client.ListReleasesResultAsync("other", selector: "tier=api")));
        Assert.Equal("other", fixture.Readers.Last().Namespace);
        Assert.False(fixture.Readers.Last().AllNamespaces);
        Assert.Equal([7, 2], Value(await fixture.Client.ListReleasesResultAsync(
            selector: "tier=web", limit: 0)).Select(r => r.Revision));
        fixture.AssertReads(3);
    }

    [Fact]
    public async Task HistoryAndStatus_UseStoredOrderAndHighestRevisionNotLastOrDeployed()
    {
        var latest = Record(7) with { Status = "uninstalled", DeletedAt = Updated, Notes = " " };
        var fixture = new Fixture(Record(2), latest, Record(4) with { Status = "failed" });
        var history = Value(await fixture.Client.HistoryResultAsync("demo"));
        Assert.Equal([2, 7, 4], history.Select(r => r.Revision));
        Assert.Equal("failed", history[2].Status);
        Assert.Equal("team", fixture.Readers.Single().Namespace);

        var status = Value(await fixture.Client.StatusResultAsync("demo"));
        latest.Status = "changed";
        Assert.Equal("uninstalled", status.Status);
        Assert.Equal("uninstalled", history[1].Status);
        Assert.Null(status.Notes);
        Assert.Equal("demo-chart", status.ChartName);
        Assert.Equal("2.1.0", status.ChartVersion);
        Assert.Equal("3", status.AppVersion);
        Assert.Equal(Updated, status.UpdatedAt);
        Assert.Equal(Updated, status.DeletedAt);
        Assert.Equal(Updated.AddDays(-1), status.FirstDeployedAt);
        Assert.Equal("Ready.\n", Value(await fixture.Client.StatusResultAsync("demo", revision: 2)).Notes);
        fixture.AssertReads(3);
    }

    [Theory]
    [InlineData(0, 8)]
    [InlineData(2, 2)]
    public async Task Projections_UseOneSelectedRecordAndPreserveStoredBytes(int revision, int selected)
    {
        var earlier = Record(2) with { Notes = null };
        var later = Record(8) with { Status = "failed" };
        var expected = selected == 2 ? earlier : later;
        var fixture = new Fixture(later, earlier);
        var client = fixture.Client;
        var manifest = Value(await client.GetManifestResultAsync("demo", revision: revision));
        var notes = Value(await client.GetNotesResultAsync("demo", revision: revision));
        var values = Value(await client.GetValuesResultAsync("demo", revision: revision));
        var computed = Value(await client.GetValuesResultAsync("demo", allValues: true, revision: revision));
        var hooks = Value(await client.GetHooksResultAsync("demo", revision: revision));
        var all = Value(await client.GetAllResultAsync("demo", revision: revision));
        foreach (var item in new HelmReleaseIdentity[] { manifest, notes, values, computed, hooks, all })
        {
            Assert.Equal("demo", item.Name);
            Assert.Equal("team", item.Namespace);
            Assert.Equal(selected, item.Revision);
            Assert.DoesNotContain(Marker, JsonSerializer.Serialize(item, item.GetType()));
        }
        Assert.Equal(expected.Manifest, manifest.Manifest);
        Assert.Equal(expected.Notes, notes.Notes);
        Assert.Equal(expected.ValuesYaml, values.Yaml);
        Assert.False(values.Computed);
        Assert.Equal(expected.ComputedValuesYaml, computed.Yaml);
        Assert.True(computed.Computed);
        Assert.Empty(hooks.Hooks);
        Assert.Equal(expected.ValuesYaml, all.ValuesYaml);
        Assert.Equal(expected.Manifest, all.Manifest);
        Assert.Equal(expected.Status, all.Status);
        fixture.AssertReads(6);
    }

    [Fact]
    public async Task Hooks_PreserveOrderExecutionAndPoliciesAndDecodeLegacyRecords()
    {
        const string manifest = "apiVersion: v1\nkind: Pod\nmetadata:\n  name: legacy\n  annotations:\n    helm.sh/hook: test";
        var hook = new HelmReleaseHookRecord
        {
            Name = "verify", Manifest = manifest, Events = ["pre-install", "other", "test"],
            Weight = -2, DeletePolicies = ["hook-succeeded"], LastRunPhase = "Succeeded",
            LastRunStartedAt = Updated, LastRunCompletedAt = Updated.AddSeconds(1)
        };
        var fixture = new Fixture(Record(1) with { Manifest = manifest },
            Record(2) with { Hooks = [hook, hook with { Name = "second" }] });
        var hooks = Value(await fixture.Client.GetHooksResultAsync("demo")).Hooks;
        Assert.Equal(["verify", "second"], hooks.Select(h => h.Name));
        Assert.Equal(manifest, hooks[0].Manifest);
        Assert.Equal(-2, hooks[0].Weight);
        Assert.Equal([HelmHookEvent.PreInstall, HelmHookEvent.Test], hooks[0].Events);
        Assert.Equal([HelmHookDeletePolicy.HookSucceeded], hooks[0].DeletePolicies);
        Assert.Equal("Succeeded", hooks[0].LastRunPhase);
        Assert.Equal(Updated, hooks[0].LastRunStartedAt);
        Assert.Equal(Updated.AddSeconds(1), hooks[0].LastRunCompletedAt);
        Assert.Throws<NotSupportedException>(() => ((IList<HelmHookEvent>)hooks[0].Events).Clear());
        var legacy = Assert.Single(Value(await fixture.Client.GetHooksResultAsync("demo", revision: 1)).Hooks);
        Assert.Equal("legacy", legacy.Name);
        Assert.Equal([HelmHookDeletePolicy.BeforeHookCreation], legacy.DeletePolicies);
        Assert.Null(legacy.LastRunPhase);
        fixture.AssertReads(2);
    }

    [Fact]
    public async Task CompiledExamples_UseDataAndReportOnlySafeWarnings()
    {
        var fixture = new Fixture(Record(1) with { ComputedValuesYaml = "", ValuesYaml = $"revision: 1\nkey: {Marker}" });
        var warnings = new List<string>();
        var status = await ReleaseInspectionExamples.ReadStatusAsync(fixture.Client, "demo", "team", default);
        Assert.Equal(200, status.HttpStatus);
        Assert.Equal(1, status.Revision);
        var result = await ReleaseInspectionExamples.ReadComputedAsync(
            fixture.Client, "demo", "team", 1, warnings.Add, default);
        Assert.True(result.Succeeded);
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        Assert.True(result.Value!.Computed);
        Assert.Contains("port: 80", result.Value.Yaml);
        Assert.Contains("revision: 1", result.Value.Yaml);
        Assert.Contains(Marker, result.Value.Yaml);
        Assert.Equal("release.values_reconstructed", Assert.Single(warnings));
        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal(nameof(IHelmClient.GetValuesRevisionAsync), warning.Operation);
        Assert.Equal(1, warning.Revision);
        Assert.Equal(HelmDiagnosticSeverity.Warning, warning.Severity);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(new { result.Diagnostics, result.Evidence }));
        Assert.DoesNotContain(Marker, result.Value.ToString()!);
        fixture.AssertReads(2);
    }

    [Fact]
    public async Task InvalidInputs_DoNotOpenAReaderOrEchoValues()
    {
        var fixture = new Fixture();
        var selector = Error(await fixture.Client.ListReleasesResultAsync(selector: Marker), "validation.unsupported");
        Assert.Equal("Selector", selector.Field);
        var revision = Error(await fixture.Client.StatusResultAsync("demo", revision: -1), "validation.invalid_option");
        Assert.Equal(HelmOperationPhase.Validate, revision.Phase);
        Assert.Equal("Revision", revision.Field);
        Assert.Null(revision.Revision);
        Assert.Equal("ReleaseName", Error(await fixture.Client.HistoryResultAsync(" "), "validation.invalid_option").Field);
        Assert.Equal("ReleaseName", Error(await fixture.Client.StatusResultAsync("invalid name"), "validation.invalid_option").Field);
        await Assert.ThrowsAsync<ArgumentNullException>(() => fixture.Client.HistoryResultAsync(null!));
        Assert.Throws<ArgumentNullException>(() => new HelmReleaseInspection(null!));
        fixture.AssertReads(0);
    }

    [Fact]
    public async Task BlankNamespace_DoesNotOpenAReader()
    {
        var fixture = new Fixture();
        Assert.Equal("Namespace", Error(await fixture.Client.StatusResultAsync("demo", " "), "validation.invalid_option").Field);
        Assert.Empty(fixture.Readers);
    }

    [Fact]
    public async Task MissingReleaseAndMissingRevision_AreDistinctErrorsWithNoPayload()
    {
        var empty = new Fixture();
        Error(await empty.Client.HistoryResultAsync("demo"), "release.not_found");
        Error(await empty.Client.StatusResultAsync("demo", revision: 1), "release.not_found");
        Assert.Equal(404, (await ReleaseInspectionExamples.ReadStatusAsync(empty.Client, "demo", "team", default)).HttpStatus);
        empty.AssertReads(3);
        var fixture = new Fixture(Record(2));
        Error(await fixture.Client.GetAllResultAsync("demo", revision: 4), "release.revision_missing");
        Error(await fixture.Client.GetValuesResultAsync("demo", revision: 4), "release.revision_missing");
        Error(await fixture.Client.GetManifestResultAsync("demo", revision: 4), "release.revision_missing");
        Error(await fixture.Client.GetNotesResultAsync("demo", revision: 4), "release.revision_missing");
        Error(await fixture.Client.GetHooksResultAsync("demo", revision: 4), "release.revision_missing");
        fixture.AssertReads(5);
    }

    [Theory]
    [InlineData(403, "kube.forbidden")]
    [InlineData(500, "kube.failed")]
    public async Task StoreFailure_UsesOnlyTheAuthorizedNamespaceReadAndRedactsResponse(int status, string code)
    {
        const string path = "/api/v1/namespaces/team/secrets";
        var handler = new KubernetesApiHandler().Respond(HttpMethod.Get, path, (HttpStatusCode)status,
            JsonSerializer.Serialize(new { kind = "Status", apiVersion = "v1", message = Marker, code = status }));
        var sessions = new ReleaseSessionFactory((_, _, _, _) =>
            Task.FromResult(KubernetesTestClientBuilder.Create(handler)));
        var client = new HelmReleaseInspection(new Fixture(), sessions.OpenReaderAsync);
        var error = Error(await client.StatusResultAsync("demo"), code);
        Assert.Equal(status, error.HttpStatus);
        Assert.Equal(HelmOperationPhase.Load, error.Phase);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(path + "?labelSelector=owner=helm,name=demo&watch=false", Uri.UnescapeDataString(request.PathAndQuery));
    }

    [Fact]
    public async Task KnownFailures_AreRedactedAndUnexpectedFaultsStillThrow()
    {
        var fixture = new Fixture { Fault = new HelmReleaseStoreException(Marker, "team", "test", Marker) };
        Error(await fixture.Client.StatusResultAsync("demo"), "storage.read");
        fixture.Fault = new IOException(Marker);
        Error(await fixture.Client.GetAllResultAsync("demo"), "operation.io");
        fixture.Fault = new HttpRequestException(Marker, null, HttpStatusCode.Forbidden);
        Assert.Equal(403, Error(await fixture.Client.HistoryResultAsync("demo"), "kube.forbidden").HttpStatus);
        fixture.Fault = new InvalidOperationException();
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Client.HistoryResultAsync("demo"));
        fixture.Fault = new OperationCanceledException();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Client.ListReleasesResultAsync());
        fixture.AssertReads(5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancellation_WinsOverCompletedReadsAndTransportFailures(bool fail)
    {
        using var caller = new CancellationTokenSource();
        var fixture = new Fixture(Record(1)) { Cancel = caller, Fault = fail ? new IOException(Marker) : null };
        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            fixture.Client.StatusResultAsync("demo", cancellationToken: caller.Token));
        Assert.Equal(caller.Token, exception.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new HelmReleaseInspection(fixture).ListReleasesResultAsync(cancellationToken: caller.Token));
        fixture.AssertReads(1);
    }

    private static T Value<T>(HelmOperationResult<T> result) where T : class
    {
        Assert.True(result.Succeeded);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        return Assert.IsAssignableFrom<T>(result.Value);
    }

    private static HelmDiagnostic Error<T>(HelmOperationResult<T> result, string code) where T : class
    {
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(HelmDiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(code, diagnostic.Code);
        return diagnostic;
    }

    private sealed class Fixture : IHelmOptionsProvider
    {
        public List<Reader> Readers { get; } = [];
        public Exception? Fault { get; set; }
        public CancellationTokenSource? Cancel { get; init; }
        public HelmReleaseInspection Client { get; }
        private int _requests;

        public Fixture(params HelmReleaseRecord[] records)
        {
            Client = new HelmReleaseInspection(this, (_, token) =>
            {
                var reader = new Reader(records, token, this);
                Readers.Add(reader);
                return Task.FromResult<IReleaseReader>(reader);
            });
        }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        {
            _requests++;
            return ValueTask.FromResult(new HelmExecutionOptions { DefaultNamespace = "team" });
        }

        public void AssertReads(int count)
        {
            Assert.Equal(count, _requests);
            Assert.Equal(count, Readers.Count);
            Assert.All(Readers, reader =>
            {
                Assert.Equal(1, reader.Reads);
                Assert.Equal(1, reader.Disposals);
            });
        }
    }

    private sealed class Reader(
        IReadOnlyList<HelmReleaseRecord> records, CancellationToken token, Fixture fixture) : IReleaseReader
    {
        public string? Namespace { get; private set; }
        public bool AllNamespaces { get; private set; }
        public int Reads { get; private set; }
        public int Disposals { get; private set; }

        public Task<IReadOnlyList<HelmReleaseRecord>> ListAsync(
            string? namespaceName, bool allNamespaces, CancellationToken cancellationToken)
        {
            AllNamespaces = allNamespaces;
            return Read(namespaceName, cancellationToken);
        }

        public Task<IReadOnlyList<HelmReleaseRecord>> HistoryAsync(
            string releaseName, string namespaceName, CancellationToken cancellationToken)
        {
            Assert.Equal("demo", releaseName);
            return Read(namespaceName, cancellationToken);
        }

        private Task<IReadOnlyList<HelmReleaseRecord>> Read(string? namespaceName, CancellationToken cancellationToken)
        {
            Assert.Equal(token, cancellationToken);
            Namespace = namespaceName;
            Reads++;
            fixture.Cancel?.Cancel();
            if (fixture.Fault is { } error) throw error;
            return Task.FromResult(records);
        }

        public void Dispose() => Disposals++;
    }
}
