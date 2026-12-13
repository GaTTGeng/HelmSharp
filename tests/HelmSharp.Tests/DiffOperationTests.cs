using System.Net;
using HelmSharp.Action;
using HelmSharp.Release;

namespace HelmSharp.Tests;

public sealed class DiffOperationTests
{
    [Theory]
    [InlineData("failed", "true")]
    [InlineData("pending-upgrade", "true")]
    [InlineData("uninstalled", "false")]
    public async Task Diff_ShowsLatestDeployedButRendersAfterHighestRevision(string latest, string upgrade)
    {
        var reader = new Reader([
            new() { Revision = 7, Status = latest, Manifest = "not-current" },
            new() { Revision = 2, Status = "deployed", Manifest = "older" },
            new() { Revision = 4, Status = "Deployed", Manifest = "current\n" }
        ]);
        var provider = new Options();
        var request = new HelmUpgradeInstallRequest
        {
            ReleaseName = "ignored",
            Chart = TestFixtures.ChartPath("builtins"),
            SetStringValues = new() { ["image.repository"] = "overridden" }
        };
        var result = await Create(provider, reader).DiffAsync("demo", request);
        var nl = Environment.NewLine;
        Assert.Equal(0, result.ExitCode);
        Assert.Empty(result.StandardError);
        Assert.StartsWith($"=== Current Manifest ==={nl}current\n{nl}=== New Manifest ==={nl}", result.StandardOutput);
        Assert.Contains("release-name: \"demo\"", result.StandardOutput);
        Assert.Contains("release-namespace: \"team\"", result.StandardOutput);
        Assert.Contains($"release-is-upgrade: \"{upgrade}\"", result.StandardOutput);
        Assert.Contains("release-revision: \"8\"", result.StandardOutput);
        Assert.Contains("capabilities-kube-version: \"v1.31.0\"", result.StandardOutput);
        Assert.Contains("values-repository: \"overridden\"", result.StandardOutput);
        Assert.EndsWith(nl, result.StandardOutput);
        Assert.Equal(2, provider.Reads);
        Assert.Equal(1, reader.DisposeCount);
    }

    [Fact]
    public async Task Diff_CanceledHistoryPrecedesChartLoadAndDisposesReader()
    {
        using var caller = new CancellationTokenSource();
        var reader = new Reader([]) { CancelOnRead = caller };
        var provider = new Options();
        var operation = Create(provider, reader);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            operation.DiffAsync("demo", new HelmUpgradeInstallRequest { Chart = "missing" }, caller.Token));
        Assert.Equal(caller.Token, error.CancellationToken);
        Assert.Equal(1, provider.Reads);
        Assert.Equal(1, reader.DisposeCount);
    }

    [Fact]
    public async Task Diff_UsesDirectLoadAfterHistoryAndDisposesReaderOnFailure()
    {
        var reader = new Reader([]);
        var provider = new Options { FailOnLoad = true };
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Create(provider, reader).DiffAsync(
            "demo", new HelmUpgradeInstallRequest { Chart = "https://repo.test/chart.tgz" }));
        Assert.Equal("load options", error.Message);
        Assert.Equal(1, reader.Reads);
        Assert.Equal(1, reader.DisposeCount);
    }

    [Fact]
    public async Task Facade_ForwardsKubeConfigAndOnlyReadsSecrets()
    {
        using var caller = new CancellationTokenSource();
        const string path = "/api/v1/namespaces/other/secrets";
        var handler = new KubernetesApiHandler().RespondAlways(HttpMethod.Get, path, HttpStatusCode.OK,
            """{"kind":"SecretList","apiVersion":"v1","items":[]}""");
        var client = new HelmClient(new Options(), (_, configPath, content, token) =>
        {
            Assert.Equal("config-path", configPath);
            Assert.Equal("inline", content);
            Assert.Equal(caller.Token, token);
            return Task.FromResult(KubernetesTestClientBuilder.Create(handler));
        });
        var request = new HelmUpgradeInstallRequest
        {
            Namespace = "other",
            KubeConfigPath = "config-path",
            KubeConfigContent = "inline",
            Chart = TestFixtures.ChartPath("builtins")
        };
        var result = await client.DiffAsync("demo", request, caller.Token);
        var nl = Environment.NewLine;
        Assert.StartsWith($"=== Current Manifest ==={nl}{nl}=== New Manifest ==={nl}", result.StandardOutput);
        Assert.Contains("release-revision: \"1\"", result.StandardOutput);
        Assert.Contains("release-is-upgrade: \"false\"", result.StandardOutput);
        var get = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, get.Method);
        Assert.StartsWith(path + "?", get.PathAndQuery);
    }

    private static DiffOperation Create(Options provider, Reader reader)
    {
        var contexts = new OperationContextFactory(provider);
        var charts = new ChartResolver(contexts, _ => throw new InvalidOperationException("Unexpected repository access."));
        return new DiffOperation(contexts, charts, (_, _, _, _) => Task.FromResult<IReleaseReader>(reader));
    }

    private sealed class Options : IHelmOptionsProvider
    {
        public int Reads { get; private set; }
        public bool FailOnLoad { get; init; }

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        {
            if (++Reads == 2 && FailOnLoad)
                throw new InvalidOperationException("load options");

            return ValueTask.FromResult(new HelmExecutionOptions { DefaultNamespace = "team", KubeVersion = "1.31" });
        }
    }

    private sealed class Reader(IReadOnlyList<HelmReleaseRecord> records) : IReleaseReader
    {
        public CancellationTokenSource? CancelOnRead { get; init; }
        public int Reads { get; private set; }
        public int DisposeCount { get; private set; }

        public Task<IReadOnlyList<HelmReleaseRecord>> HistoryAsync(
            string releaseName, string namespaceName, CancellationToken cancellationToken)
        {
            Assert.Equal("demo", releaseName);
            Assert.Equal("team", namespaceName);
            Reads++;
            CancelOnRead?.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(records);
        }

        public Task<IReadOnlyList<HelmReleaseRecord>> ListAsync(
            string? namespaceName, bool allNamespaces, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Unexpected list.");

        public void Dispose() => DisposeCount++;
    }
}
