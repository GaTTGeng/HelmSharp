using System.Collections.Concurrent;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using HelmSharp.Action;
using HelmSharp.Chart;
using HelmSharp.Registry;
using HelmSharp.Repo;

namespace HelmSharp.Tests;

/// <summary>
/// Cross-tool OCI push/pull interoperability and round-trip tests against an in-process
/// local OCI Distribution Spec v1.1 registry.
///
/// <para><b>Declared interoperability boundaries and test scope:</b></para>
/// <list type="bullet">
/// <item><description><b>Helm CLI oracle version</b>: Pinned to <see cref="DeclaredHelmOracleVersion"/> (<c>v4.2.2</c>) in CI; CLI-backed tests use <see cref="HelmCliFactAttribute"/> and record the active <c>helm version --short</c> output.</description></item>
/// <item><description><b>Registry / transport</b>: Local HTTP/1.1 OCI Distribution Spec v1.1 loopback registry (<c>--plain-http</c> / <c>AllowPlainHttp = true</c> for tests only; production defaults enforce HTTPS with optional custom CA / mTLS and cross-host redirect credential isolation).</description></item>
/// <item><description><b>Provider / auth</b>: Anonymous, HTTP Basic, and <c>WWW-Authenticate: Bearer</c> token exchange are supported. Cloud-provider native SDK auth (AWS STS/ECR, GCP IAM, Azure Managed Identity), <c>Digest</c>/<c>Negotiate</c>/<c>NTLM</c>, and Docker <c>credHelpers</c>/<c>credsStore</c> are outside the supported transport boundary.</description></item>
/// <item><description><b>Tag / reference rules</b>: Lowercase repository paths, OCI tag characters, SemVer build metadata <c>+</c> → <c>_</c> normalization when deriving tags, tag or lowercase <c>sha256</c>/<c>sha512</c> digest on pull (never combined), and tag-only targets on push (digest targets rejected).</description></item>
/// <item><description><b>Media-type limits</b>: Single-artifact OCI Image Manifest v1 (<c>application/vnd.oci.image.manifest.v1+json</c>, <c>schemaVersion: 2</c>), Helm config (<c>application/vnd.cncf.helm.config.v1+json</c>), single chart archive layer (<c>application/vnd.cncf.helm.chart.content.v1.tar+gzip</c>), and optional provenance layer (<c>application/vnd.cncf.helm.chart.provenance.v1.prov</c>). OCI Image Index / multi-artifact manifests and Docker v2 schema 2 manifests are unsupported and rejected explicitly.</description></item>
/// </list>
/// </summary>
public sealed class OciPushPullInteropTests : IDisposable
{
    internal const string DeclaredHelmOracleVersion = "v4.2.2";

    private static readonly string FixtureChartPath =
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Charts", "builtins-1.2.3.tgz");

    private static readonly Regex HelmDigestRegex =
        new(@"Digest:\s*(sha256:[0-9a-f]{64})", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly string _tempDir;

    public OciPushPullInteropTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "helmsharp-oci-interop", Guid.NewGuid().ToString("N"));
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

