using System.Net;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.Release;

namespace HelmSharp.Tests;

public sealed class ReleaseInspectorTests
{
    private static readonly DateTimeOffset Updated = new(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(-3));

    private static HelmReleaseRecord Release(int revision = 1) => new()
    {
        Name = "demo",
        Namespace = "team",
        ChartName = "web",
        ChartVersion = "2.0.1",
        Revision = revision,
        UpdatedAt = Updated,
        Manifest = "kind: ConfigMap",
        ValuesYaml = "replicas: 2",
        ComputedValuesYaml = "replicas: 2\nport: 80\n",
        Notes = "Ready.\n"
    };

    [Fact]
    public async Task Status_ZeroSelectsHighestRevisionEvenWhenNotDeployed()
    {
        var fixture = new Fixture(Release(2), Release(7) with { Status = "failed" }, Release(1));
        var result = await fixture.Inspector.StatusAsync("demo", 0, null, default);
        Success(result, """
            {
              "name": "demo",
              "namespace": "team",
              "revision": 7,
              "status": "failed",
              "chart": "web-2.0.1",
              "app_version": null,
              "updated": "2026-01-02T03:04:05.0000000-03:00",
              "description": null,
              "notes": "Ready.\n"
            }
            """.ReplaceLineEndings());
        Assert.Equal("team", Assert.Single(fixture.Readers).Namespace);
        fixture.AssertReleased(1);
    }

    [Fact]
    public async Task ExplicitRevision_PreservesStoredTextAndComputedSnapshot()
    {
        var older = Release() with { Notes = " " };
        var latest = Release(3) with
        {
            Manifest = "latest", ValuesYaml = "new", ComputedValuesYaml = "computed", Status = "uninstalled"
        };
        var fixture = new Fixture(older, latest);
        var inspector = fixture.Inspector;

        Success(await inspector.GetManifestAsync("demo", null, 1, default), older.Manifest);
        Success(await inspector.GetManifestAsync("demo", null, 0, default), latest.Manifest);
        Success(await inspector.GetValuesAsync("demo", 1, null, false, default), older.ValuesYaml);
        Success(await inspector.GetValuesAsync("demo", 1, null, true, default), older.ComputedValuesYaml);
        Success(await inspector.GetNotesAsync("demo", null, 1, default), "No notes found for this release.");
        Success(await inspector.GetNotesAsync("demo", null, 0, default), "Ready.\n");
        Success(await inspector.GetHooksAsync("demo", null, 1, default), "No hooks found for this release.");
        Success(await inspector.GetAllAsync("demo", null, 1, default), Lines(
            "NAME: demo", "NAMESPACE: team", "REVISION: 1", "STATUS: deployed", "CHART: web-2.0.1",
            "APP VERSION: N/A", "UPDATED: 2026-01-02 03:04:05 -03:00", "",
            "MANIFEST:", "kind: ConfigMap", "", "VALUES:", "replicas: 2"));
        fixture.AssertReleased(8);
    }

    [Fact]
    public async Task Hooks_FormatsPersistedExecutionAndIgnoresUnknownEvents()
    {
        var hook = new HelmReleaseHookRecord
        {
            Name = "verify",
            Manifest = "apiVersion: v1\nkind: Pod\nmetadata: {name: verify}\n",
            Events = ["pre-install", "unknown", "test"],
            Weight = -1,
            DeletePolicies = ["hook-succeeded", "other"],
            LastRunPhase = "Succeeded",
            LastRunStartedAt = Updated,
            LastRunCompletedAt = Updated.AddSeconds(1)
        };
        var fixture = new Fixture(Release() with { Hooks = [hook] });
        Success(await fixture.Inspector.GetHooksAsync("demo", null, 0, default), Lines(
            "---", "# Hook: verify", "# Events: PreInstall, Test", "# Weight: -1",
            "# Delete Policies: HookSucceeded", "# Last Run Phase: Succeeded",
            "# Last Run Started: 2026-01-02T03:04:05.0000000-03:00",
            "# Last Run Completed: 2026-01-02T03:04:06.0000000-03:00", hook.Manifest));
        fixture.AssertReleased(1);
    }

    [Fact]
    public async Task Hooks_ReconstructsLegacyHookWithoutChangingManifest()
    {
        const string manifest = """
            apiVersion: v1
            kind: Pod
            metadata:
              name: legacy
              annotations:
                helm.sh/hook: test
            """;
        var fixture = new Fixture(Release() with { Manifest = manifest });
        Success(await fixture.Inspector.GetHooksAsync("demo", null, 0, default), Lines(
            "---", "# Hook: legacy", "# Events: Test", "# Weight: 0",
            "# Delete Policies: BeforeHookCreation", "# Last Run Phase: Unknown", manifest));
        Success(await fixture.Inspector.GetManifestAsync("demo", null, 0, default), manifest);
        fixture.AssertReleased(2);
    }

    [Fact]
    public async Task HistoryAndList_PreserveOrderAndFilterBeforeLimit()
    {
        var excluded = Release() with { Name = "excluded" };
        var first = Release(5) with { Labels = new() { ["tier"] = "web", ["env"] = "test" } };
        var last = first with { Revision = 2 };
        var fixture = new Fixture(excluded, first, last);
        fixture.Options.DefaultNamespace = null;
        var inspector = fixture.Inspector;
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };

