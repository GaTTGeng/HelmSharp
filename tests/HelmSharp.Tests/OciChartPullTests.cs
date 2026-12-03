using System.Collections.Concurrent;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HelmSharp.Action;
using HelmSharp.Chart;
using HelmSharp.Registry;
using HelmSharp.Repo;

namespace HelmSharp.Tests;

/// <summary>
/// End-to-end and regression tests for validated OCI chart pull wiring across
/// <see cref="OciRegistryClient"/>, <see cref="HelmChartRepository"/>, <see cref="HelmClient"/>,
/// and <see cref="HelmChartLoader"/>.
/// </summary>
public sealed class OciChartPullTests : IDisposable
{
    private static readonly string FixtureChartPath =
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Charts", "builtins-1.2.3.tgz");

    private readonly string _tempDir;

    public OciChartPullTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"helmsharp-oci-pull-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            try { Directory.Delete(_tempDir, recursive: true); }
            catch { /* Best-effort cleanup. */ }
        }
    }

    [Fact]
    public async Task OciRegistryClient_PullByTagAndDigest_ProduceValidatedArchivesAcceptedByChartLoader()
    {
        await using var registry = LocalOciRegistryServer.Start();
        var chartBytes = await File.ReadAllBytesAsync(FixtureChartPath);
        var configBytes = "{\"name\":\"builtins\",\"version\":\"1.2.3\",\"apiVersion\":\"v2\"}"u8.ToArray();
        var provenanceBytes = "-----BEGIN PGP SIGNED MESSAGE-----\nfixture\n-----END PGP SIGNATURE-----\n"u8.ToArray();
        var manifestDigest = registry.PublishChart("team/builtins", "1.2.3", chartBytes, configBytes, provenanceBytes);

        var tagDir = Path.Combine(_tempDir, "client-tag");
        var digestDir = Path.Combine(_tempDir, "client-digest");
        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };

        using (var tagClient = new OciRegistryClient(transportOptions, downloadDirectory: tagDir))
        {
            var pulledPath = await tagClient.PullAsync($"oci://{registry.Authority}/team/builtins:1.2.3");
            Assert.Equal(Path.Combine(tagDir, "builtins-1.2.3.tgz"), pulledPath);
            Assert.True(File.Exists(pulledPath));
            Assert.True(File.Exists(pulledPath + ".prov"));
            Assert.Empty(Directory.GetFiles(tagDir, "*.tmp-*"));

            var chart = await HelmChartLoader.LoadAsync(pulledPath, CancellationToken.None);
            Assert.Equal("builtins", chart.Name);
            Assert.Equal("1.2.3", chart.Version);
            Assert.NotEmpty(chart.Templates);
        }

        using (var digestClient = new OciRegistryClient(transportOptions, downloadDirectory: digestDir))
        {
            var pulledPath = await digestClient.PullAsync($"oci://{registry.Authority}/team/builtins@{manifestDigest}");
            Assert.Equal(Path.Combine(digestDir, "builtins-1.2.3.tgz"), pulledPath);
            Assert.True(File.Exists(pulledPath));
            Assert.True(File.Exists(pulledPath + ".prov"));
            Assert.Empty(Directory.GetFiles(digestDir, "*.tmp-*"));

            var chart = await HelmChartLoader.LoadAsync(pulledPath, CancellationToken.None);
            Assert.Equal("builtins", chart.Name);
            Assert.Equal("1.2.3", chart.Version);
        }
    }

    [Fact]
    public async Task HelmChartRepository_PullChartAsync_SupportsTagDigestVersionBuildMetadataAndUntar()
    {
        await using var registry = LocalOciRegistryServer.Start();
        var chartBytes = await File.ReadAllBytesAsync(FixtureChartPath);
        var configBytes = "{\"name\":\"builtins\",\"version\":\"1.2.3+build.7\",\"apiVersion\":\"v2\"}"u8.ToArray();
        var manifestDigest = registry.PublishChart("team/builtins", "1.2.3_build.7", chartBytes, configBytes);

        using var repository = new HelmChartRepository(new HelmRepositoryOptions
        {
            CacheDirectory = Path.Combine(_tempDir, "repo-cache"),
            ConfigDirectory = Path.Combine(_tempDir, "repo-config"),
            OciTransportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false }
        });

        // PullChartAsync(string, version) extracts into the cache directory.
        var cachedPath = await repository.PullChartAsync($"oci://{registry.Authority}/team/builtins", "1.2.3+build.7");
        Assert.True(Directory.Exists(cachedPath));
        var cachedChart = await HelmChartLoader.LoadAsync(cachedPath, CancellationToken.None);
        Assert.Equal("builtins", cachedChart.Name);
        Assert.Equal("1.2.3", cachedChart.Version);

        // PullChartAsync(HelmPullRequest) with Untar = false writes .tgz to destination.
        var archiveDest = Path.Combine(_tempDir, "archive-dest");
        var archivePath = await repository.PullChartAsync(new HelmPullRequest
        {
            ChartReference = $"oci://{registry.Authority}/team/builtins@{manifestDigest}",
            Destination = archiveDest,
            Untar = false
        });
        Assert.Equal(Path.Combine(archiveDest, "builtins-1.2.3+build.7.tgz"), archivePath);
        Assert.True(File.Exists(archivePath));
        Assert.Empty(Directory.GetFiles(archiveDest, "*.tmp-*"));
        var loadedArchive = await HelmChartLoader.LoadAsync(archivePath, CancellationToken.None);
        Assert.Equal("builtins", loadedArchive.Name);

        // PullChartAsync(HelmPullRequest) with Untar = true extracts to UntarDirectory and writes .tgz.
        var untarArchiveDest = Path.Combine(_tempDir, "untar-archive-dest");
        var untarDir = Path.Combine(_tempDir, "untar-dir");
        var extractedPath = await repository.PullChartAsync(new HelmPullRequest
        {
            ChartReference = $"oci://{registry.Authority}/team/builtins:1.2.3_build.7",
            Destination = untarArchiveDest,
            Untar = true,
            UntarDirectory = untarDir
        });
        Assert.Equal(Path.Combine(untarDir, "builtins"), extractedPath);
        Assert.True(Directory.Exists(extractedPath));
        Assert.True(File.Exists(Path.Combine(untarArchiveDest, "builtins-1.2.3+build.7.tgz")));
        var loadedExtracted = await HelmChartLoader.LoadAsync(extractedPath, CancellationToken.None);
        Assert.Equal("builtins", loadedExtracted.Name);
    }

    [Fact]
    public async Task HelmClient_RegistryLoginPullAndTemplate_WorkEndToEndWithBearerAuth()
    {
        await using var registry = LocalOciRegistryServer.Start(
            authMode: LocalOciAuthMode.Bearer,
            expectedUsername: "oci-user",
            expectedPassword: "oci-secret-value");
        var chartBytes = await File.ReadAllBytesAsync(FixtureChartPath);
        var configBytes = "{\"name\":\"builtins\",\"version\":\"1.2.3\",\"apiVersion\":\"v2\"}"u8.ToArray();
        registry.PublishChart("org/builtins", "1.2.3", chartBytes, configBytes);

        var credentialStore = new InMemoryRegistryCredentialStore();
        var options = new HelmExecutionOptions
        {
            RegistryCredentialStore = credentialStore,
            RegistryConfigPath = Path.Combine(_tempDir, "registry-config.json"),
            OciRegistryTransportOptions = new OciRegistryTransportOptions
            {
                AllowPlainHttp = true,
                UseProxy = false
            }
        };
        var client = new HelmClient(new StaticOptionsProvider(options));

        // Before login, authenticated registry rejects pull with Unauthorized.
        var unauthorizedDest = Path.Combine(_tempDir, "unauth-dest");
        var authEx = await Assert.ThrowsAsync<OciRegistryException>(() => client.PullAsync(
            new HelmPullRequest
            {
                ChartReference = $"oci://{registry.Authority}/org/builtins:1.2.3",
                Destination = unauthorizedDest
            }));
        Assert.Equal(OciRegistryErrorKind.Unauthorized, authEx.Kind);
        Assert.False(Directory.Exists(unauthorizedDest));

        // Login via HelmClient.RegistryLoginAsync and pull + template.
        var login = await client.RegistryLoginAsync(registry.Authority, "oci-user", "oci-secret-value");
        Assert.True(login.Succeeded, login.StandardError);

        var dest = Path.Combine(_tempDir, "auth-dest");
        var pullResult = await client.PullAsync($"oci://{registry.Authority}/org/builtins:1.2.3", destination: dest);
        Assert.True(pullResult.Succeeded, pullResult.StandardError);
        var expectedArchive = Path.Combine(dest, "builtins-1.2.3.tgz");
        Assert.True(File.Exists(expectedArchive));

        var loaded = await HelmChartLoader.LoadAsync(expectedArchive, CancellationToken.None);
        Assert.Equal("builtins", loaded.Name);

        var templateResult = await client.TemplateAsync(new HelmTemplateRequest
        {
            ReleaseName = "demo",
            Chart = $"oci://{registry.Authority}/org/builtins:1.2.3",
            Namespace = "default"
        });
        Assert.True(templateResult.Succeeded, templateResult.StandardError);
        Assert.Contains("kind: ConfigMap", templateResult.StandardOutput, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HelmChartRepository_PullFromOci_UsesExplicitRequestCredentialsWithBasicAuth()
    {
        await using var registry = LocalOciRegistryServer.Start(
            authMode: LocalOciAuthMode.Basic,
            expectedUsername: "basic-user",
            expectedPassword: "basic-password");
        var chartBytes = await File.ReadAllBytesAsync(FixtureChartPath);
        var configBytes = "{\"name\":\"builtins\",\"version\":\"1.2.3\"}"u8.ToArray();
        registry.PublishChart("team/builtins", "1.2.3", chartBytes, configBytes);

        using var repository = new HelmChartRepository(new HelmRepositoryOptions
        {
            CacheDirectory = Path.Combine(_tempDir, "basic-cache"),
            ConfigDirectory = Path.Combine(_tempDir, "basic-config"),
            OciTransportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false }
        });

        var dest = Path.Combine(_tempDir, "basic-dest");
        var path = await repository.PullChartAsync(new HelmPullRequest
        {
            ChartReference = $"oci://{registry.Authority}/team/builtins:1.2.3",
            Destination = dest,
            Username = "basic-user",
            Password = "basic-password"
        });
        Assert.True(File.Exists(path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PullChartAsync_ZipSlipArchive_IsRejectedWithoutWritingInsideOrOutsideDestination(bool untar)
    {
        await using var registry = LocalOciRegistryServer.Start();
        var escapeMarker = Path.Combine(_tempDir, "escaped.txt");
        var maliciousArchive = CreateTarGzip(
            ("evil/Chart.yaml", "apiVersion: v2\nname: evil\nversion: 1.0.0\n"u8.ToArray()),
            ("../escaped.txt", "pwned"u8.ToArray()));
        var configBytes = "{\"name\":\"evil\",\"version\":\"1.0.0\"}"u8.ToArray();
        registry.PublishChart("team/evil", "1.0.0", maliciousArchive, configBytes);

        using var repository = new HelmChartRepository(new HelmRepositoryOptions
        {
            CacheDirectory = Path.Combine(_tempDir, "zipslip-cache"),
            ConfigDirectory = Path.Combine(_tempDir, "zipslip-config"),
            OciTransportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false }
        });

        var dest = Path.Combine(_tempDir, $"zipslip-dest-{untar}");
        var untarDir = Path.Combine(_tempDir, $"zipslip-untar-{untar}");

        await Assert.ThrowsAsync<InvalidDataException>(() => repository.PullChartAsync(new HelmPullRequest
        {
            ChartReference = $"oci://{registry.Authority}/team/evil:1.0.0",
            Destination = dest,
            Untar = untar,
            UntarDirectory = untar ? untarDir : null
        }));

        Assert.False(File.Exists(escapeMarker));
        Assert.False(Directory.Exists(dest));
        Assert.False(Directory.Exists(untarDir));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PullChartAsync_DecompressionBomb_IsRejectedByArchiveLimitsWithoutWritingOutput(bool untar)
    {
        await using var registry = LocalOciRegistryServer.Start();
        // Highly compressible zero-filled payload triggers decompression ratio / extracted-size limits.
        var bombPayload = new byte[4 * 1024 * 1024];
        var bombArchive = CreateTarGzip(
            ("bomb/Chart.yaml", "apiVersion: v2\nname: bomb\nversion: 1.0.0\n"u8.ToArray()),
            ("bomb/templates/big.yaml", bombPayload));
        var configBytes = "{\"name\":\"bomb\",\"version\":\"1.0.0\"}"u8.ToArray();
        registry.PublishChart("team/bomb", "1.0.0", bombArchive, configBytes);

        var strictLimits = new HelmChartArchiveLimits
        {
            MaxTotalExtractedBytes = 512 * 1024,
            MaxEntryBytes = 512 * 1024
        };
        using var repository = new HelmChartRepository(new HelmRepositoryOptions
        {
            CacheDirectory = Path.Combine(_tempDir, "bomb-cache"),
            ConfigDirectory = Path.Combine(_tempDir, "bomb-config"),
            ArchiveLimits = strictLimits,
            OciTransportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false }
        });

        var dest = Path.Combine(_tempDir, $"bomb-dest-{untar}");
        var untarDir = Path.Combine(_tempDir, $"bomb-untar-{untar}");

        await Assert.ThrowsAsync<ChartArchiveLimitExceededException>(() => repository.PullChartAsync(new HelmPullRequest
        {
            ChartReference = $"oci://{registry.Authority}/team/bomb:1.0.0",
            Destination = dest,
            Untar = untar,
            UntarDirectory = untar ? untarDir : null
        }));

        Assert.False(Directory.Exists(dest));
        Assert.False(Directory.Exists(untarDir));
    }

    [Fact]
    public async Task PullChartAsync_OversizedCompressedLayer_IsRejectedBeforeDownloadingChartBlob()
    {
        await using var registry = LocalOciRegistryServer.Start();
        var randomPayload = new byte[128 * 1024];
        new Random(42).NextBytes(randomPayload);
        var archive = CreateTarGzip(
            ("large/Chart.yaml", "apiVersion: v2\nname: large\nversion: 1.0.0\n"u8.ToArray()),
            ("large/data.bin", randomPayload));
        var configBytes = "{\"name\":\"large\",\"version\":\"1.0.0\"}"u8.ToArray();
        registry.PublishChart("team/large", "1.0.0", archive, configBytes);

        var strictLimits = new HelmChartArchiveLimits { MaxCompressedBytes = 32 * 1024 };
        using var repository = new HelmChartRepository(new HelmRepositoryOptions
        {
            CacheDirectory = Path.Combine(_tempDir, "oversized-cache"),
            ConfigDirectory = Path.Combine(_tempDir, "oversized-config"),
            ArchiveLimits = strictLimits,
            OciTransportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false }
        });

        var dest = Path.Combine(_tempDir, "oversized-dest");
        var ex = await Assert.ThrowsAsync<ChartArchiveLimitExceededException>(() => repository.PullChartAsync(new HelmPullRequest
        {
            ChartReference = $"oci://{registry.Authority}/team/large:1.0.0",
            Destination = dest
        }));

        Assert.Equal(ChartArchiveLimitKind.CompressedBytes, ex.Limit);
        Assert.False(Directory.Exists(dest));
        // Only manifest and config blob were requested; the oversized chart layer blob was never fetched.
        Assert.DoesNotContain(registry.RequestedPaths, path => path.Contains(Sha256Digest(archive), StringComparison.Ordinal));
    }

    [Fact]
    public async Task PullChartAsync_RaisedCompressedLimitAbove100MiB_ReachesChartBlobDownload()
    {
        const long declaredChartSize = 150L * 1024 * 1024;
        const string fakeChartDigest = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        var configBytes = "{\"name\":\"large\",\"version\":\"1.0.0\"}"u8.ToArray();
        var configDigest = Sha256Digest(configBytes);
        var manifestBytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 2,
            mediaType = OciChartContentValidator.ManifestType,
            config = new
            {
                mediaType = OciChartContentValidator.ConfigType,
                digest = configDigest,
                size = configBytes.Length
            },
            layers = new[]
            {
                new
                {
                    mediaType = OciChartContentValidator.ChartType,
                    digest = fakeChartDigest,
                    size = declaredChartSize
                }
            }
        });

        var requestedPaths = new List<string>();
        using var handler = new DelegateHttpMessageHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            requestedPaths.Add(path);
            if (path.EndsWith("/manifests/1.0.0", StringComparison.Ordinal))
            {
                var resp = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(manifestBytes) };
                resp.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(OciChartContentValidator.ManifestType);
                return resp;
            }
            if (path.EndsWith($"/blobs/{configDigest}", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(configBytes) };
            if (path.EndsWith($"/blobs/{fakeChartDigest}", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var raisedLimits = new HelmChartArchiveLimits { MaxCompressedBytes = 200L * 1024 * 1024 };
        using var repository = new HelmChartRepository(
            new HelmRepositoryOptions
            {
                CacheDirectory = Path.Combine(_tempDir, "raised-cache"),
                ConfigDirectory = Path.Combine(_tempDir, "raised-config"),
                ArchiveLimits = raisedLimits
            },
            handler);

        var ex = await Assert.ThrowsAsync<OciRegistryException>(() => repository.PullChartAsync(new HelmPullRequest
        {
            ChartReference = "oci://registry.example/team/large:1.0.0",
            Destination = Path.Combine(_tempDir, "raised-dest")
        }));

        // Manifest (150 MiB) passed validation and the raised budget allowed proceeding to the chart blob request.
        Assert.Equal(OciRegistryErrorKind.NotFound, ex.Kind);
        Assert.Contains(requestedPaths, path => path.EndsWith($"/blobs/{fakeChartDigest}", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("../../evil", "1.0.0")]
    [InlineData("chart", "../1.0.0")]
    [InlineData("a/b", "1.0.0")]
    [InlineData("chart", "1.0.0\\evil")]
    public async Task PullAsync_HostileConfigMetadataFilename_IsRejectedWithoutEscapingDestination(string name, string version)
    {
        await using var registry = LocalOciRegistryServer.Start();
        var chartBytes = await File.ReadAllBytesAsync(FixtureChartPath);
        var configBytes = JsonSerializer.SerializeToUtf8Bytes(new { name, version });
        registry.PublishChart("team/hostile", "1.0.0", chartBytes, configBytes);

        var dest = Path.Combine(_tempDir, $"hostile-{Guid.NewGuid():N}");
        using var client = new OciRegistryClient(
            new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false },
            downloadDirectory: dest);

        await Assert.ThrowsAsync<InvalidDataException>(() => client.PullAsync($"oci://{registry.Authority}/team/hostile:1.0.0"));

        Assert.False(Directory.Exists(dest));
        Assert.DoesNotContain(registry.RequestedPaths, path => path.Contains(Sha256Digest(chartBytes), StringComparison.Ordinal));
    }

    [Fact]
    public async Task PullAsync_DigestMismatchAndInvalidManifest_LeaveNoOutput()
    {
        await using var registry = LocalOciRegistryServer.Start();
        var chartBytes = await File.ReadAllBytesAsync(FixtureChartPath);
        var configBytes = "{\"name\":\"builtins\",\"version\":\"1.2.3\"}"u8.ToArray();
        var realDigest = registry.PublishChart("team/builtins", "1.2.3", chartBytes, configBytes);

        // Tamper the chart blob stored under its original digest.
        var chartDigest = Sha256Digest(chartBytes);
        var tampered = chartBytes.ToArray();
        tampered[^1] ^= 0xFF;
        registry.OverwriteBlob(chartDigest, tampered);

        var dest = Path.Combine(_tempDir, "tampered-dest");
        using var client = new OciRegistryClient(
            new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false },
            downloadDirectory: dest);

        await Assert.ThrowsAsync<InvalidDataException>(() => client.PullAsync($"oci://{registry.Authority}/team/builtins:1.2.3"));
        Assert.False(Directory.Exists(dest));

        // Request a valid manifest under a mismatched digest reference.
        var wrongDigest = "sha256:" + new string('0', 64);
        registry.AliasManifest("team/builtins", wrongDigest, realDigest);
        await Assert.ThrowsAsync<InvalidDataException>(() => client.PullAsync($"oci://{registry.Authority}/team/builtins@{wrongDigest}"));
        Assert.False(Directory.Exists(dest));
    }

    [Fact]
    public async Task PullAsync_CancellationMidDownload_CleansPartialOutput()
    {
        await using var registry = LocalOciRegistryServer.Start();
        var chartBytes = await File.ReadAllBytesAsync(FixtureChartPath);
        var configBytes = "{\"name\":\"builtins\",\"version\":\"1.2.3\"}"u8.ToArray();
        registry.PublishChart("team/slow", "1.2.3", chartBytes, configBytes);

        var chartDigest = Sha256Digest(chartBytes);
        using var blobStarted = new ManualResetEventSlim(false);
        registry.OnBlobRequest = async (digest, ct) =>
        {
            if (digest == chartDigest)
            {
                blobStarted.Set();
                await Task.Delay(TimeSpan.FromSeconds(10), ct);
            }
        };

        var dest = Path.Combine(_tempDir, "cancel-dest");
        Directory.CreateDirectory(dest);
        using var client = new OciRegistryClient(
            new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false },
            downloadDirectory: dest);

        using var cts = new CancellationTokenSource();
        var pullTask = client.PullAsync($"oci://{registry.Authority}/team/slow:1.2.3", cts.Token);
        Assert.True(blobStarted.Wait(TimeSpan.FromSeconds(5)));
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pullTask);
        Assert.Empty(Directory.GetFileSystemEntries(dest));
    }

    [Fact]
    public async Task OciRegistryClient_UnsupportedOperations_ThrowNotSupportedException()
    {
        using var client = new OciRegistryClient(new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false });
        await Assert.ThrowsAsync<NotSupportedException>(() => client.ListTagsAsync("oci://example.com/team/chart"));
    }

    [Fact]
    public async Task PullAsync_StagingFailure_PreservesPreExistingArchiveAndExtractedFiles()
    {
        await using var registry = LocalOciRegistryServer.Start();
        var chartBytes = await File.ReadAllBytesAsync(FixtureChartPath);
        var configBytes = "{\"name\":\"builtins\",\"version\":\"1.2.3\"}"u8.ToArray();
        var provenanceBytes = "-----BEGIN PGP SIGNED MESSAGE-----\nfixture\n-----END PGP SIGNATURE-----\n"u8.ToArray();
        registry.PublishChart("team/builtins", "1.2.3", chartBytes, configBytes, provenanceBytes);

        // Pre-existing archive + provenance path blocked by an existing directory.
        var clientDest = Path.Combine(_tempDir, "preserve-client");
        Directory.CreateDirectory(clientDest);
        var existingArchivePath = Path.Combine(clientDest, "builtins-1.2.3.tgz");
        var originalContent = "original-valid-archive"u8.ToArray();
        await File.WriteAllBytesAsync(existingArchivePath, originalContent);
        Directory.CreateDirectory(existingArchivePath + ".prov");

        using var ociClient = new OciRegistryClient(
            new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false },
            downloadDirectory: clientDest);

        await Assert.ThrowsAsync<IOException>(() => ociClient.PullAsync($"oci://{registry.Authority}/team/builtins:1.2.3"));
        Assert.Equal(originalContent, await File.ReadAllBytesAsync(existingArchivePath));
        Assert.Empty(Directory.GetFiles(clientDest, "*.tmp-*"));
        Assert.Empty(Directory.GetFiles(clientDest, "*.bak-*"));

        // Same protection for HelmChartRepository.PullChartAsync with Untar = true when extract target is blocked by a file.
        var repoDest = Path.Combine(_tempDir, "preserve-repo");
        var untarRoot = Path.Combine(_tempDir, "preserve-untar");
        Directory.CreateDirectory(repoDest);
        Directory.CreateDirectory(untarRoot);
        var repoExistingArchive = Path.Combine(repoDest, "builtins-1.2.3.tgz");
        await File.WriteAllBytesAsync(repoExistingArchive, originalContent);
        var blockedExtractPath = Path.Combine(untarRoot, "builtins");
        await File.WriteAllTextAsync(blockedExtractPath, "blocking-file");

        using var repository = new HelmChartRepository(new HelmRepositoryOptions
        {
            CacheDirectory = Path.Combine(_tempDir, "preserve-cache"),
            ConfigDirectory = Path.Combine(_tempDir, "preserve-config"),
            OciTransportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false }
        });

        await Assert.ThrowsAsync<IOException>(() => repository.PullChartAsync(new HelmPullRequest
        {
            ChartReference = $"oci://{registry.Authority}/team/builtins:1.2.3",
            Destination = repoDest,
            Untar = true,
            UntarDirectory = untarRoot
        }));

        Assert.Equal(originalContent, await File.ReadAllBytesAsync(repoExistingArchive));
        Assert.True(File.Exists(blockedExtractPath));
        Assert.Empty(Directory.GetFiles(repoDest, "*.tmp-*"));
        Assert.Empty(Directory.GetFiles(repoDest, "*.bak-*"));
    }

    [Fact]
    public async Task DefaultRegistryCredentialProvider_ResolvesStoredCredentialsAndToleratesUnavailableOsStore()
    {
        var memoryBackend = new InMemorySecretBackend();
        var secureStore = new SecureRegistryCredentialStore(memoryBackend);
        await secureStore.SetAsync("registry.example:5000", new RegistryCredential("saved-user", "saved-pass"));

        var availableProvider = new DefaultRegistryCredentialProvider(secureStore);
        var resolved = await availableProvider.GetAsync("registry.example:5000");
        Assert.NotNull(resolved);
        Assert.Equal("saved-user", resolved.Username);
        Assert.Equal("saved-pass", resolved.Password);

        var unavailableStore = new SecureRegistryCredentialStore(new UnavailableRegistrySecretBackend());
        var unavailableProvider = new DefaultRegistryCredentialProvider(unavailableStore);
        Assert.Null(await unavailableProvider.GetAsync("registry.example:5000"));
    }

    [HelmCliFact]
    public async Task HelmCliPushedArtifact_InteroperatesWithOciRegistryClientAndHelmClientPullAndChartLoader()
    {
        await using var registry = LocalOciRegistryServer.Start();

        var pushResult = await HelmCliRunner.PushOciPlainHttpAsync(
            FixtureChartPath,
            $"oci://{registry.Authority}/team",
            CancellationToken.None);
        Assert.True(pushResult.ExitCode == 0, $"helm push failed: {pushResult.Stderr}\n{pushResult.Stdout}");

        var manifestDigest = registry.GetManifestDigest("team/builtins", "1.2.3");
        Assert.NotNull(manifestDigest);

        var clientDest = Path.Combine(_tempDir, "helm-interop-client");
        using var ociClient = new OciRegistryClient(
            new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false },
            downloadDirectory: clientDest);

        var pulledByTag = await ociClient.PullAsync($"oci://{registry.Authority}/team/builtins:1.2.3");
        Assert.True(File.Exists(pulledByTag));
        var chartFromTag = await HelmChartLoader.LoadAsync(pulledByTag, CancellationToken.None);
        Assert.Equal("builtins", chartFromTag.Name);
        Assert.Equal("1.2.3", chartFromTag.Version);

        var helmClientDest = Path.Combine(_tempDir, "helm-interop-digest");
        var helmClient = new HelmClient(new StaticOptionsProvider(new HelmExecutionOptions
        {
            OciRegistryTransportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false }
        }));
        var pullByDigestResult = await helmClient.PullAsync(new HelmPullRequest
        {
            ChartReference = $"oci://{registry.Authority}/team/builtins@{manifestDigest}",
            Destination = helmClientDest
        });
        Assert.True(pullByDigestResult.Succeeded, pullByDigestResult.StandardError);
        var pulledByDigestPath = Path.Combine(helmClientDest, "builtins-1.2.3.tgz");
        Assert.True(File.Exists(pulledByDigestPath));
        var chartFromDigest = await HelmChartLoader.LoadAsync(pulledByDigestPath, CancellationToken.None);
        Assert.Equal("builtins", chartFromDigest.Name);
        Assert.Equal("1.2.3", chartFromDigest.Version);
    }

    private static string Sha256Digest(byte[] data)
        => "sha256:" + Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private static byte[] CreateTarGzip(params (string EntryName, byte[] Content)[] entries)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
        using (var tar = new TarWriter(gzip, TarEntryFormat.Ustar, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = new UstarTarEntry(TarEntryType.RegularFile, name)
                {
                    DataStream = new MemoryStream(content, writable: false)
                };
                tar.WriteEntry(entry);
            }
        }
        return output.ToArray();
    }

    private sealed class StaticOptionsProvider(HelmExecutionOptions options) : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(options);
    }

    private enum LocalOciAuthMode
    {
        None,
        Basic,
        Bearer
    }

    private sealed class LocalOciRegistryServer : IAsyncDisposable
    {
        private readonly HttpListener _listener;
        private readonly CancellationTokenSource _shutdown = new();
        private readonly Task _loopTask;
        private readonly LocalOciAuthMode _authMode;
        private readonly string? _expectedUsername;
        private readonly string? _expectedPassword;
        private readonly string _bearerToken = "test-bearer-token-12345";
        private readonly ConcurrentDictionary<string, byte[]> _blobs = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, MemoryStream> _uploads = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<(string Repo, string Reference), (byte[] Bytes, string Digest)> _manifests = new();
        private readonly ConcurrentQueue<string> _requestedPaths = new();

        private LocalOciRegistryServer(
            HttpListener listener,
            int port,
            LocalOciAuthMode authMode,
            string? expectedUsername,
            string? expectedPassword)
        {
            _listener = listener;
            Authority = $"127.0.0.1:{port}";
            _authMode = authMode;
            _expectedUsername = expectedUsername;
            _expectedPassword = expectedPassword;
            _loopTask = Task.Run(() => ServeLoopAsync(_shutdown.Token));
        }

        public string Authority { get; }
        public IReadOnlyCollection<string> RequestedPaths => _requestedPaths.ToArray();
        public Func<string, CancellationToken, Task>? OnBlobRequest { get; set; }

        public static LocalOciRegistryServer Start(
            LocalOciAuthMode authMode = LocalOciAuthMode.None,
            string? expectedUsername = null,
            string? expectedPassword = null)
        {
            var port = GetAvailableLoopbackPort();
            var listener = new HttpListener();
            listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            listener.Start();
            return new LocalOciRegistryServer(listener, port, authMode, expectedUsername, expectedPassword);
        }

        public string PublishChart(
            string repository,
            string tag,
            byte[] chartBytes,
            byte[] configBytes,
            byte[]? provenanceBytes = null)
        {
            var configDigest = Sha256Digest(configBytes);
            var chartDigest = Sha256Digest(chartBytes);
            _blobs[configDigest] = configBytes;
            _blobs[chartDigest] = chartBytes;

            var layers = new List<object>
            {
                new
                {
                    mediaType = OciChartContentValidator.ChartType,
                    digest = chartDigest,
                    size = chartBytes.Length
                }
            };

            if (provenanceBytes is not null)
            {
                var provDigest = Sha256Digest(provenanceBytes);
                _blobs[provDigest] = provenanceBytes;
                layers.Add(new
                {
                    mediaType = OciChartContentValidator.ProvenanceType,
                    digest = provDigest,
                    size = provenanceBytes.Length
                });
            }

            var manifestBytes = JsonSerializer.SerializeToUtf8Bytes(new
            {
                schemaVersion = 2,
                mediaType = OciChartContentValidator.ManifestType,
                config = new
                {
                    mediaType = OciChartContentValidator.ConfigType,
                    digest = configDigest,
                    size = configBytes.Length
                },
                layers
            });

            var manifestDigest = Sha256Digest(manifestBytes);
            _manifests[(repository, tag)] = (manifestBytes, manifestDigest);
            _manifests[(repository, manifestDigest)] = (manifestBytes, manifestDigest);
            return manifestDigest;
        }

        public void OverwriteBlob(string digest, byte[] bytes) => _blobs[digest] = bytes;

        public void AliasManifest(string repository, string aliasReference, string existingReference)
        {
            if (_manifests.TryGetValue((repository, existingReference), out var entry))
                _manifests[(repository, aliasReference)] = entry;
        }

        public string? GetManifestDigest(string repository, string reference)
            => _manifests.TryGetValue((repository, reference), out var entry) ? entry.Digest : null;

        public async ValueTask DisposeAsync()
        {
            await _shutdown.CancelAsync();
            try
            {
                // Close() already stops and releases the listener; calling Stop() followed by Close()
                // can trigger a managed HttpListener Linux race ("Address already in use") if another
                // process reuses the ephemeral port between the two RemoveListener calls.
                _listener.Close();
            }
            catch (HttpListenerException) { /* Ignore Linux HttpEndPointManager shutdown race. */ }
            catch (ObjectDisposedException) { /* Already closed. */ }
            try { await _loopTask; } catch { /* Expected on shutdown. */ }
            foreach (var upload in _uploads.Values)
                upload.Dispose();
            _shutdown.Dispose();
        }

        private async Task ServeLoopAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                HttpListenerContext context;
                try
                {
                    context = await _listener.GetContextAsync().WaitAsync(cancellationToken);
                }
                catch
                {
                    break;
                }

                _ = Task.Run(() => HandleRequestAsync(context, cancellationToken), cancellationToken);
            }
        }

        private async Task HandleRequestAsync(HttpListenerContext context, CancellationToken cancellationToken)
        {
            try
            {
                var request = context.Request;
                var response = context.Response;
                var path = request.Url?.AbsolutePath ?? "/";
                _requestedPaths.Enqueue(path);

                if (string.Equals(path, "/token", StringComparison.Ordinal))
                {
                    await ServeTokenEndpointAsync(request, response, cancellationToken);
                    return;
                }

                if (!HasRequiredRegistryHeader(request, response))
                {
                    CloseEmptyResponse(response);
                    return;
                }

                if (path is "/v2" or "/v2/")
                {
                    response.StatusCode = (int)HttpStatusCode.OK;
                    CloseEmptyResponse(response);
                    return;
                }

                // /v2/{repo}/manifests/{reference}
                var manifestsMarker = "/manifests/";
                var manifestsIndex = path.IndexOf(manifestsMarker, StringComparison.Ordinal);
                if (path.StartsWith("/v2/", StringComparison.Ordinal) && manifestsIndex > 4)
                {
                    var repo = path[4..manifestsIndex];
                    var reference = Uri.UnescapeDataString(path[(manifestsIndex + manifestsMarker.Length)..]);
                    if (request.HttpMethod == "PUT")
                    {
                        using var body = new MemoryStream();
                        await request.InputStream.CopyToAsync(body, cancellationToken);
                        var bytes = body.ToArray();
                        var digest = Sha256Digest(bytes);
                        _manifests[(repo, reference)] = (bytes, digest);
                        _manifests[(repo, digest)] = (bytes, digest);
                        response.StatusCode = (int)HttpStatusCode.Created;
                        response.Headers["Docker-Content-Digest"] = digest;
                        response.Headers["Location"] = $"/v2/{repo}/manifests/{digest}";
                        CloseEmptyResponse(response);
                        return;
                    }

                    if (request.HttpMethod is "GET" or "HEAD")
                    {
                        if (!_manifests.TryGetValue((repo, reference), out var manifest))
                        {
                            response.StatusCode = (int)HttpStatusCode.NotFound;
                            CloseEmptyResponse(response);
                            return;
                        }

                        response.StatusCode = (int)HttpStatusCode.OK;
                        response.ContentType = OciChartContentValidator.ManifestType;
                        response.Headers["Docker-Content-Digest"] = manifest.Digest;
                        response.ContentLength64 = manifest.Bytes.Length;
                        if (request.HttpMethod == "GET")
                            await response.OutputStream.WriteAsync(manifest.Bytes, cancellationToken);
                        response.Close();
                        return;
                    }
                }

                // /v2/{repo}/blobs/uploads/...
                var uploadsMarker = "/blobs/uploads/";
                var uploadsIndex = path.IndexOf(uploadsMarker, StringComparison.Ordinal);
                if (path.StartsWith("/v2/", StringComparison.Ordinal) && uploadsIndex > 4)
                {
                    var repo = path[4..uploadsIndex];
                    var uploadId = path[(uploadsIndex + uploadsMarker.Length)..];
                    if (request.HttpMethod == "POST" && string.IsNullOrEmpty(uploadId))
                    {
                        var digestQuery = request.QueryString["digest"];
                        if (!string.IsNullOrEmpty(digestQuery))
                        {
                            using var body = new MemoryStream();
                            await request.InputStream.CopyToAsync(body, cancellationToken);
                            _blobs[digestQuery] = body.ToArray();
                            response.StatusCode = (int)HttpStatusCode.Created;
                            response.Headers["Docker-Content-Digest"] = digestQuery;
                            response.Headers["Location"] = $"/v2/{repo}/blobs/{digestQuery}";
                            CloseEmptyResponse(response);
                            return;
                        }

                        var newId = Guid.NewGuid().ToString("N");
                        _uploads[newId] = new MemoryStream();
                        response.StatusCode = (int)HttpStatusCode.Accepted;
                        response.Headers["Location"] = $"/v2/{repo}/blobs/uploads/{newId}";
                        response.Headers["Docker-Upload-UUID"] = newId;
                        CloseEmptyResponse(response);
                        return;
                    }

                    if (request.HttpMethod == "PATCH" && _uploads.TryGetValue(uploadId, out var patchStream))
                    {
                        await request.InputStream.CopyToAsync(patchStream, cancellationToken);
                        response.StatusCode = (int)HttpStatusCode.Accepted;
                        response.Headers["Location"] = $"/v2/{repo}/blobs/uploads/{uploadId}";
                        response.Headers["Range"] = $"0-{Math.Max(0, patchStream.Length - 1)}";
                        CloseEmptyResponse(response);
                        return;
                    }

                    if (request.HttpMethod == "PUT" && _uploads.TryRemove(uploadId, out var putStream))
                    {
                        using (putStream)
                        {
                            await request.InputStream.CopyToAsync(putStream, cancellationToken);
                            var digestQuery = request.QueryString["digest"] ?? Sha256Digest(putStream.ToArray());
                            _blobs[digestQuery] = putStream.ToArray();
                            response.StatusCode = (int)HttpStatusCode.Created;
                            response.Headers["Docker-Content-Digest"] = digestQuery;
                            response.Headers["Location"] = $"/v2/{repo}/blobs/{digestQuery}";
                            CloseEmptyResponse(response);
                            return;
                        }
                    }
                }

                // /v2/{repo}/blobs/{digest}
                var blobsMarker = "/blobs/";
                var blobsIndex = path.IndexOf(blobsMarker, StringComparison.Ordinal);
                if (path.StartsWith("/v2/", StringComparison.Ordinal) && blobsIndex > 4)
                {
                    var digest = Uri.UnescapeDataString(path[(blobsIndex + blobsMarker.Length)..]);
                    if (!_blobs.TryGetValue(digest, out var blobBytes))
                    {
                        response.StatusCode = (int)HttpStatusCode.NotFound;
                        CloseEmptyResponse(response);
                        return;
                    }

                    if (OnBlobRequest is not null)
                        await OnBlobRequest(digest, cancellationToken);

                    response.StatusCode = (int)HttpStatusCode.OK;
                    response.ContentType = "application/octet-stream";
                    response.Headers["Docker-Content-Digest"] = digest;
                    response.ContentLength64 = blobBytes.Length;
                    if (request.HttpMethod == "GET")
                        await response.OutputStream.WriteAsync(blobBytes, cancellationToken);
                    response.Close();
                    return;
                }

                response.StatusCode = (int)HttpStatusCode.NotFound;
                CloseEmptyResponse(response);
            }
            catch
            {
                try { context.Response.Abort(); } catch { /* Ignore aborted client connections. */ }
            }
        }

        private async Task ServeTokenEndpointAsync(
            HttpListenerRequest request,
            HttpListenerResponse response,
            CancellationToken cancellationToken)
        {
            if (!MatchesBasicHeader(request.Headers["Authorization"]))
            {
                response.StatusCode = (int)HttpStatusCode.Unauthorized;
                CloseEmptyResponse(response);
                return;
            }

            var tokenBytes = JsonSerializer.SerializeToUtf8Bytes(new { token = _bearerToken });
            response.StatusCode = (int)HttpStatusCode.OK;
            response.ContentType = "application/json";
            response.ContentLength64 = tokenBytes.Length;
            await response.OutputStream.WriteAsync(tokenBytes, cancellationToken);
            response.Close();
        }

        private static void CloseEmptyResponse(HttpListenerResponse response)
        {
            // Explicit zero Content-Length disables HttpListener's default chunked transfer-encoding,
            // preventing stray "0\r\n\r\n" terminators on reused HTTP/1.1 keep-alive connections.
            response.SendChunked = false;
            response.ContentLength64 = 0;
            response.Close();
        }

        private bool HasRequiredRegistryHeader(HttpListenerRequest request, HttpListenerResponse response)
        {
            if (_authMode == LocalOciAuthMode.None)
                return true;

            var auth = request.Headers["Authorization"];
            if (_authMode == LocalOciAuthMode.Basic)
            {
                if (MatchesBasicHeader(auth))
                    return true;

                response.StatusCode = (int)HttpStatusCode.Unauthorized;
                response.Headers["WWW-Authenticate"] = "Basic realm=\"local-oci\"";
                return false;
            }

            if (string.Equals(auth, $"Bearer {_bearerToken}", StringComparison.Ordinal))
                return true;

            response.StatusCode = (int)HttpStatusCode.Unauthorized;
            response.Headers["WWW-Authenticate"] = $"Bearer realm=\"http://{Authority}/token\",service=\"local-oci\",scope=\"repository:org/builtins:pull\"";
            return false;
        }

        private bool MatchesBasicHeader(string? header)
        {
            if (string.IsNullOrEmpty(_expectedUsername))
                return true;
            if (string.IsNullOrWhiteSpace(header) || !header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
                return false;

            var expected = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_expectedUsername}:{_expectedPassword}"));
            return string.Equals(header["Basic ".Length..].Trim(), expected, StringComparison.Ordinal);
        }

        private static int GetAvailableLoopbackPort()
        {
            using var socket = new TcpListener(IPAddress.Loopback, 0);
            socket.Start();
            var port = ((IPEndPoint)socket.LocalEndpoint).Port;
            socket.Stop();
            return port;
        }
    }

    private sealed class InMemorySecretBackend : IRegistrySecretBackend
    {
        private readonly ConcurrentDictionary<string, string> _secrets = new(StringComparer.Ordinal);

        public Task<string?> ReadSecretAsync(string authority, CancellationToken cancellationToken)
            => Task.FromResult(_secrets.TryGetValue(authority, out var value) ? value : null);

        public Task WriteSecretAsync(string authority, string payload, CancellationToken cancellationToken)
        {
            _secrets[authority] = payload;
            return Task.CompletedTask;
        }

        public Task<bool> DeleteSecretAsync(string authority, CancellationToken cancellationToken)
            => Task.FromResult(_secrets.TryRemove(authority, out _));
    }

    private sealed class DelegateHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }
}