    [HelmCliFact]
    public async Task HelmSharpPush_ToHelmCliPull_ArchiveBytesMetadataAndDigestMatch()
    {
        var versionResult = await HelmCliRunner.GetVersionShortAsync(CancellationToken.None);
        Assert.True(versionResult.ExitCode == 0, $"helm version failed: {versionResult.Stderr}");
        Assert.StartsWith("v", versionResult.Stdout.Trim(), StringComparison.Ordinal);

        await using var registry = LocalInteropRegistryServer.Start();

        var sourceChartPath = Path.Combine(_tempDir, "builtins-1.2.3.tgz");
        var sourceProvPath = sourceChartPath + ".prov";
        var sourceChartBytes = await File.ReadAllBytesAsync(FixtureChartPath);
        var sourceProvBytes = "-----BEGIN PGP SIGNED MESSAGE-----\ninterop-helmsharp-to-helm\n-----END PGP SIGNATURE-----\n"u8.ToArray();
        await File.WriteAllBytesAsync(sourceChartPath, sourceChartBytes);
        await File.WriteAllBytesAsync(sourceProvPath, sourceProvBytes);

        var sourceChart = await HelmChartLoader.LoadAsync(sourceChartPath, CancellationToken.None);

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var ociClient = new OciRegistryClient(transportOptions);

        // Push chart + provenance from HelmSharp to the local OCI registry.
        var pushResult = await ociClient.PushChartAsync(
            $"oci://{registry.Authority}/team/builtins:1.2.3",
            sourceChartPath);

        Assert.Equal($"oci://{registry.Authority}/team/builtins:1.2.3", pushResult.Reference);
        Assert.Equal("builtins", pushResult.ChartName);
        Assert.Equal("1.2.3", pushResult.ChartVersion);
        Assert.True(pushResult.HasProvenance);

        var storedManifest = registry.GetManifest("team/builtins", "1.2.3");
        Assert.NotNull(storedManifest);
        Assert.Equal(OciChartContentValidator.ManifestType, storedManifest!.ContentType);
        Assert.Equal(pushResult.Digest, storedManifest.Digest);
        Assert.Equal($"oci://{registry.Authority}/team/builtins@{storedManifest.Digest}", pushResult.ResolvedReference);

        // Pull the HelmSharp-pushed artifact using Helm CLI (--prov fetches the provenance layer too).
        var helmPullDir = Path.Combine(_tempDir, "helm-pulled");
        Directory.CreateDirectory(helmPullDir);

        var helmPull = await HelmCliRunner.PullOciPlainHttpAsync(
            $"oci://{registry.Authority}/team/builtins",
            helmPullDir,
            version: "1.2.3",
            CancellationToken.None,
            prov: true);
        Assert.True(
            helmPull.ExitCode == 0,
            $"helm ({versionResult.Stdout.Trim()}, declared oracle {DeclaredHelmOracleVersion}) pull failed: {helmPull.Stderr}\n{helmPull.Stdout}");

        var helmPulledChartPath = Path.Combine(helmPullDir, "builtins-1.2.3.tgz");
        var helmPulledProvPath = helmPulledChartPath + ".prov";
        Assert.True(File.Exists(helmPulledChartPath), $"Expected Helm CLI to write {helmPulledChartPath}.");
        Assert.True(File.Exists(helmPulledProvPath), $"Expected Helm CLI to write {helmPulledProvPath}.");

        // Verify byte-for-byte archive and provenance identity plus chart metadata parity.
        Assert.Equal(sourceChartBytes, await File.ReadAllBytesAsync(helmPulledChartPath));
        Assert.Equal(sourceProvBytes, await File.ReadAllBytesAsync(helmPulledProvPath));

        var pulledChart = await HelmChartLoader.LoadAsync(helmPulledChartPath, CancellationToken.None);
        Assert.Equal(sourceChart.Name, pulledChart.Name);
        Assert.Equal(sourceChart.Version, pulledChart.Version);
        Assert.Equal(sourceChart.AppVersion, pulledChart.AppVersion);
        Assert.Equal(sourceChart.Description, pulledChart.Description);

        // Verify scoped tag listing sees the published tag.
        var tags = await ociClient.ListTagsAsync($"oci://{registry.Authority}/team/builtins");
        Assert.Equal(["1.2.3"], tags);
    }

    [HelmCliFact]
    public async Task HelmCliPush_ToHelmSharpPull_ArchiveBytesMetadataAndDigestMatch()
    {
        var versionResult = await HelmCliRunner.GetVersionShortAsync(CancellationToken.None);
        Assert.True(versionResult.ExitCode == 0, $"helm version failed: {versionResult.Stderr}");

        await using var registry = LocalInteropRegistryServer.Start();

        var sourceChartPath = Path.Combine(_tempDir, "builtins-1.2.3.tgz");
        var sourceProvPath = sourceChartPath + ".prov";
        var sourceChartBytes = await File.ReadAllBytesAsync(FixtureChartPath);
        var sourceProvBytes = "-----BEGIN PGP SIGNED MESSAGE-----\ninterop-helm-to-helmsharp\n-----END PGP SIGNATURE-----\n"u8.ToArray();
        await File.WriteAllBytesAsync(sourceChartPath, sourceChartBytes);
        await File.WriteAllBytesAsync(sourceProvPath, sourceProvBytes);

        var sourceChart = await HelmChartLoader.LoadAsync(sourceChartPath, CancellationToken.None);

        // Push chart + sibling provenance from Helm CLI to the local OCI registry.
        var helmPush = await HelmCliRunner.PushOciPlainHttpAsync(
            sourceChartPath,
            $"oci://{registry.Authority}/team",
            CancellationToken.None);
        Assert.True(
            helmPush.ExitCode == 0,
            $"helm ({versionResult.Stdout.Trim()}, declared oracle {DeclaredHelmOracleVersion}) push failed: {helmPush.Stderr}\n{helmPush.Stdout}");

        var storedManifest = registry.GetManifest("team/builtins", "1.2.3");
        Assert.NotNull(storedManifest);
        Assert.Equal(OciChartContentValidator.ManifestType, storedManifest!.ContentType);

        // Helm CLI reports the published manifest digest on stderr/stdout; confirm it matches registry storage.
        var combinedPushOutput = helmPush.Stdout + "\n" + helmPush.Stderr;
        var digestMatch = HelmDigestRegex.Match(combinedPushOutput);
        Assert.True(digestMatch.Success, $"Expected Helm push output to include manifest Digest, got:\n{combinedPushOutput}");
        Assert.Equal(storedManifest.Digest, digestMatch.Groups[1].Value);

        // 1. Pull by tag via OciRegistryClient.
        var tagPullDir = Path.Combine(_tempDir, "helmsharp-pulled-tag");
        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var ociClient = new OciRegistryClient(transportOptions, downloadDirectory: tagPullDir);

        var pulledByTagPath = await ociClient.PullAsync($"oci://{registry.Authority}/team/builtins:1.2.3");
        Assert.Equal(sourceChartBytes, await File.ReadAllBytesAsync(pulledByTagPath));
        Assert.Equal(sourceProvBytes, await File.ReadAllBytesAsync(pulledByTagPath + ".prov"));

        var chartFromTag = await HelmChartLoader.LoadAsync(pulledByTagPath, CancellationToken.None);
        Assert.Equal(sourceChart.Name, chartFromTag.Name);
        Assert.Equal(sourceChart.Version, chartFromTag.Version);
        Assert.Equal(sourceChart.AppVersion, chartFromTag.AppVersion);
        Assert.Equal(sourceChart.Description, chartFromTag.Description);

        // 2. Pull by immutable manifest digest via HelmClient.
        var digestPullDir = Path.Combine(_tempDir, "helmsharp-pulled-digest");
        var helmClient = new HelmClient(new StaticHelmOptionsProvider(new HelmExecutionOptions
        {
            OciRegistryTransportOptions = transportOptions
        }));

        var pullByDigest = await helmClient.PullAsync(new HelmPullRequest
        {
            ChartReference = $"oci://{registry.Authority}/team/builtins@{storedManifest.Digest}",
            Destination = digestPullDir
        });
        Assert.True(pullByDigest.Succeeded, pullByDigest.StandardError);

        var pulledByDigestPath = Path.Combine(digestPullDir, "builtins-1.2.3.tgz");
        Assert.True(File.Exists(pulledByDigestPath));
        Assert.Equal(sourceChartBytes, await File.ReadAllBytesAsync(pulledByDigestPath));
        Assert.Equal(sourceProvBytes, await File.ReadAllBytesAsync(pulledByDigestPath + ".prov"));

        var chartFromDigest = await HelmChartLoader.LoadAsync(pulledByDigestPath, CancellationToken.None);
        Assert.Equal(sourceChart.Name, chartFromDigest.Name);
        Assert.Equal(sourceChart.Version, chartFromDigest.Version);

        // 3. Tag listing returns the Helm-pushed tag.
        var tags = await ociClient.ListTagsAsync($"oci://{registry.Authority}/team/builtins");
        Assert.Equal(["1.2.3"], tags);
    }