        Success(await inspector.HistoryAsync("demo"), JsonSerializer.Serialize(new[] { excluded, first, last }, json));
        Success(await inspector.ListReleasesAsync(allNamespaces: true, selector: " tier=web,env=test ", limit: 1),
            JsonSerializer.Serialize(new[] { first }, json));
        Success(await inspector.ListReleasesAsync("other", selector: "env=test", limit: 0),
            JsonSerializer.Serialize(new[] { first, last }, json));
        Assert.Equal("default", fixture.Readers[0].Namespace);
        Assert.Null(fixture.Readers[1].Namespace);
        Assert.True(fixture.Readers[1].AllNamespaces);
        Assert.Equal("other", fixture.Readers[2].Namespace);
        fixture.AssertReleased(3);
    }

    [Theory]
    [InlineData("a!=b")]
    [InlineData("a=1,a=2")]
    [InlineData("a=b=c")]
    public async Task InvalidSelector_ReportsAfterListRead(string selector)
    {
        var fixture = new Fixture();
        Failure(await fixture.Inspector.ListReleasesAsync(selector: selector),
            $"unsupported label selector: {selector}. Only comma-separated exact key=value matches are supported.");
        Assert.Equal("team", Assert.Single(fixture.Readers).Namespace);
        fixture.AssertReleased(1);
    }

    [Theory]
    [InlineData(-2, "release: revision must be zero or a positive integer: -2")]
    [InlineData(0, "release: not found: demo")]
    [InlineData(17, "release: revision 17 not found: demo")]
    public async Task MissingRevision_AllCommandsAgreeAndNegativeRevisionSkipsHistory(int revision, string diagnostic)
    {
        var fixture = revision == 0 ? new Fixture() : new Fixture(Release());
        var inspector = fixture.Inspector;
        Failure(await inspector.StatusAsync("demo", revision, "ns", default), diagnostic);
        Failure(await inspector.GetValuesAsync("demo", revision, "ns", true, default), diagnostic);
        Failure(await inspector.GetManifestAsync("demo", "ns", revision, default), diagnostic);
        Failure(await inspector.GetNotesAsync("demo", "ns", revision, default), diagnostic);
        Failure(await inspector.GetHooksAsync("demo", "ns", revision, default), diagnostic);
        Failure(await inspector.GetAllAsync("demo", "ns", revision, default), diagnostic);
        Assert.All(fixture.Readers, r => Assert.Equal(revision < 0 ? null : "ns", r.Namespace));
        fixture.AssertReleased(6);
    }

    [Fact]
    public async Task ReaderFailure_PropagatesCancellationAndDisposesExactlyOnce()
    {
        using var caller = new CancellationTokenSource();
        var fixture = new Fixture(Release()) { CancelOnRead = caller };
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            fixture.Inspector.GetNotesAsync("demo", null, 0, caller.Token));
        Assert.Equal(caller.Token, error.CancellationToken);
        fixture.AssertReleased(1);
    }

    [Fact]
    public async Task Facade_RealReaderOnlyListsSecrets()
    {
        const string path = "/api/v1/namespaces/team/secrets";
        var handlers = new List<KubernetesApiHandler>();
        var client = new HelmClient(new Fixture(), (_, _, _, _) =>
        {
            var handler = new KubernetesApiHandler().RespondAlways(HttpMethod.Get, path, HttpStatusCode.OK,
                """{"kind":"SecretList","apiVersion":"v1","items":[]}""");
            handlers.Add(handler);
            return Task.FromResult(KubernetesTestClientBuilder.Create(handler));
        });
        Success(await client.ListReleasesAsync(), "[]");
        Failure(await client.HistoryAsync("demo"), "release: not found: demo");
        Failure(await client.StatusAsync("demo"), "release: not found: demo");
        Failure(await client.GetValuesAsync("demo"), "release: not found: demo");
        Assert.Equal(4, handlers.Count);
        Assert.All(handlers, handler =>
        {
            var request = Assert.Single(handler.Requests);
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.StartsWith(path + "?", request.PathAndQuery);
        });
    }

    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines) + Environment.NewLine;

    private static void Success(CommandResult result, string output)
    {
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(output, result.StandardOutput);
        Assert.Empty(result.StandardError);
    }

    private static void Failure(CommandResult result, string error)
    {
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.StandardOutput);
        Assert.Equal(error, result.StandardError);
    }

    private sealed class Fixture : IHelmOptionsProvider
    {
        public HelmExecutionOptions Options { get; } = new() { DefaultNamespace = "team" };
        public CancellationTokenSource? CancelOnRead { get; init; }
        public List<Reader> Readers { get; } = [];
        public ReleaseInspector Inspector { get; }

        public Fixture(params HelmReleaseRecord[] records)
        {
            Inspector = new ReleaseInspector(new OperationContextFactory(this), (options, token) =>
            {
                Assert.Same(Options, options);
                var reader = new Reader(records, token, CancelOnRead);
                Readers.Add(reader);
                return Task.FromResult<IReleaseReader>(reader);
            });
        }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(Options);

        public void AssertReleased(int count)
        {
            Assert.Equal(count, Readers.Count);
            Assert.All(Readers, r => Assert.Equal(1, r.DisposeCount));
        }
    }

    private sealed class Reader(
        IReadOnlyList<HelmReleaseRecord> records,
        CancellationToken openedWith,
        CancellationTokenSource? cancelOnRead) : IReleaseReader
    {
        public string? Namespace { get; private set; }
        public bool AllNamespaces { get; private set; }
        public int DisposeCount { get; private set; }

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

        private Task<IReadOnlyList<HelmReleaseRecord>> Read(string? namespaceName, CancellationToken token)
        {
            Assert.Equal(openedWith, token);
            Namespace = namespaceName;
            cancelOnRead?.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.FromResult(records);
        }

        public void Dispose() => DisposeCount++;
    }
}
