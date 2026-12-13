using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.Registry;
using HelmSharp.Repo;

namespace HelmSharp.Tests;

public sealed class HelmDistributionOperationsTests : IDisposable
{
    private const string Marker = "SYNTHETIC_DISTRIBUTION_MARKER";
    private const string FileDependency = """
        dependencies:
          - name: lib
            version: 1.x
            repository: file://../lib
        """;
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("helmsharp-distribution-");
    private readonly Options _options = new();
    private int _repositories;
    private int _registries;

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task Package_ReportsWrittenIdentityAndPreservesSourceAndCommandText()
    {
        var chart = await Chart("chart");
        var source = Path.Combine(chart, "Chart.yaml");
        var original = await File.ReadAllTextAsync(source);
        var result = await Operations().PackageResultAsync(chart, _root.FullName, "2.1.0", "new");
        var package = Success(result);
        Assert.Equal("chart", package.Name);
        Assert.Equal("2.1.0", package.Version);
        Assert.Equal(Path.Combine(_root.FullName, "chart-2.1.0.tgz"), package.ArchivePath);
        Assert.True(File.Exists(package.ArchivePath));
        Assert.Equal(original, await File.ReadAllTextAsync(source));
        Assert.Equal(0, _options.Reads);
        var command = await new HelmClient(_options).PackageAsync(chart, _root.FullName, "2.1.0", "new");
        Assert.Equal($"Successfully packaged chart and saved it to: {package.ArchivePath}", command.StandardOutput);
    }

    [Fact]
    public async Task UnsupportedRequests_DoNotOpenClientsOrCreateOutputs()
    {
        var chart = await Chart("demo");
        var operations = Operations();
        var package = await operations.PackageResultAsync(new HelmPackageRequest
        {
            ChartPath = chart, Destination = _root.FullName, SkipSchemaValidation = true, DependencyUpdate = true
        });
        Assert.Equal("SkipSchemaValidation", Error(package, "validation.unsupported").Field);
        Error(await operations.PullResultAsync("ftp://charts.test/" + Marker), "validation.unsupported");
        Error(await operations.PushResultAsync(chart, "https://registry.test/" + Marker), "validation.unsupported");
        Error(await operations.PushResultAsync(Marker, "oci://registry.test/team"), "operation.io");
        Error(await operations.PackageResultAsync("", _root.FullName), "validation.invalid_option");
        Assert.Empty(_root.GetFiles("*.tgz"));
        Assert.Equal((0, 0, 0), (_options.Reads, _registries, _repositories));
    }

    [Fact]
    public async Task Package_FailedResolutionCannotProduceASuccessfulPackage()
    {
        var chart = await Chart("parent", FileDependency);
        var result = await Operations().PackageResultAsync(new HelmPackageRequest
        {
            ChartPath = chart, DependencyUpdate = true, Destination = _root.FullName
        });
        Error(result, "operation.io");
        Assert.Empty(_root.GetFiles("*.tgz"));
        Assert.False(File.Exists(Path.Combine(chart, "Chart.lock")));
        Assert.Empty(Directory.GetDirectories(chart, ".helmsharp-dependency-*"));
    }

    [Fact]
    public async Task Pull_SelectionComesFromIndexNotArchiveFilenameOrQuery()
    {
        var bytes = await File.ReadAllBytesAsync(TestFixtures.ChartPath("builtins-1.2.3.tgz"));
        var handler = new Handler((request, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = request.RequestUri!.AbsolutePath switch
            {
                "/charts/index.yaml" => new StringContent("""
                    apiVersion: v1
                    entries:
                      builtins:
                      - name: builtins
                        version: 1.2.3
                        urls: ['chosen.tgz?label=SYNTHETIC_DISTRIBUTION_MARKER']
                    """),
                "/charts/chosen.tgz" => new ByteArrayContent(bytes),
                _ => throw new ApplicationException()
            }
        });
        var result = await Operations(handler).PullResultAsync(new HelmPullRequest
        {
            ChartReference = "https://charts.test/charts/builtins", Version = "1.x",
            Destination = _root.FullName, Untar = true
        });
        var value = Success(result);
        Assert.Equal("builtins:1.2.3", value.ResolvedReference);
        Assert.True(File.Exists(Path.Combine(value.Path, "Chart.yaml")));
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
        Assert.Equal(1, handler.Disposed);
        var local = Success(await Operations().PullResultAsync(value.Path));
        Assert.Equal(value.Path, local.Path);
        Assert.Null(local.ResolvedReference);
    }