    [HelmCliFact]
    public async Task HelmSharpPush_ToHelmCliPull_WithBearerAuthAndSemVerBuildMetadata_Interoperates()
    {
        var versionResult = await HelmCliRunner.GetVersionShortAsync(CancellationToken.None);
        Assert.True(versionResult.ExitCode == 0, $"helm version failed: {versionResult.Stderr}");

        await using var registry = LocalInteropRegistryServer.Start(
            authMode: LocalInteropAuthMode.Bearer,
            expectedUsername: "interop-user",
            expectedPassword: "interop-secret-password");

        // Create a chart archive with SemVer build metadata (+ -> _ tag normalization per Helm OCI rules).
        var chartTgzPath = Path.Combine(_tempDir, "semverapp-1.0.0+build.42.tgz");
        CreateCustomChartArchive(
            chartTgzPath,
            "semverapp",
            "apiVersion: v2\nname: semverapp\nversion: 1.0.0+build.42\nappVersion: \"2.0.0\"\ndescription: OCI interop test chart\n");
        var sourceChartBytes = await File.ReadAllBytesAsync(chartTgzPath);

        var credentialStore = new InMemoryRegistryCredentialStore();
        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        var helmClient = new HelmClient(new StaticHelmOptionsProvider(new HelmExecutionOptions
        {
            RegistryCredentialStore = credentialStore,
            RegistryConfigPath = Path.Combine(_tempDir, "helmsharp-registry-config.json"),
            OciRegistryTransportOptions = transportOptions
        }));

        // Authenticate and push with HelmClient (tag derived from Chart.yaml version: 1.0.0_build.42).
        var login = await helmClient.RegistryLoginAsync(registry.Authority, "interop-user", "interop-secret-password");
        Assert.True(login.Succeeded, login.StandardError);

        var push = await helmClient.PushAsync(chartTgzPath, $"oci://{registry.Authority}/team");
        Assert.True(push.Succeeded, push.StandardError);

        var storedManifest = registry.GetManifest("team/semverapp", "1.0.0_build.42");
        Assert.NotNull(storedManifest);
        Assert.Contains($"Pushed: oci://{registry.Authority}/team/semverapp:1.0.0_build.42", push.StandardOutput, StringComparison.Ordinal);
        Assert.Contains($"Digest: {storedManifest!.Digest}", push.StandardOutput, StringComparison.Ordinal);
        Assert.Contains($"Resolved: oci://{registry.Authority}/team/semverapp@{storedManifest.Digest}", push.StandardOutput, StringComparison.Ordinal);

        // Authenticate Helm CLI into an isolated HELM_CONFIG_HOME and pull using the SemVer version with '+'.
        using var helmHome = HelmCliRunner.CreateHome();
        var helmLogin = await HelmCliRunner.RegistryLoginPlainHttpAsync(
            registry.Authority,
            "interop-user",
            "interop-secret-password",
            helmHome,
            CancellationToken.None);
        Assert.True(helmLogin.ExitCode == 0, $"helm registry login failed: {helmLogin.Stderr}\n{helmLogin.Stdout}");

        var helmPullDir = Path.Combine(_tempDir, "helm-pulled-auth");
        Directory.CreateDirectory(helmPullDir);

        var helmPull = await HelmCliRunner.PullOciPlainHttpAsync(
            $"oci://{registry.Authority}/team/semverapp",
            helmPullDir,
            version: "1.0.0+build.42",
            CancellationToken.None,
            home: helmHome);
        Assert.True(
            helmPull.ExitCode == 0,
            $"helm ({versionResult.Stdout.Trim()}, declared oracle {DeclaredHelmOracleVersion}) authenticated pull failed: {helmPull.Stderr}\n{helmPull.Stdout}");

        var pulledPath = Path.Combine(helmPullDir, "semverapp-1.0.0+build.42.tgz");
        Assert.True(File.Exists(pulledPath), $"Expected Helm CLI to write {pulledPath}.");
        Assert.Equal(sourceChartBytes, await File.ReadAllBytesAsync(pulledPath));

        var loaded = await HelmChartLoader.LoadAsync(pulledPath, CancellationToken.None);
        Assert.Equal("semverapp", loaded.Name);
        Assert.Equal("1.0.0+build.42", loaded.Version);
        Assert.Equal("2.0.0", loaded.AppVersion);
        Assert.Equal("OCI interop test chart", loaded.Description);

        // Verify authenticated tag listing returns the normalized OCI tag.
        using var ociClient = new OciRegistryClient(transportOptions, credentialStore: credentialStore);
        var tags = await ociClient.ListTagsAsync($"oci://{registry.Authority}/team/semverapp");
        Assert.Equal(["1.0.0_build.42"], tags);
    }

