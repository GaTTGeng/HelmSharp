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

namespace HelmSharp.Tests;

/// <summary>
/// End-to-end and regression tests for OCI chart blob upload, manifest publication,
/// error translation, idempotency, and <see cref="HelmClient.PushAsync"/> wiring.
/// </summary>
public sealed class OciPushTests : IDisposable
{
    private static readonly string FixtureChartPath =
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Charts", "builtins-1.2.3.tgz");

    private readonly string _tempDir;

    public OciPushTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "helmsharp-push-tests", Guid.NewGuid().ToString("N"));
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

    private sealed class StaticHelmOptionsProvider(HelmExecutionOptions options) : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(options);
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_UploadsBlobsManifestAndProvenanceAndRoundTripsPull()
    {
        await using var registry = LocalPushRegistryServer.Start();
        var chartCopy = Path.Combine(_tempDir, "builtins-1.2.3.tgz");
        var provCopy = chartCopy + ".prov";
        var chartBytes = await File.ReadAllBytesAsync(FixtureChartPath);
        var provenanceBytes = "-----BEGIN PGP SIGNED MESSAGE-----\npush-fixture\n-----END PGP SIGNATURE-----\n"u8.ToArray();
        await File.WriteAllBytesAsync(chartCopy, chartBytes);
        await File.WriteAllBytesAsync(provCopy, provenanceBytes);

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        var pullDir = Path.Combine(_tempDir, "pull-roundtrip");
        using var client = new OciRegistryClient(transportOptions, downloadDirectory: pullDir);

        var result = await client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", chartCopy);

        Assert.Equal($"oci://{registry.Authority}/team/builtins:1.2.3", result.Reference);
        Assert.StartsWith("sha256:", result.Digest, StringComparison.Ordinal);
        Assert.Equal($"oci://{registry.Authority}/team/builtins@{result.Digest}", result.ResolvedReference);
        Assert.Equal("builtins", result.ChartName);
        Assert.Equal("1.2.3", result.ChartVersion);
        Assert.True(result.HasProvenance);

        // Verify manifest media type, descriptors, and exact blob bytes stored on the registry.
        var published = registry.GetManifest("team/builtins", "1.2.3");
        Assert.NotNull(published);
        Assert.Equal(OciChartContentValidator.ManifestType, published!.ContentType);
        Assert.Equal(result.Digest, published.Digest);

        using var doc = JsonDocument.Parse(published.Bytes);
        var root = doc.RootElement;
        Assert.Equal(2, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(OciChartContentValidator.ManifestType, root.GetProperty("mediaType").GetString());

        var configDesc = root.GetProperty("config");
        Assert.Equal(OciChartContentValidator.ConfigType, configDesc.GetProperty("mediaType").GetString());
        var configDigest = configDesc.GetProperty("digest").GetString()!;
        var configBlob = registry.GetBlob(configDigest);
        Assert.NotNull(configBlob);
        Assert.Equal(configBlob!.Length, configDesc.GetProperty("size").GetInt64());
        var (cfgName, cfgVersion) = OciChartContentValidator.ParseConfig(configBlob);
        Assert.Equal("builtins", cfgName);
        Assert.Equal("1.2.3", cfgVersion);

        var layers = root.GetProperty("layers").EnumerateArray().ToArray();
        Assert.Equal(2, layers.Length);
        Assert.Equal(OciChartContentValidator.ChartType, layers[0].GetProperty("mediaType").GetString());
        Assert.Equal(chartBytes, registry.GetBlob(layers[0].GetProperty("digest").GetString()!));
        Assert.Equal(chartBytes.Length, layers[0].GetProperty("size").GetInt64());

        Assert.Equal(OciChartContentValidator.ProvenanceType, layers[1].GetProperty("mediaType").GetString());
        Assert.Equal(provenanceBytes, registry.GetBlob(layers[1].GetProperty("digest").GetString()!));
        Assert.Equal(provenanceBytes.Length, layers[1].GetProperty("size").GetInt64());

        // Pull back by resolved digest reference and verify exact chart bytes and provenance.
        var pulledPath = await client.PullAsync(result.ResolvedReference);
        Assert.Equal(chartBytes, await File.ReadAllBytesAsync(pulledPath));
        Assert.Equal(provenanceBytes, await File.ReadAllBytesAsync(pulledPath + ".prov"));
        var loaded = await HelmChartLoader.LoadAsync(pulledPath, CancellationToken.None);
        Assert.Equal("builtins", loaded.Name);
        Assert.Equal("1.2.3", loaded.Version);
    }

    [Fact]
    public async Task OciRegistryClient_PushAsync_WithoutExplicitTag_DerivesNormalizedTagFromChartVersion()
    {
        await using var registry = LocalPushRegistryServer.Start();
        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        // IOciRegistryClient.PushAsync derives tag 1.2.3 from Chart.yaml when tag is omitted.
        await client.PushAsync($"oci://{registry.Authority}/team/builtins", FixtureChartPath);

        var published = registry.GetManifest("team/builtins", "1.2.3");
        Assert.NotNull(published);
    }

    [Fact]
    public async Task HelmClient_PushAsync_ArchiveAndDirectory_WithBearerAuth_SucceedsAndCleansTempPackage()
    {
        await using var registry = LocalPushRegistryServer.Start(
            authMode: LocalPushAuthMode.Bearer,
            expectedUsername: "push-user",
            expectedPassword: "push-secret-password");

        var credentialStore = new InMemoryRegistryCredentialStore();
        var options = new HelmExecutionOptions
        {
            RegistryCredentialStore = credentialStore,
            RegistryConfigPath = Path.Combine(_tempDir, "registry-config.json"),
            OciRegistryTransportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false }
        };
        var client = new HelmClient(new StaticHelmOptionsProvider(options));

        // Login via HelmClient.RegistryLoginAsync.
        var login = await client.RegistryLoginAsync(registry.Authority, "push-user", "push-secret-password");
        Assert.True(login.Succeeded, login.StandardError);

        // 1. Push pre-packaged .tgz archive.
        var archiveResult = await client.PushAsync(FixtureChartPath, $"oci://{registry.Authority}/team");
        Assert.True(archiveResult.Succeeded, archiveResult.StandardError);
        var publishedArchive = registry.GetManifest("team/builtins", "1.2.3");
        Assert.NotNull(publishedArchive);
        Assert.Contains($"Pushed: oci://{registry.Authority}/team/builtins:1.2.3", archiveResult.StandardOutput, StringComparison.Ordinal);
        Assert.Contains($"Digest: {publishedArchive!.Digest}", archiveResult.StandardOutput, StringComparison.Ordinal);
        Assert.Contains($"Resolved: oci://{registry.Authority}/team/builtins@{publishedArchive.Digest}", archiveResult.StandardOutput, StringComparison.Ordinal);

        // 2. Push chart directory (packaged into temp directory, never polluting CurrentDirectory).
        var chartName = "dirchart";
        await client.CreateAsync(chartName, _tempDir);
        var chartDir = Path.Combine(_tempDir, chartName);
        var cwdArtifact = Path.Combine(Environment.CurrentDirectory, $"{chartName}-0.1.0.tgz");

        var dirResult = await client.PushAsync(chartDir, $"oci://{registry.Authority}/team");
        Assert.True(dirResult.Succeeded, dirResult.StandardError);
        Assert.False(File.Exists(cwdArtifact));
        var publishedDir = registry.GetManifest($"team/{chartName}", "0.1.0");
        Assert.NotNull(publishedDir);
        Assert.Contains($"Resolved: oci://{registry.Authority}/team/{chartName}@{publishedDir!.Digest}", dirResult.StandardOutput, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_RePushSameChart_DeduplicatesBlobsAndUpdatesMutableTag()
    {
        await using var registry = LocalPushRegistryServer.Start();
        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var first = await client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath);
        Assert.Equal(2, registry.BlobUploadPutCount); // config + chart

        // Second push of identical chart reuses existing blobs via HEAD and only PUTs manifest.
        var second = await client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath);
        Assert.Equal(first.Digest, second.Digest);
        Assert.Equal(first.ResolvedReference, second.ResolvedReference);
        Assert.Equal(2, registry.BlobUploadPutCount); // No duplicate blob uploads!
        Assert.Equal(2, registry.ManifestPutCount);
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_RePushChartLargerThanMetadataLimit_ReusesBlobViaHead()
    {
        await using var registry = LocalPushRegistryServer.Start();
        var largeTgzPath = Path.Combine(_tempDir, "largechart-1.0.0.tgz");
        var incompressiblePayload = new byte[1200 * 1024]; // > 1 MiB MetadataLimit
        new Random(42).NextBytes(incompressiblePayload);
        CreateCustomChartArchive(
            largeTgzPath,
            "largechart",
            "apiVersion: v2\nname: largechart\nversion: 1.0.0\n",
            incompressiblePayload);
        Assert.True(new FileInfo(largeTgzPath).Length > OciChartContentValidator.MetadataLimit);

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var first = await client.PushChartAsync($"oci://{registry.Authority}/team/largechart:1.0.0", largeTgzPath);
        Assert.Equal(2, registry.BlobUploadPutCount);

        // Re-pushing triggers HEAD /blobs/{digest} with Content-Length > 1 MiB; must succeed and reuse blobs.
        var second = await client.PushChartAsync($"oci://{registry.Authority}/team/largechart:1.0.0", largeTgzPath);
        Assert.Equal(first.Digest, second.Digest);
        Assert.Equal(2, registry.BlobUploadPutCount);
        Assert.Equal(2, registry.ManifestPutCount);
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_QuotedYamlValuesWithInlineComments_DerivesNormalizedTag()
    {
        await using var registry = LocalPushRegistryServer.Start();
        var tgzPath = Path.Combine(_tempDir, "quoted-chart-1.2.3.tgz");
        CreateCustomChartArchive(
            tgzPath,
            "quoted-chart",
            "apiVersion: v2\nname: 'quoted-chart' # chart name\nversion: \"1.2.3+build.4\" # release version\ndescription: \"quoted \\\"desc\\\" # inside\" # trailing comment\n");

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var result = await client.PushChartAsync($"oci://{registry.Authority}/team/quoted-chart", tgzPath);

        Assert.Equal("quoted-chart", result.ChartName);
        Assert.Equal("1.2.3+build.4", result.ChartVersion);
        Assert.Equal($"oci://{registry.Authority}/team/quoted-chart:1.2.3_build.4", result.Reference);

        var published = registry.GetManifest("team/quoted-chart", "1.2.3_build.4");
        Assert.NotNull(published);
        using var manifestDoc = JsonDocument.Parse(published!.Bytes);
        var configDigest = manifestDoc.RootElement.GetProperty("config").GetProperty("digest").GetString()!;
        using var configDoc = JsonDocument.Parse(registry.GetBlob(configDigest)!);
        Assert.Equal("quoted \"desc\" # inside", configDoc.RootElement.GetProperty("description").GetString());
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_TruncatedArchiveAfterChartYaml_RejectedBeforeNetworkIo()
    {
        await using var registry = LocalPushRegistryServer.Start();
        var validTgzPath = Path.Combine(_tempDir, "valid-before-truncate.tgz");
        var extraPayload = new byte[16 * 1024];
        new Random(7).NextBytes(extraPayload);
        CreateCustomChartArchive(
            validTgzPath,
            "corruptchart",
            "apiVersion: v2\nname: corruptchart\nversion: 1.0.0\n",
            extraPayload);

        // Truncate the archive mid-way through the second entry after Chart.yaml.
        var fullBytes = await File.ReadAllBytesAsync(validTgzPath);
        var truncatedTgzPath = Path.Combine(_tempDir, "truncated.tgz");
        await File.WriteAllBytesAsync(truncatedTgzPath, fullBytes[..(fullBytes.Length / 2)]);

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => client.PushChartAsync($"oci://{registry.Authority}/team/corruptchart:1.0.0", truncatedTgzPath));

        Assert.Equal(0, registry.BlobUploadPutCount);
        Assert.Equal(0, registry.ManifestPutCount);
        Assert.Null(registry.GetManifest("team/corruptchart", "1.0.0"));
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_IndentedRootMappingChartYaml_SucceedsAndIgnoresNestedFields()
    {
        await using var registry = LocalPushRegistryServer.Start();
        var tgzPath = Path.Combine(_tempDir, "indented-chart-2.1.0.tgz");
        CreateCustomChartArchive(
            tgzPath,
            "indented-chart",
            "---\n  apiVersion: v2\n  name: indented-chart\n  version: 2.1.0\n  dependencies:\n    - name: subchart\n      version: 9.9.9\n");

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var result = await client.PushChartAsync($"oci://{registry.Authority}/team/indented-chart", tgzPath);

        Assert.Equal("indented-chart", result.ChartName);
        Assert.Equal("2.1.0", result.ChartVersion);
        Assert.Equal($"oci://{registry.Authority}/team/indented-chart:2.1.0", result.Reference);
        Assert.NotNull(registry.GetManifest("team/indented-chart", "2.1.0"));
    }

    [Fact]
    public void OciRegistryClient_ReadChartMetadataFromArchive_DirectoryHeaderFlood_RejectedByDecompressionAndEntryLimits()
    {
        var tgzPath = Path.Combine(_tempDir, "dir-flood.tgz");
        using (var fileStream = File.Create(tgzPath))
        using (var gzip = new GZipStream(fileStream, CompressionLevel.Optimal))
        using (var tar = new TarWriter(gzip))
        {
            var yamlBytes = Encoding.UTF8.GetBytes("apiVersion: v2\nname: dirflood\nversion: 1.0.0\n");
            tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "dirflood/Chart.yaml")
            {
                DataStream = new MemoryStream(yamlBytes, writable: false)
            });

            // Directory entries have zero payload bytes, so only stream-level decompression/entry metering catches them.
            for (var i = 0; i < 64; i++)
                tar.WriteEntry(new PaxTarEntry(TarEntryType.Directory, $"dirflood/d{i:D4}/"));
        }

        var archiveBytes = File.ReadAllBytes(tgzPath);

        // 1. Decompressed byte budget catches header-only archives before TarReader finishes.
        var sizeEx = Assert.Throws<InvalidDataException>(
            () => OciRegistryClient.ReadChartMetadataFromArchive(archiveBytes, maxDecompressedBytes: 8 * 1024));
        Assert.Contains("decompressed size", sizeEx.Message, StringComparison.OrdinalIgnoreCase);

        // 2. Entry count budget catches excessive header-only entries.
        var countEx = Assert.Throws<InvalidDataException>(
            () => OciRegistryClient.ReadChartMetadataFromArchive(archiveBytes, maxEntries: 10));
        Assert.Contains("entry count", countEx.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_UnicodeEscapesInDoubleQuotedYaml_DecodedCorrectly()
    {
        await using var registry = LocalPushRegistryServer.Start();
        var tgzPath = Path.Combine(_tempDir, "unicode-chart-1.2.3.tgz");
        CreateCustomChartArchive(
            tgzPath,
            "unicode-chart",
            "apiVersion: v2\nname: \"unicode\\x2dchart\"\nversion: \"1.2.\\u0033\"\ndescription: \"\\U0001F680 release\"\n");

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var result = await client.PushChartAsync($"oci://{registry.Authority}/team/unicode-chart", tgzPath);

        Assert.Equal("unicode-chart", result.ChartName);
        Assert.Equal("1.2.3", result.ChartVersion);
        Assert.Equal($"oci://{registry.Authority}/team/unicode-chart:1.2.3", result.Reference);

        var published = registry.GetManifest("team/unicode-chart", "1.2.3");
        Assert.NotNull(published);
        using var manifestDoc = JsonDocument.Parse(published!.Bytes);
        var configDigest = manifestDoc.RootElement.GetProperty("config").GetProperty("digest").GetString()!;
        using var configDoc = JsonDocument.Parse(registry.GetBlob(configDigest)!);
        Assert.Equal("\U0001F680 release", configDoc.RootElement.GetProperty("description").GetString());
    }

    [Fact]
    public async Task HelmClient_PushAsync_MissingChartYamlInDirectoryOrArchive_ReturnsFailedCommandResult()
    {
        var client = new HelmClient(new StaticHelmOptionsProvider(new HelmExecutionOptions()));

        // 1. Existing directory without Chart.yaml.
        var emptyDir = Path.Combine(_tempDir, "empty-chart-dir");
        Directory.CreateDirectory(emptyDir);
        var dirResult = await client.PushAsync(emptyDir, "oci://127.0.0.1:1/team");
        Assert.False(dirResult.Succeeded);
        Assert.Empty(dirResult.StandardOutput);
        Assert.NotEmpty(dirResult.StandardError);

        // 2. Valid .tgz archive without Chart.yaml.
        var noChartYamlTgz = Path.Combine(_tempDir, "no-chart-yaml.tgz");
        using (var fileStream = File.Create(noChartYamlTgz))
        using (var gzip = new GZipStream(fileStream, CompressionLevel.NoCompression))
        using (var tar = new TarWriter(gzip))
        {
            var readme = Encoding.UTF8.GetBytes("hello");
            tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "missing/README.md")
            {
                DataStream = new MemoryStream(readme, writable: false)
            });
        }

        var archiveResult = await client.PushAsync(noChartYamlTgz, "oci://127.0.0.1:1/team");
        Assert.False(archiveResult.Succeeded);
        Assert.Empty(archiveResult.StandardOutput);
        Assert.NotEmpty(archiveResult.StandardError);

        // 3. Valid .tgz archive with malformed Chart.yaml YAML syntax.
        var malformedYamlTgz = Path.Combine(_tempDir, "malformed-yaml.tgz");
        CreateCustomChartArchive(malformedYamlTgz, "bad", "name: [unterminated\nversion: 1.0.0\n");
        var malformedResult = await client.PushAsync(malformedYamlTgz, "oci://127.0.0.1:1/team");
        Assert.False(malformedResult.Succeeded);
        Assert.Empty(malformedResult.StandardOutput);
        Assert.NotEmpty(malformedResult.StandardError);

        // 4. Valid .tgz archive whose Chart.yaml defines version but omits name (must not use filename fallback).
        var missingNameTgz = Path.Combine(_tempDir, "demo.tgz");
        CreateCustomChartArchive(missingNameTgz, "demo", "apiVersion: v2\nversion: 1.0.0\n");
        var missingNameResult = await client.PushAsync(missingNameTgz, "oci://127.0.0.1:1/team");
        Assert.False(missingNameResult.Succeeded);
        Assert.Empty(missingNameResult.StandardOutput);
        Assert.Contains("name and version", missingNameResult.StandardError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_FlowStyleJsonChartYaml_Succeeds()
    {
        await using var registry = LocalPushRegistryServer.Start();
        var tgzPath = Path.Combine(_tempDir, "flow-chart-1.2.3.tgz");
        CreateCustomChartArchive(
            tgzPath,
            "flow-chart",
            "{\"apiVersion\":\"v2\",\"name\":\"flow-chart\",\"version\":\"1.2.3\",\"description\":\"json flow chart\"}");

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var result = await client.PushChartAsync($"oci://{registry.Authority}/team/flow-chart", tgzPath);

        Assert.Equal("flow-chart", result.ChartName);
        Assert.Equal("1.2.3", result.ChartVersion);
        Assert.Equal($"oci://{registry.Authority}/team/flow-chart:1.2.3", result.Reference);
        Assert.NotNull(registry.GetManifest("team/flow-chart", "1.2.3"));
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_YamlMergeKeys_ResolvedWithExplicitPrecedence()
    {
        await using var registry = LocalPushRegistryServer.Start();
        var tgzPath = Path.Combine(_tempDir, "merged-chart-2.0.0.tgz");
        CreateCustomChartArchive(
            tgzPath,
            "merged-chart",
            "metadata: &meta\n  name: merged-chart\n  version: 1.0.0\n  description: from-anchor\n<<: *meta\nversion: 2.0.0\n");

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var result = await client.PushChartAsync($"oci://{registry.Authority}/team/merged-chart", tgzPath);

        Assert.Equal("merged-chart", result.ChartName);
        Assert.Equal("2.0.0", result.ChartVersion);
        Assert.Equal($"oci://{registry.Authority}/team/merged-chart:2.0.0", result.Reference);

        var published = registry.GetManifest("team/merged-chart", "2.0.0");
        Assert.NotNull(published);
        using var manifestDoc = JsonDocument.Parse(published!.Bytes);
        var configDigest = manifestDoc.RootElement.GetProperty("config").GetProperty("digest").GetString()!;
        using var configDoc = JsonDocument.Parse(registry.GetBlob(configDigest)!);
        Assert.Equal("from-anchor", configDoc.RootElement.GetProperty("description").GetString());
    }

    private static void CreateCustomChartArchive(string outputPath, string chartDir, string chartYaml, byte[]? extraPayload = null)
    {
        using var fileStream = File.Create(outputPath);
        using var gzip = new GZipStream(fileStream, CompressionLevel.NoCompression);
        using var tar = new TarWriter(gzip);

        var yamlBytes = Encoding.UTF8.GetBytes(chartYaml);
        var yamlEntry = new PaxTarEntry(TarEntryType.RegularFile, $"{chartDir}/Chart.yaml")
        {
            DataStream = new MemoryStream(yamlBytes, writable: false)
        };
        tar.WriteEntry(yamlEntry);

        if (extraPayload is not null)
        {
            var dataEntry = new PaxTarEntry(TarEntryType.RegularFile, $"{chartDir}/files/data.bin")
            {
                DataStream = new MemoryStream(extraPayload, writable: false)
            };
            tar.WriteEntry(dataEntry);
        }
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_Unauthorized_FailsWithRedactedError()
    {
        await using var registry = LocalPushRegistryServer.Start(
            authMode: LocalPushAuthMode.Bearer,
            expectedUsername: "valid-user",
            expectedPassword: "super-secret-password");

        var wrongCreds = new InMemoryRegistryCredentialStore();
        await wrongCreds.SetAsync(registry.Authority, new RegistryCredential("valid-user", "wrong-secret-value"));

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions, wrongCreds);

        var ex = await Assert.ThrowsAsync<OciRegistryException>(
            () => client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath));

        Assert.Equal(OciRegistryErrorKind.Unauthorized, ex.Kind);
        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.DoesNotContain("wrong-secret-value", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("super-secret-password", ex.Message, StringComparison.Ordinal);
        Assert.Null(registry.GetManifest("team/builtins", "1.2.3"));
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_ImmutableTagConflict_ReturnsConflictError()
    {
        await using var registry = LocalPushRegistryServer.Start();
        registry.RejectExistingTagOverwrite = true;

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var first = await client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath);
        Assert.NotNull(first);

        var ex = await Assert.ThrowsAsync<OciRegistryException>(
            () => client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath));

        Assert.Equal(OciRegistryErrorKind.Conflict, ex.Kind);
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
        Assert.Equal("TAG_INVALID", ex.RegistryErrorCode);
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_UnsupportedMediaType_ReturnsUnsupportedMediaTypeError()
    {
        await using var registry = LocalPushRegistryServer.Start();
        registry.ManifestPutStatusOverride = (HttpStatusCode.UnsupportedMediaType, "MANIFEST_INVALID", null);

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var ex = await Assert.ThrowsAsync<OciRegistryException>(
            () => client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath));

        Assert.Equal(OciRegistryErrorKind.UnsupportedMediaType, ex.Kind);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, ex.StatusCode);
        Assert.Equal("MANIFEST_INVALID", ex.RegistryErrorCode);
        Assert.Null(registry.GetManifest("team/builtins", "1.2.3"));
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_RateLimited_PreservesRetryAfter()
    {
        await using var registry = LocalPushRegistryServer.Start();
        registry.ManifestPutStatusOverride = (HttpStatusCode.TooManyRequests, "TOOMANYREQUESTS", "45");

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var ex = await Assert.ThrowsAsync<OciRegistryException>(
            () => client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath));

        Assert.Equal(OciRegistryErrorKind.RateLimited, ex.Kind);
        Assert.Equal(HttpStatusCode.TooManyRequests, ex.StatusCode);
        Assert.Equal("TOOMANYREQUESTS", ex.RegistryErrorCode);
        Assert.Equal(TimeSpan.FromSeconds(45), ex.RetryAfter);
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_PartialUploadFailure_AbortsBeforeManifestPublication()
    {
        await using var registry = LocalPushRegistryServer.Start();
        // Config blob (1st PUT) succeeds; chart blob (2nd PUT) fails with 500.
        registry.FailBlobPutOnAttempt = 2;

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var ex = await Assert.ThrowsAsync<OciRegistryException>(
            () => client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath));

        Assert.Equal(OciRegistryErrorKind.ServerError, ex.Kind);
        Assert.Equal(HttpStatusCode.InternalServerError, ex.StatusCode);
        Assert.Equal(0, registry.ManifestPutCount);
        Assert.Null(registry.GetManifest("team/builtins", "1.2.3"));
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_UnacknowledgedManifestOrDigestMismatch_FailsExplicitly()
    {
        await using var registry = LocalPushRegistryServer.Start();
        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        // 1. Registry returns 202 Accepted instead of 201 Created / 200 OK for manifest PUT.
        registry.ManifestPutStatusOverride = (HttpStatusCode.Accepted, null, null);
        var unackEx = await Assert.ThrowsAsync<OciRegistryException>(
            () => client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath));
        Assert.Equal(HttpStatusCode.Accepted, unackEx.StatusCode);
        Assert.Contains("did not acknowledge", unackEx.Message, StringComparison.OrdinalIgnoreCase);

        // 2. Registry returns 201 Created but a mismatched Docker-Content-Digest.
        registry.ManifestPutStatusOverride = null;
        registry.ManifestDigestHeaderOverride = "sha256:" + new string('0', 64);
        await Assert.ThrowsAsync<InvalidDataException>(
            () => client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath));
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_ForeignUploadLocation_RejectsWithRedirectFailed()
    {
        await using var registry = LocalPushRegistryServer.Start();
        registry.UploadLocationOverride = "https://evil.example/v2/team/builtins/blobs/uploads/hijack";

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);

        var ex = await Assert.ThrowsAsync<OciRegistryException>(
            () => client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath));

        Assert.Equal(OciRegistryErrorKind.RedirectFailed, ex.Kind);
        Assert.Equal(0, registry.BlobUploadPutCount);
        Assert.Equal(0, registry.ManifestPutCount);
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_CanceledMidUpload_PropagatesCancellationWithoutPublishingManifest()
    {
        await using var registry = LocalPushRegistryServer.Start();
        using var uploadStarted = new ManualResetEventSlim(false);
        registry.OnBlobPutStarted = async ct =>
        {
            uploadStarted.Set();
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
        };

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);
        using var cts = new CancellationTokenSource();

        var pushTask = client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath, cts.Token);
        Assert.True(uploadStarted.Wait(TimeSpan.FromSeconds(5)));
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pushTask);
        Assert.Equal(0, registry.ManifestPutCount);
        Assert.Null(registry.GetManifest("team/builtins", "1.2.3"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HelmClient_PushAsync_UnreachableOrCorruptInput_NeverReportsSuccessOrLeavesLocalPackage(bool directory)
    {
        var name = "push-" + Guid.NewGuid().ToString("N");
        var packaged = Path.Combine(Environment.CurrentDirectory, name + "-0.1.0.tgz");
        try
        {
            var options = new HelmExecutionOptions
            {
                OciRegistryTransportOptions = new OciRegistryTransportOptions
                {
                    AllowPlainHttp = true,
                    UseProxy = false,
                    RequestTimeout = TimeSpan.FromSeconds(2)
                }
            };
            var client = new HelmClient(new StaticHelmOptionsProvider(options));
            await client.CreateAsync(name, _tempDir);
            var chart = Path.Combine(_tempDir, name);
            if (!directory)
            {
                chart = Path.Combine(_tempDir, "sample.tgz");
                await File.WriteAllTextAsync(chart, "not-a-valid-gzip-archive");
            }

            // Pick a closed local port so directory push fails fast without external DNS.
            var closedPort = ReserveClosedPort();
            var result = await client.PushAsync(chart, $"oci://127.0.0.1:{closedPort}/team");

            Assert.False(result.Succeeded);
            Assert.Empty(result.StandardOutput);
            Assert.NotEmpty(result.StandardError);
            Assert.False(File.Exists(packaged));
        }
        finally
        {
            if (File.Exists(packaged))
                File.Delete(packaged);
        }
    }

    [Theory]
    [InlineData("https://registry.example/team")]
    [InlineData("oci://user:secret@registry.example/team")]
    [InlineData("oci://registry.example/team:tag")]
    [InlineData("oci://registry.example/team?token=secret")]
    [InlineData("oci://registry.example/Bad_Path")]
    public async Task PushAsync_InvalidDestination_ReturnsRedactedFailure(string remote)
    {
        var client = new HelmClient(new StaticHelmOptionsProvider(new HelmExecutionOptions()));
        var result = await client.PushAsync("missing.tgz", remote);

        Assert.False(result.Succeeded);
        Assert.Contains("Invalid OCI", result.StandardError);
        Assert.DoesNotContain("secret", result.StandardError);
    }

    [Fact]
    public async Task OciRegistryClient_PushChartAsync_DigestReference_RejectedBeforeNetworkIo()
    {
        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions);
        var digest = "sha256:" + new string('a', 64);

        await Assert.ThrowsAsync<ArgumentException>(
            () => client.PushChartAsync($"oci://127.0.0.1:1/team/builtins@{digest}", FixtureChartPath));
    }

    private static int ReserveClosedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private enum LocalPushAuthMode
    {
        None,
        Bearer,
        Basic
    }

    private sealed record StoredManifest(byte[] Bytes, string Digest, string ContentType);

    private sealed class LocalPushRegistryServer : IAsyncDisposable
    {
        private readonly HttpListener _listener;
        private readonly CancellationTokenSource _shutdown = new();
        private readonly Task _loopTask;
        private readonly ConcurrentDictionary<string, byte[]> _blobs = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<(string Repo, string Reference), StoredManifest> _manifests = new();
        private readonly ConcurrentDictionary<string, MemoryStream> _uploads = new(StringComparer.Ordinal);
        private readonly LocalPushAuthMode _authMode;
        private readonly string? _expectedUsername;
        private readonly string? _expectedPassword;
        private readonly string _bearerToken = "test-push-bearer-token";
        private int _blobUploadPutCount;
        private int _manifestPutCount;

        private LocalPushRegistryServer(
            HttpListener listener,
            int port,
            LocalPushAuthMode authMode,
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
        public int BlobUploadPutCount => Volatile.Read(ref _blobUploadPutCount);
        public int ManifestPutCount => Volatile.Read(ref _manifestPutCount);
        public bool RejectExistingTagOverwrite { get; set; }
        public int? FailBlobPutOnAttempt { get; set; }
        public (HttpStatusCode StatusCode, string? ErrorCode, string? RetryAfter)? ManifestPutStatusOverride { get; set; }
        public string? ManifestDigestHeaderOverride { get; set; }
        public string? UploadLocationOverride { get; set; }
        public Func<CancellationToken, Task>? OnBlobPutStarted { get; set; }

        public static LocalPushRegistryServer Start(
            LocalPushAuthMode authMode = LocalPushAuthMode.None,
            string? expectedUsername = null,
            string? expectedPassword = null)
        {
            for (var attempt = 0; attempt < 10; attempt++)
            {
                var port = ReserveClosedPort();
                var listener = new HttpListener();
                listener.Prefixes.Add($"http://127.0.0.1:{port}/");
                try
                {
                    listener.Start();
                    return new LocalPushRegistryServer(listener, port, authMode, expectedUsername, expectedPassword);
                }
                catch (HttpListenerException)
                {
                    listener.Close();
                }
            }

            throw new InvalidOperationException("Unable to bind a local OCI test registry port.");
        }

        public byte[]? GetBlob(string digest) => _blobs.TryGetValue(digest, out var bytes) ? bytes : null;

        public StoredManifest? GetManifest(string repo, string reference)
            => _manifests.TryGetValue((repo, reference), out var manifest) ? manifest : null;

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

                if (string.Equals(path, "/token", StringComparison.Ordinal))
                {
                    await ServeTokenEndpointAsync(request, response, cancellationToken);
                    return;
                }

                if (!IsAuthorized(request, response))
                {
                    CloseEmptyResponse(response);
                    return;
                }

                // /v2/{repo}/manifests/{reference}
                const string manifestsMarker = "/manifests/";
                var manifestsIndex = path.IndexOf(manifestsMarker, StringComparison.Ordinal);
                if (path.StartsWith("/v2/", StringComparison.Ordinal) && manifestsIndex > 4)
                {
                    var repo = path[4..manifestsIndex];
                    var reference = Uri.UnescapeDataString(path[(manifestsIndex + manifestsMarker.Length)..]);
                    if (request.HttpMethod == "PUT")
                    {
                        Interlocked.Increment(ref _manifestPutCount);
                        using var body = new MemoryStream();
                        await request.InputStream.CopyToAsync(body, cancellationToken);
                        var bytes = body.ToArray();

                        if (ManifestPutStatusOverride is { } statusOverride)
                        {
                            response.StatusCode = (int)statusOverride.StatusCode;
                            if (!string.IsNullOrEmpty(statusOverride.RetryAfter))
                                response.Headers["Retry-After"] = statusOverride.RetryAfter;
                            if (!string.IsNullOrEmpty(statusOverride.ErrorCode))
                            {
                                var errBytes = JsonSerializer.SerializeToUtf8Bytes(new
                                {
                                    errors = new[] { new { code = statusOverride.ErrorCode } }
                                });
                                response.ContentType = "application/json";
                                response.ContentLength64 = errBytes.Length;
                                await response.OutputStream.WriteAsync(errBytes, cancellationToken);
                                response.Close();
                            }
                            else
                            {
                                CloseEmptyResponse(response);
                            }

                            return;
                        }

                        if (RejectExistingTagOverwrite && _manifests.ContainsKey((repo, reference)))
                        {
                            var errBytes = JsonSerializer.SerializeToUtf8Bytes(new
                            {
                                errors = new[] { new { code = "TAG_INVALID" } }
                            });
                            response.StatusCode = (int)HttpStatusCode.Conflict;
                            response.ContentType = "application/json";
                            response.ContentLength64 = errBytes.Length;
                            await response.OutputStream.WriteAsync(errBytes, cancellationToken);
                            response.Close();
                            return;
                        }

                        var digest = Sha256Digest(bytes);
                        var stored = new StoredManifest(bytes, digest, request.ContentType ?? string.Empty);
                        _manifests[(repo, reference)] = stored;
                        _manifests[(repo, digest)] = stored;
                        response.StatusCode = (int)HttpStatusCode.Created;
                        response.Headers["Docker-Content-Digest"] = ManifestDigestHeaderOverride ?? digest;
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
                const string uploadsMarker = "/blobs/uploads/";
                var uploadsIndex = path.IndexOf(uploadsMarker, StringComparison.Ordinal);
                if (path.StartsWith("/v2/", StringComparison.Ordinal) && uploadsIndex > 4)
                {
                    var repo = path[4..uploadsIndex];
                    var uploadId = path[(uploadsIndex + uploadsMarker.Length)..];

                    if (request.HttpMethod == "POST" && string.IsNullOrEmpty(uploadId))
                    {
                        var newId = Guid.NewGuid().ToString("N");
                        _uploads[newId] = new MemoryStream();
                        response.StatusCode = (int)HttpStatusCode.Accepted;
                        response.Headers["Location"] = UploadLocationOverride ?? $"/v2/{repo}/blobs/uploads/{newId}";
                        response.Headers["Docker-Upload-UUID"] = newId;
                        CloseEmptyResponse(response);
                        return;
                    }

                    if (request.HttpMethod == "PUT" && _uploads.TryRemove(uploadId, out var putStream))
                    {
                        var attempt = Interlocked.Increment(ref _blobUploadPutCount);
                        if (OnBlobPutStarted is not null)
                            await OnBlobPutStarted(cancellationToken);

                        using (putStream)
                        {
                            await request.InputStream.CopyToAsync(putStream, cancellationToken);
                            if (FailBlobPutOnAttempt == attempt)
                            {
                                response.StatusCode = (int)HttpStatusCode.InternalServerError;
                                CloseEmptyResponse(response);
                                return;
                            }

                            var bytes = putStream.ToArray();
                            var computedDigest = Sha256Digest(bytes);
                            var digestQuery = request.QueryString["digest"];
                            if (!string.IsNullOrEmpty(digestQuery) &&
                                !string.Equals(digestQuery, computedDigest, StringComparison.OrdinalIgnoreCase))
                            {
                                response.StatusCode = (int)HttpStatusCode.BadRequest;
                                CloseEmptyResponse(response);
                                return;
                            }

                            _blobs[computedDigest] = bytes;
                            response.StatusCode = (int)HttpStatusCode.Created;
                            response.Headers["Docker-Content-Digest"] = computedDigest;
                            response.Headers["Location"] = $"/v2/{repo}/blobs/{computedDigest}";
                            CloseEmptyResponse(response);
                            return;
                        }
                    }
                }

                // /v2/{repo}/blobs/{digest}
                const string blobsMarker = "/blobs/";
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

        private bool IsAuthorized(HttpListenerRequest request, HttpListenerResponse response)
        {
            if (_authMode == LocalPushAuthMode.None)
                return true;

            var authHeader = request.Headers["Authorization"];
            if (_authMode == LocalPushAuthMode.Basic)
            {
                if (MatchesBasicHeader(authHeader))
                    return true;
                response.StatusCode = (int)HttpStatusCode.Unauthorized;
                response.Headers["WWW-Authenticate"] = "Basic realm=\"local-registry\"";
                return false;
            }

            if (string.Equals(authHeader, $"Bearer {_bearerToken}", StringComparison.Ordinal))
                return true;

            response.StatusCode = (int)HttpStatusCode.Unauthorized;
            response.Headers["WWW-Authenticate"] =
                $"Bearer realm=\"http://{Authority}/token\",service=\"local-registry\",scope=\"repository:team/builtins:pull,push\"";
            return false;
        }

        private bool MatchesBasicHeader(string? authHeader)
        {
            if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Basic ", StringComparison.Ordinal))
                return false;

            var expected = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_expectedUsername}:{_expectedPassword}"));
            return string.Equals(authHeader["Basic ".Length..], expected, StringComparison.Ordinal);
        }

        private static string Sha256Digest(byte[] bytes)
            => $"sha256:{Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()}";
    }
}