    [Fact]
    public async Task Pull_OciSelectorIsTheOneUsedToReadTheManifest()
    {
        var chart = await File.ReadAllBytesAsync(TestFixtures.ChartPath("builtins-1.2.3.tgz"));
        var config = JsonSerializer.SerializeToUtf8Bytes(new { name = "builtins", version = "1.2.3" });
        var manifest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 2,
            mediaType = OciChartContentValidator.ManifestType,
            config = new { mediaType = OciChartContentValidator.ConfigType, digest = Digest(config), size = config.Length },
            layers = new[] { new { mediaType = OciChartContentValidator.ChartType, digest = Digest(chart), size = chart.Length } }
        });
        var handler = new Handler((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/v2/team/builtins/manifests/1.2.3")
            {
                var content = new ByteArrayContent(manifest);
                content.Headers.ContentType = new(OciChartContentValidator.ManifestType);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            }
            Assert.Contains(path, new[] { "/v2/team/builtins/blobs/" + Digest(chart), "/v2/team/builtins/blobs/" + Digest(config) });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(path.EndsWith(Digest(chart), StringComparison.Ordinal) ? chart : config)
            };
        });
        var result = await Operations(handler).PullResultAsync("oci://registry.test/team/builtins", "1.2.3", _root.FullName);
        var download = Success(result);
        Assert.Equal("oci://registry.test/team/builtins:1.2.3", download.ResolvedReference);
        Assert.Equal(chart, await File.ReadAllBytesAsync(download.Path));
        Assert.Equal(1, handler.Disposed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Push_RequiresManifestAcknowledgementAndReportsItsDigest(bool acknowledged)
    {
        var source = await Chart("demo");
        Task<byte[]>? manifest = null;
        var handler = new Handler((request, _) =>
        {
            if (request.Method == HttpMethod.Head)
                return new HttpResponseMessage(HttpStatusCode.OK);
            Assert.Equal(HttpMethod.Put, request.Method);
            Assert.Equal("/v2/team/demo/manifests/1.2.3", request.RequestUri!.AbsolutePath);
            manifest = request.Content!.ReadAsByteArrayAsync();
            return new HttpResponseMessage(acknowledged ? HttpStatusCode.Created : HttpStatusCode.UnsupportedMediaType)
            {
                Content = new StringContent(Marker)
            };
        });
        var result = await Operations(handler).PushResultAsync(source, "oci://registry.test/team");
        Assert.NotNull(manifest);
        Assert.Equal(1, handler.Disposed);
        Assert.Empty(_root.GetFiles("*.tgz"));
        if (!acknowledged)
        {
            Assert.Equal(415, Error(result, "registry.unavailable").HttpStatus);
            return;
        }
        var value = Success(result);
        Assert.Equal("oci://registry.test/team/demo:1.2.3", value.Reference);
        Assert.Equal(Digest(await manifest), value.Digest);
        Assert.Equal("oci://registry.test/team/demo@" + value.Digest, value.ResolvedReference);
    }

    [Fact]
    public async Task InconsistentManifestAcknowledgement_IsNotAPublication()
    {
        var handler = new Handler((request, _) =>
        {
            if (request.Method == HttpMethod.Head)
                return new HttpResponseMessage(HttpStatusCode.OK);
            var response = new HttpResponseMessage(HttpStatusCode.Created);
            response.Headers.TryAddWithoutValidation("Docker-Content-Digest", Digest([1]));
            return response;
        });
        var result = await Operations(handler).PushResultAsync(await Chart("demo"), "oci://registry.test/team");
        Error(result, "registry.unavailable");
        Assert.Equal(1, handler.Disposed);
    }

    [Fact]
    public async Task UnsupportedDependency_DoesNotWriteALockOrReportACommit()
    {
        var parent = await Chart("parent", """
            dependencies:
              - name: lib
                version: 1.x
                repository: unsupported://charts.test/SYNTHETIC_DISTRIBUTION_MARKER
            """);
        var result = await Operations().DependencyUpdateResultAsync(parent);
        Error(result, "validation.unsupported");
        Assert.Single(Directory.GetFileSystemEntries(parent));
    }

    [Fact]
    public async Task DependencyCancellationInFlight_CleansStagingAndDoesNotReturnAReceipt()
    {
        using var caller = new CancellationTokenSource();
        var parent = await Chart("parent", """
            dependencies:
              - name: lib
                version: 1.x
                repository: https://charts.test/catalog
            """);
        var handler = new Handler((_, _) =>
        {
            caller.Cancel();
            throw new HttpRequestException(Marker);
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Operations(handler)
            .DependencyUpdateResultAsync(parent, caller.Token));
        Assert.Single(Directory.GetFileSystemEntries(parent));
        Assert.Equal(1, handler.Disposed);
    }

    [Fact]
    public async Task TransportFailure_ReturnsNoReceiptOrResponseText()
    {
        var handler = new Handler((_, _) => throw new HttpRequestException(Marker));
        var result = await Operations(handler).PushResultAsync(await Chart("demo"), "oci://registry.test/team");
        Error(result, "registry.unavailable");
        Assert.Equal(1, handler.Disposed);
    }

    [Fact]
    public async Task DependencyOperations_EmptyIsSuccessfulWithWarningAndNoCommit()
    {
        var chart = await Chart("empty");
        var operations = Operations();
        var list = await operations.DependencyListResultAsync(chart);
        var build = await operations.DependencyBuildResultAsync(chart);
        var update = await operations.DependencyUpdateResultAsync(chart);
        Assert.Empty(Success(list));
        Assert.False(Success(build).Committed);
        Assert.False(Success(update).LockWritten);
        Assert.Null(update.Value!.LockDigest);
        foreach (var diagnostics in new[] { list.Diagnostics, build.Diagnostics, update.Diagnostics })
            Assert.Equal("dependency.none", Assert.Single(diagnostics).Code);
        Assert.Single(Directory.GetFileSystemEntries(chart));
        Assert.Equal(0, _repositories);
    }

    [Fact]
    public async Task List_DistinguishesStatusAndOptionalWarningWithoutCopyingRepositoryQuery()
    {
        var source = await Chart("parent", """
            dependencies:
              - name: lib
                version: 1.x
                repository: https://charts.test/repo?label=SYNTHETIC_DISTRIBUTION_MARKER
            """);
        var result = await Operations().DependencyListResultAsync(source);
        var row = Assert.Single(Success(result));
        Assert.Equal(("lib", "1.x", "https://charts.test/repo", "missing"),
            (row.Name, row.Version, row.Repository, row.Status));
        Assert.Equal("dependency.attention", Assert.Single(result.Diagnostics).Code);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
        var quiet = await Operations().DependencyListResultAsync(
            new HelmDependencyListRequest { ChartPath = source, IncludeDiagnostics = false });
        Assert.Equal("missing", Assert.Single(Success(quiet)).Status);
        Assert.Empty(quiet.Diagnostics);
        Assert.Equal(0, _repositories);
    }

    [Fact]
    public async Task UpdateAndBuild_UseObservedVersionAndCommittedPathsWithoutRewritingTheLock()
    {
        var parent = await Chart("parent", FileDependency);
        await Chart("lib");
        var operations = Operations();
        var update = Success(await operations.DependencyUpdateResultAsync(new HelmDependencyUpdateRequest { ChartPath = parent }));
        Assert.True(update.LockWritten);
        Assert.Equal("1.2.3", Assert.Single(update.Dependencies).Version);
        Assert.Equal("file://../lib", Assert.Single(update.Dependencies).Repository);
        var archive = Assert.Single(update.Archives);
        var target = Path.Combine(parent, "charts", "lib-1.2.3.tgz");
        Assert.Equal(target, archive.Path);
        Assert.Equal(HelmDependencyArchiveChange.Written, archive.Change);
        Assert.True(File.Exists(target));
        var lockPath = Path.Combine(parent, "Chart.lock");
        var original = await File.ReadAllTextAsync(lockPath);
        Assert.Contains(update.LockDigest!, original);
        var again = Success(await operations.DependencyUpdateResultAsync(parent));
        Assert.False(again.LockWritten);
        Assert.Equal(update.LockDigest, again.LockDigest);
        File.Delete(target);
        var build = Success(await operations.DependencyBuildResultAsync(new HelmDependencyBuildRequest { ChartPath = parent }));
        Assert.True(build.Committed);
        Assert.Equal(update.LockDigest, build.LockDigest);
        Assert.Equal(target, Assert.Single(build.Archives).Path);
        Assert.True(File.Exists(target));
        Assert.Equal(original, await File.ReadAllTextAsync(lockPath));
        Assert.Equal("ok", Assert.Single(Success(await operations.DependencyListResultAsync(parent))).Status);
        Assert.Empty(Directory.GetDirectories(parent, ".helmsharp-dependency-*"));
    }

    [Fact]
    public async Task VendoredDependency_ReportsActualVersionSeparatelyFromLockedConstraint()
    {
        var source = await Chart("parent", """
            dependencies:
              - name: lib
                version: 1.x
            """);
        await Chart("parent/charts/lib");
        var operations = Operations();
        var update = Success(await operations.DependencyUpdateResultAsync(source));
        var build = Success(await operations.DependencyBuildResultAsync(source));
        Assert.Empty(update.Archives);
        Assert.Empty(build.Archives);
        foreach (var entry in new[] { Assert.Single(update.Dependencies), Assert.Single(build.Dependencies) })
        {
            Assert.Equal("1.x", entry.LockedVersion);
            Assert.Equal("1.2.3", entry.Version);
            Assert.Null(entry.Repository);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("digest: SYNTHETIC_DISTRIBUTION_MARKER")]
    [InlineData("digest: stale\ndependencies:\n- name: lib\n  version: 1.2.3\n  repository: file://../lib\n")]
    public async Task InvalidLock_DoesNotStageOrOpenARepository(string? contents)
    {
        var parent = await Chart("parent", FileDependency);
        if (contents is not null)
            await File.WriteAllTextAsync(Path.Combine(parent, "Chart.lock"), contents);
        var result = await Operations().DependencyBuildResultAsync(parent);
        Error(result, "dependency.invalid_lock");
        Assert.Empty(Directory.GetDirectories(parent));
        Assert.Equal(0, _repositories);
    }

    [Fact]
    public async Task Cancellation_WinsBeforeValidationAndAfterTransportStarts()
    {
        var canceled = new CancellationToken(true);
        var operations = Operations();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operations.PushResultAsync("", "", canceled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operations.DependencyBuildResultAsync("", canceled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operations.PackageResultAsync("", cancellationToken: canceled));
        Assert.Equal(0, _options.Reads);
        using var caller = new CancellationTokenSource();
        var handler = new Handler((_, _) =>
        {
            caller.Cancel();
            throw new HttpRequestException(Marker);
        });
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Operations(handler).PullResultAsync(
            "https://charts.test/demo.tgz", destination: _root.FullName, cancellationToken: caller.Token));
        Assert.Equal(caller.Token, error.CancellationToken);
        Assert.Empty(_root.GetFiles("*.tgz"));
        Assert.Equal(1, handler.Disposed);
    }

    [Fact]
    public async Task OptionsFaultsPropagateWithoutACommandFallback()
    {
        _options.Fail = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Operations().DependencyListResultAsync("demo"));
        Assert.Equal(0, _repositories);
    }

    private async Task<string> Chart(string path, string dependencies = "")
    {
        var chart = _root.CreateSubdirectory(path);
        await File.WriteAllTextAsync(Path.Combine(chart.FullName, "Chart.yaml"),
            $"apiVersion: v2\nname: {chart.Name}\nversion: 1.2.3\n{dependencies}\n");
        return chart.FullName;
    }

    private HelmDistributionOperations Operations(Handler? handler = null) => new(_options, _ =>
    {
        _repositories++;
        return new HelmChartRepository(new HelmRepositoryOptions
        {
            CacheDirectory = _root.FullName, ConfigDirectory = _root.FullName,
            RegistryCredentialProvider = new InMemoryRegistryCredentialStore()
        }, handler ?? new Handler((_, _) => throw new ApplicationException("Unexpected request.")));
    }, _ =>
    {
        _registries++;
        return new OciRegistryClient(handler ?? throw new ApplicationException("Unexpected registry."),
            credentialProvider: new InMemoryRegistryCredentialStore(), disposeHandler: true);
    });

    private static string Digest(byte[] bytes) => "sha256:" + Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static T Success<T>(HelmOperationResult<T> result) where T : class
    {
        Assert.True(result.Succeeded, string.Join(", ", result.Diagnostics.Select(d => d.Code)));
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        return Assert.IsAssignableFrom<T>(result.Value);
    }

    private static HelmDiagnostic Error<T>(HelmOperationResult<T> result, string code) where T : class
    {
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Equal(HelmClusterMutation.None, result.ClusterMutation);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(result));
        var error = Assert.Single(result.Diagnostics, d => d.Severity == HelmDiagnosticSeverity.Error);
        Assert.Equal(code, error.Code);
        return error;
    }

    private sealed class Options : IHelmOptionsProvider
    {
        internal int Reads;
        internal bool Fail;
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        {
            Reads++;
            if (Fail) throw new InvalidOperationException();
            return ValueTask.FromResult(new HelmExecutionOptions());
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> reply) : HttpMessageHandler
    {
        internal int Disposed;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Null(request.Headers.Authorization);
            return Task.FromResult(reply(request, cancellationToken));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Disposed++;
            base.Dispose(disposing);
        }
    }
}