    [Fact]
    public async Task HelmSharp_PushPullListTags_RoundTrip_PreservesBytesMetadataDigestAndOverwriteSemantics()
    {
        await using var registry = LocalInteropRegistryServer.Start();

        var v1Path = Path.Combine(_tempDir, "roundtrip-1.0.0.tgz");
        var v1ProvPath = v1Path + ".prov";
        CreateCustomChartArchive(
            v1Path,
            "roundtrip",
            "apiVersion: v2\nname: roundtrip\nversion: 1.0.0\nappVersion: \"1.0\"\ndescription: initial revision\n");
        var v1Bytes = await File.ReadAllBytesAsync(v1Path);
        var v1ProvBytes = "-----BEGIN PGP SIGNED MESSAGE-----\nv1-prov\n-----END PGP SIGNATURE-----\n"u8.ToArray();
        await File.WriteAllBytesAsync(v1ProvPath, v1ProvBytes);

        var v1UpdatedPath = Path.Combine(_tempDir, "roundtrip-1.0.0-updated.tgz");
        CreateCustomChartArchive(
            v1UpdatedPath,
            "roundtrip",
            "apiVersion: v2\nname: roundtrip\nversion: 1.0.0\nappVersion: \"1.1\"\ndescription: overwritten mutable tag\n");
        var v1UpdatedBytes = await File.ReadAllBytesAsync(v1UpdatedPath);

        var v2Path = Path.Combine(_tempDir, "roundtrip-2.0.0.tgz");
        CreateCustomChartArchive(
            v2Path,
            "roundtrip",
            "apiVersion: v2\nname: roundtrip\nversion: 2.0.0\nappVersion: \"2.0\"\ndescription: second tag\n");
        var v2Bytes = await File.ReadAllBytesAsync(v2Path);

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        var pullDir1 = Path.Combine(_tempDir, "pull-1");
        using var client = new OciRegistryClient(transportOptions, downloadDirectory: pullDir1);

        // 1. Initial push and digest verification.
        var push1 = await client.PushChartAsync($"oci://{registry.Authority}/team/roundtrip:1.0.0", v1Path);
        var manifest1 = registry.GetManifest("team/roundtrip", "1.0.0");
        Assert.NotNull(manifest1);
        Assert.Equal(manifest1!.Digest, push1.Digest);
        Assert.Equal($"oci://{registry.Authority}/team/roundtrip@{manifest1.Digest}", push1.ResolvedReference);
        Assert.True(push1.HasProvenance);

        // 2. Pull by tag and verify bytes, provenance, and metadata.
        var pulledV1 = await client.PullAsync($"oci://{registry.Authority}/team/roundtrip:1.0.0");
        Assert.Equal(v1Bytes, await File.ReadAllBytesAsync(pulledV1));
        Assert.Equal(v1ProvBytes, await File.ReadAllBytesAsync(pulledV1 + ".prov"));
        var loadedV1 = await HelmChartLoader.LoadAsync(pulledV1, CancellationToken.None);
        Assert.Equal("roundtrip", loadedV1.Name);
        Assert.Equal("1.0.0", loadedV1.Version);
        Assert.Equal("1.0", loadedV1.AppVersion);
        Assert.Equal("initial revision", loadedV1.Description);

        // 3. Push second version and verify deterministic tag listing.
        var push2 = await client.PushChartAsync($"oci://{registry.Authority}/team/roundtrip:2.0.0", v2Path);
        Assert.Equal(registry.GetManifest("team/roundtrip", "2.0.0")!.Digest, push2.Digest);
        Assert.Equal(["1.0.0", "2.0.0"], await client.ListTagsAsync($"oci://{registry.Authority}/team/roundtrip"));

        // 4. Overwrite mutable tag 1.0.0 in place; tag pull sees updated artifact while original digest remains immutable.
        var push1Updated = await client.PushChartAsync($"oci://{registry.Authority}/team/roundtrip:1.0.0", v1UpdatedPath);
        Assert.NotEqual(push1.Digest, push1Updated.Digest);
        Assert.Equal(registry.GetManifest("team/roundtrip", "1.0.0")!.Digest, push1Updated.Digest);

        var pullDirUpdated = Path.Combine(_tempDir, "pull-updated");
        using var updatedClient = new OciRegistryClient(transportOptions, downloadDirectory: pullDirUpdated);
        var pulledUpdatedTag = await updatedClient.PullAsync($"oci://{registry.Authority}/team/roundtrip:1.0.0");
        Assert.Equal(v1UpdatedBytes, await File.ReadAllBytesAsync(pulledUpdatedTag));
        var loadedUpdated = await HelmChartLoader.LoadAsync(pulledUpdatedTag, CancellationToken.None);
        Assert.Equal("1.1", loadedUpdated.AppVersion);
        Assert.Equal("overwritten mutable tag", loadedUpdated.Description);

        var pullDirImmutable = Path.Combine(_tempDir, "pull-immutable");
        using var immutableClient = new OciRegistryClient(transportOptions, downloadDirectory: pullDirImmutable);
        var pulledOriginalDigest = await immutableClient.PullAsync(push1.ResolvedReference);
        Assert.Equal(v1Bytes, await File.ReadAllBytesAsync(pulledOriginalDigest));
        Assert.Equal(v1ProvBytes, await File.ReadAllBytesAsync(pulledOriginalDigest + ".prov"));

        // 5. Pull second version by digest and verify bytes.
        var pullDirV2 = Path.Combine(_tempDir, "pull-v2");
        using var v2Client = new OciRegistryClient(transportOptions, downloadDirectory: pullDirV2);
        var pulledV2 = await v2Client.PullAsync(push2.ResolvedReference);
        Assert.Equal(v2Bytes, await File.ReadAllBytesAsync(pulledV2));

        // 6. Immutable-tag registry rejection (409 Conflict) fails explicitly without mutating stored manifest.
        registry.RejectOverwriteWithConflict = true;
        var conflictEx = await Assert.ThrowsAsync<OciRegistryException>(() =>
            client.PushChartAsync($"oci://{registry.Authority}/team/roundtrip:1.0.0", v1Path));
        Assert.Equal(OciRegistryErrorKind.Conflict, conflictEx.Kind);
        Assert.Equal(HttpStatusCode.Conflict, conflictEx.StatusCode);
        Assert.Equal(push1Updated.Digest, registry.GetManifest("team/roundtrip", "1.0.0")!.Digest);
    }

