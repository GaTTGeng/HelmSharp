using HelmSharp.Action;
using HelmSharp.Chart;
using HelmSharp.Repo;

namespace HelmSharp.Tests;

public sealed class DependencyOperationTests : IDisposable
{
    private const string FileDependency = """
        dependencies:
          - name: lib
            alias: shared
            version: 1.x
            repository: file://../lib%20source
        """;

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("helmsharp-dependencies-");
    private readonly Options _options = new();
    private readonly List<HelmRepositoryOptions> _settings = [];
    private readonly List<LocalOnlyHandler> _handlers = [];

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task NullRequestsFailBeforeReadingOptions()
    {
        var operation = Create();
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => operation.UpdateAsync((HelmDependencyUpdateRequest)null!));
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => operation.BuildAsync((HelmDependencyBuildRequest)null!));
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => operation.ListAsync((HelmDependencyListRequest)null!));
        Assert.Equal(0, _options.Reads);
        Assert.Empty(_handlers);
    }

    [Fact]
    public async Task EmptyChart_PreservesOptionsReadsAndWarningWithoutOpeningARepository()
    {
        var chart = await ChartAsync("parent", "parent");
        var operation = Create();

        Assert.Equal("No dependencies found in Chart.yaml", (await operation.UpdateAsync(chart)).StandardOutput);
        Assert.Equal(2, _options.Reads);
        Assert.Equal("No dependencies found in Chart.yaml", (await operation.BuildAsync(chart)).StandardOutput);
        Assert.Equal(3, _options.Reads);
        var list = await operation.ListAsync(chart);
        Assert.Equal($"WARNING: no dependencies at {Path.Combine(chart, "charts")}{Environment.NewLine}", list.StandardOutput);
        Assert.Equal(5, _options.Reads);
        Assert.Empty(_handlers);
        Assert.Single(Directory.GetFileSystemEntries(chart));
    }

    [Fact]
    public async Task CanceledReadsPropagateWithoutStaging()
    {
        var chart = await ChartAsync("parent", "parent", FileDependency);
        var operation = Create();
        var token = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation.UpdateAsync(chart, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation.BuildAsync(chart, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation.ListAsync(chart, token));
        Assert.Empty(_handlers);
        Assert.Single(Directory.GetFileSystemEntries(chart));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationAfterStagingStarts_DisposesRepositoryAndKeepsExistingState(bool build)
    {
        var chart = await ChartAsync("parent", "parent", FileDependency);
        await ChartAsync("lib source", "lib");
        Assert.True((await Create().UpdateAsync(chart)).Succeeded);
        var archive = Path.Combine(chart, "charts", "lib-1.2.3.tgz");
        var before = await File.ReadAllBytesAsync(archive);
        var lockPath = Path.Combine(chart, "Chart.lock");
        var original = await File.ReadAllBytesAsync(lockPath);

        using var caller = new CancellationTokenSource();
        var operation = Create(caller.Cancel);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            build ? operation.BuildAsync(chart, caller.Token) : operation.UpdateAsync(chart, caller.Token));

        Assert.Equal(caller.Token, error.CancellationToken);
        Assert.Equal(before, await File.ReadAllBytesAsync(archive));
        Assert.Equal(original, await File.ReadAllBytesAsync(lockPath));
        Assert.Empty(Directory.GetDirectories(chart, ".helmsharp-dependency-*"));
        Assert.Equal(2, _handlers.Count);
        Assert.All(_handlers, handler => Assert.Equal(1, handler.DisposeCount));
    }

    [Fact]
    public async Task Update_MissingVendoredDependencyDoesNotInstallEarlierFileDependency()
    {
        var chart = await ChartAsync("parent", "parent", FileDependency +
            "\n  - name: missing\n    version: 1.0.0\n    repository: ''\n");
        await ChartAsync("lib source", "lib");
        var lockPath = Path.Combine(chart, "Chart.lock");
        await File.WriteAllTextAsync(lockPath, "digest: preserved\n");

        var result = await Create().UpdateAsync(chart);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Resolved dependency: lib (1.2.3)", result.StandardError);
        Assert.Contains("Error: Dependency 'missing' failed: Local dependency directory was not found:", result.StandardError);
        Assert.Equal("digest: preserved\n", await File.ReadAllTextAsync(lockPath));
        Assert.False(Directory.Exists(Path.Combine(chart, "charts")));
        Assert.Empty(Directory.GetDirectories(chart, ".helmsharp-dependency-*"));
        Assert.Equal(1, Assert.Single(_handlers).DisposeCount);
    }

    [Theory]
    [InlineData(null, "Chart.lock is missing. Run dependency update before dependency build.")]
    [InlineData("dependencies: []", "Invalid Chart.lock: Chart.lock is missing the required digest.")]
    [InlineData("digest: stale\ndependencies: []",
        "Chart.lock is inconsistent with Chart.yaml: Resolved dependency count (0) does not match Chart.yaml (1).")]
    [InlineData("digest: stale\ndependencies: [{name: lib, version: 1.2.3}]",
        "Chart.lock is out of sync with Chart.yaml. Run dependency update before dependency build.")]
    public async Task Build_RejectsInvalidLockBeforeOpeningRepositoryOrStaging(string? contents, string error)
    {
        var chart = await ChartAsync("parent", "parent", FileDependency);
        var lockPath = Path.Combine(chart, "Chart.lock");
        if (contents is not null) await File.WriteAllTextAsync(lockPath, contents);

        var result = await Create().BuildAsync(new HelmDependencyBuildRequest { ChartPath = chart });

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(error, result.StandardError);
        Assert.Empty(_handlers);
        Assert.Empty(Directory.GetDirectories(chart));
        Assert.Equal(contents, File.Exists(lockPath) ? await File.ReadAllTextAsync(lockPath) : null);
    }

    [Fact]
    public async Task FileAlias_RoundTripsThroughUpdateBuildAndListWithIsolatedPaths()
    {
        var chart = await ChartAsync("parent", "parent", FileDependency);
        await ChartAsync("lib source", "lib");
        var operation = Create();
        var config = Path.Combine(_root.FullName, "repositories.yaml");
        var cache = Path.Combine(_root.FullName, "cache");
        var update = await operation.UpdateAsync(new HelmDependencyUpdateRequest
        {
            ChartPath = chart, RepositoryConfigPath = config, RepositoryCachePath = cache, SkipRepositoryRefresh = true
        });
        Assert.True(update.Succeeded, update.StandardError);
        var lockPath = Path.Combine(chart, "Chart.lock");
        var original = await File.ReadAllBytesAsync(lockPath);
        var archive = Path.Combine(chart, "charts", "lib-1.2.3.tgz");
        Assert.True(File.Exists(archive));
        File.Delete(archive);
        Assert.Contains("\tmissing", (await operation.ListAsync(chart)).StandardOutput);

        var build = await operation.BuildAsync(new HelmDependencyBuildRequest
        {
            ChartPath = chart, RepositoryConfigPath = config, RepositoryCachePath = cache
        });
        Assert.True(build.Succeeded, build.StandardError);
        Assert.Equal("lib", (await HelmChartLoader.LoadAsync(archive, CancellationToken.None)).Name);
        Assert.Equal(original, await File.ReadAllBytesAsync(lockPath));
        var list = await operation.ListAsync(new HelmDependencyListRequest { ChartPath = chart, IncludeDiagnostics = false });
        Assert.Equal($"NAME\tVERSION\tREPOSITORY\tSTATUS{Environment.NewLine}" +
            $"lib\t1.x\tfile://../lib%20source\tok{Environment.NewLine}{Environment.NewLine}", list.StandardOutput);
        Assert.Equal(2, _settings.Count);
        Assert.All(_settings, settings =>
        {
            Assert.Equal(config, settings.RepositoryConfigPath);
            Assert.Equal(cache, settings.CacheDirectory);
            Assert.Same(_options.Limits, settings.ArchiveLimits);
        });
        Assert.All(_handlers, handler => Assert.Equal(1, handler.DisposeCount));
        Assert.Empty(Directory.GetDirectories(chart, ".helmsharp-dependency-*"));
    }

    [Fact]
    public async Task Build_RespectsOptionalArchiveDigestWithoutChangingLock()
    {
        var chart = await ChartAsync("parent", "parent", FileDependency);
        await ChartAsync("lib source", "lib");
        var operation = Create();
        Assert.True((await operation.UpdateAsync(chart)).Succeeded);
        var lockPath = Path.Combine(chart, "Chart.lock");
        var lines = (await File.ReadAllLinesAsync(lockPath)).ToList();
        var versionLine = lines.FindIndex(line => line.StartsWith("  version:", StringComparison.Ordinal));
        lines.Insert(versionLine, $"  digest: sha256:{new string('0', 64)}");
        await File.WriteAllLinesAsync(lockPath, lines);
        var archive = Path.Combine(chart, "charts", "lib-1.2.3.tgz");
        File.Delete(archive);

        var rejected = await operation.BuildAsync(chart);
        Assert.Equal(1, rejected.ExitCode);
        Assert.Contains("Dependency 'lib' digest mismatch", rejected.StandardError);
        Assert.False(File.Exists(archive));
        Assert.Empty(Directory.GetDirectories(chart, ".helmsharp-dependency-*"));

        var accepted = await operation.BuildAsync(new HelmDependencyBuildRequest { ChartPath = chart, VerifyDigests = false });
        Assert.True(accepted.Succeeded, accepted.StandardError);
        Assert.True(File.Exists(archive));
        Assert.Equal(lines, await File.ReadAllLinesAsync(lockPath));
    }

    [Fact]
    public async Task Facade_PackagingWithUpdateIncludesTheResolvedAlias()
    {
        var chart = await ChartAsync("parent", "parent", FileDependency);
        await ChartAsync("lib source", "lib");
        var client = new HelmClient(_options,
            (_, _, _, _) => throw new InvalidOperationException("Unexpected cluster access."), OpenRepository);
        var result = await client.PackageAsync(new HelmPackageRequest
        {
            ChartPath = chart, Destination = _root.FullName, DependencyUpdate = true
        });

        Assert.True(result.Succeeded, result.StandardError);
        var archive = Path.Combine(_root.FullName, "parent-1.2.3.tgz");
        var packaged = await HelmChartLoader.LoadAsync(archive, CancellationToken.None);
        Assert.Equal("1.2.3", packaged.Subcharts["shared"].Version);
        Assert.Equal(1, Assert.Single(_handlers).DisposeCount);
        Assert.Contains("Chart.lock is already up to date.", (await client.DependencyUpdateAsync(chart)).StandardOutput);
    }

    private async Task<string> ChartAsync(string directory, string name, string dependencies = "")
    {
        var path = _root.CreateSubdirectory(directory).FullName;
        await File.WriteAllTextAsync(Path.Combine(path, "Chart.yaml"),
            $"apiVersion: v2\nname: {name}\nversion: 1.2.3\n{dependencies}\n");
        return path;
    }

    private DependencyOperation Create(System.Action? onOpen = null)
    {
        HelmChartRepository Open(HelmRepositoryOptions? settings)
        {
            var repository = OpenRepository(settings);
            onOpen?.Invoke();
            return repository;
        }

        var contexts = new OperationContextFactory(_options);
        return new DependencyOperation(contexts, new ChartResolver(contexts, Open), Open);
    }

    private HelmChartRepository OpenRepository(HelmRepositoryOptions? settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings.Add(settings);
        var handler = new LocalOnlyHandler();
        _handlers.Add(handler);
        return new HelmChartRepository(new HelmRepositoryOptions
        {
            ArchiveLimits = settings.ArchiveLimits,
            RepositoryConfigPath = settings.RepositoryConfigPath,
            CacheDirectory = settings.CacheDirectory ?? _root.FullName,
            ConfigDirectory = _root.FullName
        }, handler);
    }

    private sealed class Options : IHelmOptionsProvider
    {
        public int Reads { get; private set; }
        public HelmChartArchiveLimits Limits { get; } = new();

        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        {
            Reads++;
            return ValueTask.FromResult(new HelmExecutionOptions { ArchiveLimits = Limits });
        }
    }

    private sealed class LocalOnlyHandler : HttpMessageHandler
    {
        public int DisposeCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Unexpected network request.");

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeCount++;
            base.Dispose(disposing);
        }
    }
}