    [Fact]
    public async Task OciInterop_DeclaredLimitations_RejectUnsupportedMediaTypesAndReferences()
    {
        await using var registry = LocalInteropRegistryServer.Start();

        // Publish an OCI Image Index (multi-artifact manifest) and a Docker v2 schema 2 manifest.
        var imageIndexBytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 2,
            mediaType = "application/vnd.oci.image.index.v1+json",
            manifests = Array.Empty<object>()
        });
        registry.StoreRawManifest("team/indexchart", "1.0.0", imageIndexBytes, "application/vnd.oci.image.index.v1+json");

        var dockerManifestBytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 2,
            mediaType = "application/vnd.docker.distribution.manifest.v2+json",
            config = new { mediaType = OciChartContentValidator.ConfigType, digest = "sha256:" + new string('a', 64), size = 2 },
            layers = new[] { new { mediaType = OciChartContentValidator.ChartType, digest = "sha256:" + new string('b', 64), size = 2 } }
        });
        registry.StoreRawManifest("team/dockerchart", "1.0.0", dockerManifestBytes, "application/vnd.docker.distribution.manifest.v2+json");

        var transportOptions = new OciRegistryTransportOptions { AllowPlainHttp = true, UseProxy = false };
        using var client = new OciRegistryClient(transportOptions, downloadDirectory: Path.Combine(_tempDir, "unsupported-pulls"));

        // Unsupported manifest media types are rejected explicitly.
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.PullAsync($"oci://{registry.Authority}/team/indexchart:1.0.0"));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            client.PullAsync($"oci://{registry.Authority}/team/dockerchart:1.0.0"));

        // Unsupported reference forms fail before any network I/O:
        // - digest target on push
        // - uppercase repository path
        // - combined tag + digest on pull
        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.PushChartAsync($"oci://{registry.Authority}/team/builtins@sha256:{new string('0', 64)}", FixtureChartPath));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.PushChartAsync($"oci://{registry.Authority}/Team/builtins:1.2.3", FixtureChartPath));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.PullAsync($"oci://{registry.Authority}/team/builtins:1.2.3@sha256:{new string('0', 64)}"));

        // Registry 415 Unsupported Media Type on manifest PUT maps to OciRegistryErrorKind.UnsupportedMediaType.
        registry.RejectWithUnsupportedMediaType = true;
        var unsupportedEx = await Assert.ThrowsAsync<OciRegistryException>(() =>
            client.PushChartAsync($"oci://{registry.Authority}/team/builtins:1.2.3", FixtureChartPath));
        Assert.Equal(OciRegistryErrorKind.UnsupportedMediaType, unsupportedEx.Kind);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupportedEx.StatusCode);
    }

    private static string Sha256Digest(byte[] data)
        => "sha256:" + Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private static void CreateCustomChartArchive(string outputPath, string chartDirName, string chartYamlContent)
    {
        using var fileStream = File.Create(outputPath);
        using var gzip = new GZipStream(fileStream, CompressionLevel.Optimal, leaveOpen: true);
        using var tar = new TarWriter(gzip, TarEntryFormat.Ustar, leaveOpen: true);

        var chartYamlBytes = Encoding.UTF8.GetBytes(chartYamlContent);
        var entry = new UstarTarEntry(TarEntryType.RegularFile, $"{chartDirName}/Chart.yaml")
        {
            DataStream = new MemoryStream(chartYamlBytes, writable: false)
        };
        tar.WriteEntry(entry);
    }

    private sealed class StaticHelmOptionsProvider(HelmExecutionOptions options) : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(options);
    }

    private enum LocalInteropAuthMode
    {
        None,
        Basic,
        Bearer
    }

    private sealed record StoredManifest(byte[] Bytes, string Digest, string ContentType);

    private sealed class LocalInteropRegistryServer : IAsyncDisposable
    {
        private readonly HttpListener _listener;
        private readonly CancellationTokenSource _shutdown = new();
        private readonly Task _loopTask;
        private readonly LocalInteropAuthMode _authMode;
        private readonly string? _expectedUsername;
        private readonly string? _expectedPassword;
        private readonly string _bearerToken = "interop-bearer-token-67890";
        private readonly ConcurrentDictionary<string, byte[]> _blobs = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, MemoryStream> _uploads = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<(string Repo, string Reference), StoredManifest> _manifests = new();
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _tagsByRepo = new(StringComparer.Ordinal);

        private LocalInteropRegistryServer(
            HttpListener listener,
            int port,
            LocalInteropAuthMode authMode,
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
        public bool RejectOverwriteWithConflict { get; set; }
        public bool RejectWithUnsupportedMediaType { get; set; }

        public static LocalInteropRegistryServer Start(
            LocalInteropAuthMode authMode = LocalInteropAuthMode.None,
            string? expectedUsername = null,
            string? expectedPassword = null)
        {
            var port = GetAvailableLoopbackPort();
            var listener = new HttpListener();
            listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            listener.Start();
            return new LocalInteropRegistryServer(listener, port, authMode, expectedUsername, expectedPassword);
        }

        public StoredManifest? GetManifest(string repository, string reference)
            => _manifests.TryGetValue((repository, reference), out var manifest) ? manifest : null;

        public void StoreRawManifest(string repository, string reference, byte[] bytes, string contentType)
        {
            var digest = Sha256Digest(bytes);
            var stored = new StoredManifest(bytes, digest, contentType);
            _manifests[(repository, reference)] = stored;
            _manifests[(repository, digest)] = stored;
            if (!reference.StartsWith("sha256:", StringComparison.Ordinal))
            {
                var repoTags = _tagsByRepo.GetOrAdd(repository, _ => new ConcurrentDictionary<string, byte>(StringComparer.Ordinal));
                repoTags[reference] = 0;
            }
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
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (HttpListenerException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }

                try
                {
                    await HandleRequestAsync(context, cancellationToken);
                }
                catch
                {
                    try
                    {
                        context.Response.StatusCode = 500;
                        CloseEmptyResponse(context.Response);
                    }
                    catch { /* Best-effort error close. */ }
                }
            }
        }

        private async Task HandleRequestAsync(HttpListenerContext context, CancellationToken cancellationToken)
        {
            var request = context.Request;
            var response = context.Response;
            var path = request.Url?.AbsolutePath ?? "/";

            // Bearer token endpoint.
            if (string.Equals(path, "/token", StringComparison.Ordinal))
            {
                if (!VerifyBasicHeader(request.Headers["Authorization"]))
                {
                    response.StatusCode = 401;
                    CloseEmptyResponse(response);
                    return;
                }

                var payload = JsonSerializer.SerializeToUtf8Bytes(new
                {
                    token = _bearerToken,
                    access_token = _bearerToken
                });
                response.StatusCode = 200;
                response.ContentType = "application/json";
                response.ContentLength64 = payload.Length;
                await response.OutputStream.WriteAsync(payload, cancellationToken);
                response.Close();
                return;
            }

            // Auth check for /v2/ endpoints.
            if (!IsAuthorized(request.Headers["Authorization"]))
            {
                response.StatusCode = 401;
                response.Headers["Docker-Distribution-Api-Version"] = "registry/2.0";
                response.Headers["WWW-Authenticate"] = _authMode == LocalInteropAuthMode.Bearer
                    ? $"Bearer realm=\"http://{Authority}/token\",service=\"local-interop-registry\""
                    : "Basic realm=\"local-interop-registry\"";
                CloseEmptyResponse(response);
                return;
            }

            if (string.Equals(path, "/v2/", StringComparison.Ordinal) || string.Equals(path, "/v2", StringComparison.Ordinal))
            {
                response.StatusCode = 200;
                response.Headers["Docker-Distribution-Api-Version"] = "registry/2.0";
                CloseEmptyResponse(response);
                return;
            }

            if (!path.StartsWith("/v2/", StringComparison.Ordinal))
            {
                response.StatusCode = 404;
                CloseEmptyResponse(response);
                return;
            }

            var remainder = path["/v2/".Length..];

            // Tag listing: GET /v2/{repo}/tags/list
            const string tagsListSuffix = "/tags/list";
            if (remainder.EndsWith(tagsListSuffix, StringComparison.Ordinal) &&
                string.Equals(request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
            {
                var repo = remainder[..^tagsListSuffix.Length];
                var tags = _tagsByRepo.TryGetValue(repo, out var set)
                    ? set.Keys.OrderBy(static t => t, StringComparer.Ordinal).ToArray()
                    : Array.Empty<string>();
                var payload = JsonSerializer.SerializeToUtf8Bytes(new { name = repo, tags });
                response.StatusCode = 200;
                response.ContentType = "application/json";
                response.ContentLength64 = payload.Length;
                await response.OutputStream.WriteAsync(payload, cancellationToken);
                response.Close();
                return;
            }

            // Blob uploads: POST /v2/{repo}/blobs/uploads/, PATCH/PUT /v2/{repo}/blobs/uploads/{uuid}
            var uploadsIndex = remainder.IndexOf("/blobs/uploads", StringComparison.Ordinal);
            if (uploadsIndex > 0)
            {
                await HandleBlobUploadAsync(request, response, remainder, uploadsIndex, cancellationToken);
                return;
            }

            // Blobs: HEAD/GET /v2/{repo}/blobs/{digest}
            var blobsIndex = remainder.IndexOf("/blobs/", StringComparison.Ordinal);
            if (blobsIndex > 0)
            {
                var digest = remainder[(blobsIndex + "/blobs/".Length)..];
                if (!_blobs.TryGetValue(digest, out var blobBytes))
                {
                    response.StatusCode = 404;
                    CloseEmptyResponse(response);
                    return;
                }

                response.StatusCode = 200;
                response.ContentType = "application/octet-stream";
                response.Headers["Docker-Content-Digest"] = digest;
                response.ContentLength64 = blobBytes.Length;
                if (!string.Equals(request.HttpMethod, "HEAD", StringComparison.OrdinalIgnoreCase))
                {
                    await response.OutputStream.WriteAsync(blobBytes, cancellationToken);
                }
                else
                {
                    response.SendChunked = false;
                }
                response.Close();
                return;
            }

            // Manifests: PUT/GET/HEAD /v2/{repo}/manifests/{reference}
            var manifestsIndex = remainder.IndexOf("/manifests/", StringComparison.Ordinal);
            if (manifestsIndex > 0)
            {
                var repo = remainder[..manifestsIndex];
                var reference = remainder[(manifestsIndex + "/manifests/".Length)..];

                if (string.Equals(request.HttpMethod, "PUT", StringComparison.OrdinalIgnoreCase))
                {
                    if (RejectWithUnsupportedMediaType)
                    {
                        response.StatusCode = 415;
                        CloseEmptyResponse(response);
                        return;
                    }

                    if (RejectOverwriteWithConflict && _manifests.ContainsKey((repo, reference)))
                    {
                        response.StatusCode = 409;
                        CloseEmptyResponse(response);
                        return;
                    }

                    using var ms = new MemoryStream();
                    await request.InputStream.CopyToAsync(ms, cancellationToken);
                    var manifestBytes = ms.ToArray();
                    var digest = Sha256Digest(manifestBytes);
                    var contentType = request.ContentType ?? OciChartContentValidator.ManifestType;
                    var semi = contentType.IndexOf(';');
                    if (semi >= 0)
                        contentType = contentType[..semi].Trim();

                    var stored = new StoredManifest(manifestBytes, digest, contentType);
                    _manifests[(repo, reference)] = stored;
                    _manifests[(repo, digest)] = stored;
                    if (!reference.StartsWith("sha256:", StringComparison.Ordinal))
                    {
                        var repoTags = _tagsByRepo.GetOrAdd(repo, _ => new ConcurrentDictionary<string, byte>(StringComparer.Ordinal));
                        repoTags[reference] = 0;
                    }

                    response.StatusCode = 201;
                    response.Headers["Docker-Content-Digest"] = digest;
                    response.Headers["Location"] = $"/v2/{repo}/manifests/{digest}";
                    CloseEmptyResponse(response);
                    return;
                }

                if (!_manifests.TryGetValue((repo, reference), out var existing))
                {
                    response.StatusCode = 404;
                    CloseEmptyResponse(response);
                    return;
                }

                response.StatusCode = 200;
                response.ContentType = existing.ContentType;
                response.Headers["Docker-Content-Digest"] = existing.Digest;
                response.ContentLength64 = existing.Bytes.Length;
                if (!string.Equals(request.HttpMethod, "HEAD", StringComparison.OrdinalIgnoreCase))
                {
                    await response.OutputStream.WriteAsync(existing.Bytes, cancellationToken);
                }
                else
                {
                    response.SendChunked = false;
                }
                response.Close();
                return;
            }

            response.StatusCode = 404;
            CloseEmptyResponse(response);
        }

        private async Task HandleBlobUploadAsync(
            HttpListenerRequest request,
            HttpListenerResponse response,
            string remainder,
            int uploadsIndex,
            CancellationToken cancellationToken)
        {
            var repo = remainder[..uploadsIndex];
            var afterUploads = remainder[(uploadsIndex + "/blobs/uploads".Length)..].Trim('/');

            if (string.Equals(request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
            {
                var queryDigest = request.QueryString["digest"];
                if (!string.IsNullOrEmpty(queryDigest))
                {
                    using var ms = new MemoryStream();
                    await request.InputStream.CopyToAsync(ms, cancellationToken);
                    var bytes = ms.ToArray();
                    if (!string.Equals(Sha256Digest(bytes), queryDigest, StringComparison.Ordinal))
                    {
                        response.StatusCode = 400;
                        CloseEmptyResponse(response);
                        return;
                    }

                    _blobs[queryDigest] = bytes;
                    response.StatusCode = 201;
                    response.Headers["Docker-Content-Digest"] = queryDigest;
                    response.Headers["Location"] = $"/v2/{repo}/blobs/{queryDigest}";
                    CloseEmptyResponse(response);
                    return;
                }

                var uploadId = Guid.NewGuid().ToString("N");
                _uploads[uploadId] = new MemoryStream();
                response.StatusCode = 202;
                response.Headers["Location"] = $"/v2/{repo}/blobs/uploads/{uploadId}";
                response.Headers["Docker-Upload-UUID"] = uploadId;
                response.Headers["Range"] = "0-0";
                CloseEmptyResponse(response);
                return;
            }

            if (string.Equals(request.HttpMethod, "PATCH", StringComparison.OrdinalIgnoreCase))
            {
                if (!_uploads.TryGetValue(afterUploads, out var buffer))
                {
                    response.StatusCode = 404;
                    CloseEmptyResponse(response);
                    return;
                }

                await request.InputStream.CopyToAsync(buffer, cancellationToken);
                response.StatusCode = 202;
                response.Headers["Location"] = $"/v2/{repo}/blobs/uploads/{afterUploads}";
                response.Headers["Docker-Upload-UUID"] = afterUploads;
                response.Headers["Range"] = $"0-{Math.Max(0, buffer.Length - 1)}";
                CloseEmptyResponse(response);
                return;
            }

            if (string.Equals(request.HttpMethod, "PUT", StringComparison.OrdinalIgnoreCase))
            {
                if (!_uploads.TryRemove(afterUploads, out var buffer))
                {
                    response.StatusCode = 404;
                    CloseEmptyResponse(response);
                    return;
                }

                await using (buffer)
                {
                    await request.InputStream.CopyToAsync(buffer, cancellationToken);
                    var bytes = buffer.ToArray();
                    var digest = request.QueryString["digest"];
                    if (string.IsNullOrEmpty(digest) || !string.Equals(Sha256Digest(bytes), digest, StringComparison.Ordinal))
                    {
                        response.StatusCode = 400;
                        CloseEmptyResponse(response);
                        return;
                    }

                    _blobs[digest] = bytes;
                    response.StatusCode = 201;
                    response.Headers["Docker-Content-Digest"] = digest;
                    response.Headers["Location"] = $"/v2/{repo}/blobs/{digest}";
                    CloseEmptyResponse(response);
                    return;
                }
            }

            response.StatusCode = 405;
            CloseEmptyResponse(response);
        }

        private bool IsAuthorized(string? authorizationHeader)
        {
            return _authMode switch
            {
                LocalInteropAuthMode.None => true,
                LocalInteropAuthMode.Basic => VerifyBasicHeader(authorizationHeader),
                LocalInteropAuthMode.Bearer => string.Equals(authorizationHeader, $"Bearer {_bearerToken}", StringComparison.Ordinal),
                _ => false
            };
        }

        private bool VerifyBasicHeader(string? authorizationHeader)
        {
            if (_expectedUsername is null)
                return true;

            if (string.IsNullOrWhiteSpace(authorizationHeader) ||
                !authorizationHeader.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var expected = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_expectedUsername}:{_expectedPassword}"));
            return string.Equals(authorizationHeader["Basic ".Length..].Trim(), expected, StringComparison.Ordinal);
        }

        private static void CloseEmptyResponse(HttpListenerResponse response)
        {
            // Explicitly disable chunked transfer encoding on empty responses so Go's net/http
            // client in Helm CLI never receives a stray "0\r\n\r\n" terminator on keep-alive reuse.
            response.SendChunked = false;
            response.ContentLength64 = 0;
            response.Close();
        }

        private static int GetAvailableLoopbackPort()
        {
            using var socket = new TcpListener(IPAddress.Loopback, 0);
            socket.Start();
            return ((IPEndPoint)socket.LocalEndpoint).Port;
        }

        public async ValueTask DisposeAsync()
        {
            _shutdown.Cancel();
            try { _listener.Stop(); } catch { /* Ignore shutdown race. */ }
            try { _listener.Close(); } catch { /* Ignore shutdown race. */ }
            try { await _loopTask; } catch { /* Ignore shutdown cancellation. */ }
            _shutdown.Dispose();
        }
    }
}
