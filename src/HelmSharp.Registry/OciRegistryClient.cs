using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace HelmSharp.Registry;

/// <summary>
/// Validated OCI chart registry client implementing <see cref="IOciRegistryClient"/>
/// on top of <see cref="OciRegistryTransport"/> and <see cref="OciChartContentValidator"/>.
/// </summary>
public sealed class OciRegistryClient : IOciRegistryClient, IDisposable
{
    private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();

    private readonly OciRegistryTransport _transport;
    private readonly IRegistryCredentialStore? _credentialStore;
    private readonly string? _downloadDirectory;
    private readonly bool _ownsTransport;
    private bool _disposed;

    /// <summary>
    /// Creates an OCI registry client with an internally managed <see cref="OciRegistryTransport"/>.
    /// </summary>
    /// <param name="transportOptions">Optional transport policy options (TLS, custom CA, mTLS, proxy, plain HTTP, redirects, timeouts).</param>
    /// <param name="credentialStore">Optional writable credential store used for login/logout and credential resolution.</param>
    /// <param name="downloadDirectory">Optional destination directory for <see cref="PullAsync"/>. Defaults to the current working directory.</param>
    public OciRegistryClient(
        OciRegistryTransportOptions? transportOptions = null,
        IRegistryCredentialStore? credentialStore = null,
        string? downloadDirectory = null)
    {
        var resolver = new RegistryCredentialResolver(credentialStore ?? (IRegistryCredentialProvider)new DefaultRegistryCredentialProvider());
        _transport = new OciRegistryTransport(resolver, transportOptions);
        _credentialStore = credentialStore;
        _downloadDirectory = downloadDirectory;
        _ownsTransport = true;
    }

    /// <summary>
    /// Creates an OCI registry client using a caller-owned <see cref="OciRegistryTransport"/>.
    /// </summary>
    /// <param name="transport">Preconfigured OCI HTTP transport.</param>
    /// <param name="credentialStore">Optional writable credential store used for <see cref="LoginAsync"/> and <see cref="LogoutAsync"/>.</param>
    /// <param name="downloadDirectory">Optional destination directory for <see cref="PullAsync"/>. Defaults to the current working directory.</param>
    public OciRegistryClient(
        OciRegistryTransport transport,
        IRegistryCredentialStore? credentialStore = null,
        string? downloadDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(transport);
        _transport = transport;
        _credentialStore = credentialStore;
        _downloadDirectory = downloadDirectory;
        _ownsTransport = false;
    }

    internal OciRegistryClient(
        HttpMessageHandler httpMessageHandler,
        OciRegistryTransportOptions? transportOptions = null,
        IRegistryCredentialProvider? credentialProvider = null,
        string? downloadDirectory = null,
        bool disposeHandler = false)
    {
        ArgumentNullException.ThrowIfNull(httpMessageHandler);
        var resolver = new RegistryCredentialResolver(credentialProvider ?? new DefaultRegistryCredentialProvider());
        _transport = new OciRegistryTransport(httpMessageHandler, resolver, transportOptions, disposeHandler);
        _credentialStore = credentialProvider as IRegistryCredentialStore;
        _downloadDirectory = downloadDirectory;
        _ownsTransport = true;
    }

    internal OciRegistryClient(
        OciRegistryTransportOptions? transportOptions,
        IRegistryCredentialProvider? credentialProvider,
        string? downloadDirectory)
    {
        var resolver = new RegistryCredentialResolver(credentialProvider ?? new DefaultRegistryCredentialProvider());
        _transport = new OciRegistryTransport(resolver, transportOptions);
        _credentialStore = credentialProvider as IRegistryCredentialStore;
        _downloadDirectory = downloadDirectory;
        _ownsTransport = true;
    }

    /// <inheritdoc />
    public async Task LoginAsync(
        string server,
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        var store = _credentialStore ?? new SecureRegistryCredentialStore();
        await store.SetAsync(server, new RegistryCredential(username, password), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task LogoutAsync(string server, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        var store = _credentialStore ?? new SecureRegistryCredentialStore();
        await store.RemoveAsync(server, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Pulls and validates a Helm OCI chart reference (tag or digest) and stages the verified
    /// <c>.tgz</c> archive atomically into the configured download directory (or current directory).
    /// </summary>
    public async Task<string> PullAsync(string reference, CancellationToken cancellationToken = default)
    {
        var pulled = await PullContentAsync(
            reference,
            version: null,
            explicitCredential: null,
            maxChartBytes: null,
            validateChartCompressedSize: null,
            cancellationToken).ConfigureAwait(false);

        var destination = Path.GetFullPath(string.IsNullOrWhiteSpace(_downloadDirectory)
            ? Directory.GetCurrentDirectory()
            : _downloadDirectory);
        Directory.CreateDirectory(destination);

        var fileName = BuildSafeArchiveFileName(pulled.Name, pulled.Version);
        var archivePath = ResolveSafeArchivePath(destination, fileName);
        var provenancePath = pulled.Provenance is null
            ? null
            : ResolveSafeArchivePath(destination, fileName + ".prov");

        await StageChartFilesAtomicallyAsync(
            archivePath,
            pulled.ChartArchive,
            provenancePath,
            pulled.Provenance,
            cancellationToken).ConfigureAwait(false);

        return archivePath;
    }

    /// <inheritdoc />
    public async Task PushAsync(string reference, string chartTgzPath, CancellationToken cancellationToken = default)
        => _ = await PushChartAsync(reference, chartTgzPath, cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Uploads the Helm OCI chart config, chart archive layer (and optional sibling <c>.tgz.prov</c>
    /// provenance layer), and OCI image manifest, returning the registry-acknowledged manifest digest
    /// and resolved digest reference.
    /// </summary>
    /// <remarks>
    /// Blob uploads are idempotent by content digest: existing blobs verified via <c>HEAD</c> are reused
    /// without re-uploading. Manifest publication uses <c>PUT</c> to the target tag, updating mutable tags
    /// on registries that permit replacement and failing explicitly on immutable-tag conflicts (for example,
    /// HTTP 409) or unacknowledged responses.
    /// </remarks>
    public async Task<OciChartPushResult> PushChartAsync(
        string reference,
        string chartTgzPath,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(chartTgzPath);
        cancellationToken.ThrowIfCancellationRequested();

        var parsed = ParsePushReference(reference);
        if (!File.Exists(chartTgzPath))
            throw new FileNotFoundException($"Chart archive not found: {chartTgzPath}", chartTgzPath);

        var chartBytes = await ReadBoundedFileAsync(chartTgzPath, OciChartContentValidator.ChartLimit, cancellationToken).ConfigureAwait(false);
        var (chartName, chartVersion, configBytes) = ReadChartMetadataFromArchive(chartBytes);

        byte[]? provenanceBytes = null;
        var provenancePath = chartTgzPath + ".prov";
        if (File.Exists(provenancePath))
        {
            provenanceBytes = await ReadBoundedFileAsync(provenancePath, OciChartContentValidator.MetadataLimit, cancellationToken).ConfigureAwait(false);
        }

        return await PushContentAsync(
            parsed,
            chartBytes,
            configBytes,
            chartName,
            chartVersion,
            provenanceBytes,
            explicitCredential: null,
            maxChartBytes: OciChartContentValidator.ChartLimit,
            cancellationToken).ConfigureAwait(false);
    }

    internal Task<OciChartPushResult> PushContentAsync(
        string reference,
        byte[] chartArchiveBytes,
        byte[] configBytes,
        string chartName,
        string chartVersion,
        byte[]? provenanceBytes = null,
        RegistryCredential? explicitCredential = null,
        long? maxChartBytes = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(reference);
        cancellationToken.ThrowIfCancellationRequested();

        var parsed = ParsePushReference(reference);
        return PushContentAsync(
            parsed,
            chartArchiveBytes,
            configBytes,
            chartName,
            chartVersion,
            provenanceBytes,
            explicitCredential,
            maxChartBytes,
            cancellationToken);
    }

    private async Task<OciChartPushResult> PushContentAsync(
        OciChartReference parsed,
        byte[] chartArchiveBytes,
        byte[] configBytes,
        string chartName,
        string chartVersion,
        byte[]? provenanceBytes,
        RegistryCredential? explicitCredential,
        long? maxChartBytes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chartArchiveBytes);
        ArgumentNullException.ThrowIfNull(configBytes);
        ArgumentException.ThrowIfNullOrWhiteSpace(chartName);
        ArgumentException.ThrowIfNullOrWhiteSpace(chartVersion);

        var effectiveChartLimit = maxChartBytes ?? OciChartContentValidator.ChartLimit;
        if (effectiveChartLimit <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxChartBytes), "Maximum chart size must be positive.");

        if (chartArchiveBytes.Length == 0 || chartArchiveBytes.LongLength > effectiveChartLimit)
            throw new InvalidDataException("Invalid or oversized Helm OCI chart archive.");
        if (configBytes.Length == 0 || configBytes.LongLength > OciChartContentValidator.MetadataLimit)
            throw new InvalidDataException("Invalid or oversized Helm OCI config.");
        if (provenanceBytes is not null && (provenanceBytes.Length == 0 || provenanceBytes.LongLength > OciChartContentValidator.MetadataLimit))
            throw new InvalidDataException("Invalid or oversized Helm OCI provenance.");

        var (parsedName, parsedVersion) = OciChartContentValidator.ParseConfig(configBytes);
        if (!string.Equals(parsedName, chartName, StringComparison.Ordinal) ||
            !string.Equals(parsedVersion, chartVersion, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Helm OCI config metadata does not match the chart name or version.");
        }

        _ = BuildSafeArchiveFileName(chartName, chartVersion);

        var targetTag = parsed.Tag ?? OciChartReference.NormalizeVersion(chartVersion);

        var configDigest = ComputeSha256Digest(configBytes);
        var chartDigest = ComputeSha256Digest(chartArchiveBytes);
        var provenanceDigest = provenanceBytes is null ? null : ComputeSha256Digest(provenanceBytes);

        await UploadBlobIfMissingAsync(
            parsed.Registry,
            parsed.Repository,
            configBytes,
            configDigest,
            explicitCredential,
            cancellationToken).ConfigureAwait(false);

        await UploadBlobIfMissingAsync(
            parsed.Registry,
            parsed.Repository,
            chartArchiveBytes,
            chartDigest,
            explicitCredential,
            cancellationToken).ConfigureAwait(false);

        if (provenanceBytes is not null && provenanceDigest is not null)
        {
            await UploadBlobIfMissingAsync(
                parsed.Registry,
                parsed.Repository,
                provenanceBytes,
                provenanceDigest,
                explicitCredential,
                cancellationToken).ConfigureAwait(false);
        }

        var manifestBytes = BuildManifestBytes(
            configDigest,
            configBytes.LongLength,
            chartDigest,
            chartArchiveBytes.LongLength,
            provenanceDigest,
            provenanceBytes?.LongLength);
        var manifestDigest = ComputeSha256Digest(manifestBytes);

        var manifestRequest = new OciRegistryRequest(
            HttpMethod.Put,
            parsed.Registry,
            $"/v2/{parsed.Repository}/manifests/{targetTag}")
        {
            ContentFactory = () => CreateBytesContent(manifestBytes, OciChartContentValidator.ManifestType),
            ExplicitCredential = explicitCredential,
            MaxResponseBytes = OciChartContentValidator.MetadataLimit
        };

        using (var manifestResponse = await _transport.SendAsync(manifestRequest, cancellationToken).ConfigureAwait(false))
        {
            if (manifestResponse.StatusCode is not (HttpStatusCode.Created or HttpStatusCode.OK))
            {
                throw new OciRegistryException(
                    OciRegistryErrorKind.Unknown,
                    $"OCI registry did not acknowledge manifest publication (HTTP {(int)manifestResponse.StatusCode}).",
                    manifestResponse.StatusCode);
            }

            if (!string.IsNullOrEmpty(manifestResponse.Digest) &&
                !string.Equals(manifestResponse.Digest, manifestDigest, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("OCI registry acknowledged a different manifest digest than uploaded.");
            }
        }

        var publishedReference = $"oci://{parsed.Registry}/{parsed.Repository}:{targetTag}";
        var resolvedReference = $"oci://{parsed.Registry}/{parsed.Repository}@{manifestDigest}";
        return new OciChartPushResult(
            publishedReference,
            manifestDigest,
            resolvedReference,
            chartName,
            chartVersion,
            provenanceBytes is not null);
    }

    private async Task UploadBlobIfMissingAsync(
        string registry,
        string repository,
        byte[] blobBytes,
        string digest,
        RegistryCredential? explicitCredential,
        CancellationToken cancellationToken)
    {
        var headRequest = new OciRegistryRequest(
            HttpMethod.Head,
            registry,
            $"/v2/{repository}/blobs/{digest}")
        {
            ExplicitCredential = explicitCredential,
            MaxResponseBytes = Math.Max(OciChartContentValidator.MetadataLimit, blobBytes.LongLength)
        };

        try
        {
            using var headResponse = await _transport.SendAsync(headRequest, cancellationToken).ConfigureAwait(false);
            if (headResponse.StatusCode == HttpStatusCode.OK)
                return;
        }
        catch (OciRegistryException ex) when (ex.Kind == OciRegistryErrorKind.NotFound)
        {
            // Blob is absent; proceed to upload.
        }

        var uploadInitPath = $"/v2/{repository}/blobs/uploads/";
        var initRequest = new OciRegistryRequest(
            HttpMethod.Post,
            registry,
            uploadInitPath)
        {
            ExplicitCredential = explicitCredential,
            MaxResponseBytes = OciChartContentValidator.MetadataLimit
        };

        string uploadPathAndQuery;
        using (var initResponse = await _transport.SendAsync(initRequest, cancellationToken).ConfigureAwait(false))
        {
            if (initResponse.StatusCode == HttpStatusCode.Created)
            {
                if (!string.IsNullOrEmpty(initResponse.Digest) &&
                    !string.Equals(initResponse.Digest, digest, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("OCI registry acknowledged a different blob digest than uploaded.");
                }

                return;
            }

            if (initResponse.StatusCode != HttpStatusCode.Accepted)
            {
                throw new OciRegistryException(
                    OciRegistryErrorKind.Unknown,
                    $"OCI registry did not accept blob upload initiation (HTTP {(int)initResponse.StatusCode}).",
                    initResponse.StatusCode);
            }

            if (initResponse.Location is null)
            {
                throw new OciRegistryException(
                    OciRegistryErrorKind.Unknown,
                    "OCI registry blob upload response did not include a Location header.",
                    initResponse.StatusCode);
            }

            uploadPathAndQuery = ResolveUploadLocation(registry, uploadInitPath, initResponse.Location, digest, initResponse.StatusCode);
        }

        var putRequest = new OciRegistryRequest(
            HttpMethod.Put,
            registry,
            uploadPathAndQuery)
        {
            ContentFactory = () => CreateBytesContent(blobBytes, "application/octet-stream"),
            ExplicitCredential = explicitCredential,
            MaxResponseBytes = OciChartContentValidator.MetadataLimit
        };

        using var putResponse = await _transport.SendAsync(putRequest, cancellationToken).ConfigureAwait(false);
        if (putResponse.StatusCode != HttpStatusCode.Created)
        {
            throw new OciRegistryException(
                OciRegistryErrorKind.Unknown,
                $"OCI registry did not acknowledge blob upload completion (HTTP {(int)putResponse.StatusCode}).",
                putResponse.StatusCode);
        }

        if (!string.IsNullOrEmpty(putResponse.Digest) &&
            !string.Equals(putResponse.Digest, digest, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("OCI registry acknowledged a different blob digest than uploaded.");
        }
    }

    private string ResolveUploadLocation(
        string registry,
        string uploadInitPath,
        Uri location,
        string digest,
        HttpStatusCode statusCode)
    {
        var scheme = _transport.AllowPlainHttp ? Uri.UriSchemeHttp : Uri.UriSchemeHttps;
        var originUri = new Uri($"{scheme}://{registry}{uploadInitPath}", UriKind.Absolute);

        Uri resolvedUri;
        if (location.IsAbsoluteUri)
        {
            resolvedUri = location;
        }
        else if (!Uri.TryCreate(originUri, location, out resolvedUri!))
        {
            throw new OciRegistryException(
                OciRegistryErrorKind.RedirectFailed,
                "OCI registry blob upload returned an invalid Location header.",
                statusCode);
        }

        if (!string.Equals(resolvedUri.Scheme, originUri.Scheme, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(resolvedUri.IdnHost, originUri.IdnHost, StringComparison.OrdinalIgnoreCase) ||
            resolvedUri.Port != originUri.Port ||
            resolvedUri.UserInfo.Length != 0 ||
            resolvedUri.Fragment.Length != 0)
        {
            throw new OciRegistryException(
                OciRegistryErrorKind.RedirectFailed,
                "OCI registry blob upload Location targeted a disallowed origin or scheme.",
                statusCode);
        }

        var pathAndQuery = resolvedUri.PathAndQuery;
        var encodedDigest = Uri.EscapeDataString(digest);
        if (pathAndQuery.Contains('?', StringComparison.Ordinal))
            return $"{pathAndQuery}&digest={encodedDigest}";

        return $"{pathAndQuery}?digest={encodedDigest}";
    }

    private static OciChartReference ParsePushReference(string reference)
    {
        var parsed = OciChartReference.Parse(reference);
        if (parsed.Digest is not null)
            throw new ArgumentException("OCI chart push reference cannot specify a digest.", nameof(reference));

        return parsed;
    }

    private static byte[] BuildManifestBytes(
        string configDigest,
        long configSize,
        string chartDigest,
        long chartSize,
        string? provenanceDigest,
        long? provenanceSize)
    {
        var layers = new List<object>(provenanceDigest is null ? 1 : 2)
        {
            new
            {
                mediaType = OciChartContentValidator.ChartType,
                digest = chartDigest,
                size = chartSize
            }
        };

        if (provenanceDigest is not null && provenanceSize is not null)
        {
            layers.Add(new
            {
                mediaType = OciChartContentValidator.ProvenanceType,
                digest = provenanceDigest,
                size = provenanceSize.Value
            });
        }

        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 2,
            mediaType = OciChartContentValidator.ManifestType,
            config = new
            {
                mediaType = OciChartContentValidator.ConfigType,
                digest = configDigest,
                size = configSize
            },
            layers
        });
    }

    private static ByteArrayContent CreateBytesContent(byte[] bytes, string mediaType)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        return content;
    }

    private static string ComputeSha256Digest(byte[] bytes)
        => $"sha256:{Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()}";

    private static async Task<byte[]> ReadBoundedFileAsync(string path, long maxBytes, CancellationToken cancellationToken)
    {
        var info = new FileInfo(path);
        if (info.Length == 0 || info.Length > maxBytes)
            throw new InvalidDataException("Invalid or oversized Helm OCI file.");

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        using var output = new MemoryStream((int)Math.Min(info.Length, int.MaxValue));
        var buffer = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) != 0)
        {
            if (output.Length + read > maxBytes)
                throw new InvalidDataException("Invalid or oversized Helm OCI file.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        if (output.Length == 0)
            throw new InvalidDataException("Invalid or oversized Helm OCI file.");

        return output.ToArray();
    }

    private const long MaxArchiveDecompressedBytes = 200L * 1024 * 1024;
    private const int MaxArchiveEntries = 10_000;

    internal static (string Name, string Version, byte[] ConfigBytes) ReadChartMetadataFromArchive(
        byte[] chartArchiveBytes,
        long maxDecompressedBytes = MaxArchiveDecompressedBytes,
        int maxEntries = MaxArchiveEntries)
    {
        try
        {
            using var memory = new MemoryStream(chartArchiveBytes, writable: false);
            using var gzip = new GZipStream(memory, CompressionMode.Decompress);
            using var boundedDecompressed = new BoundedDecompressionStream(gzip, maxDecompressedBytes);
            using var tar = new TarReader(boundedDecompressed);

            (string Name, string Version, byte[] ConfigBytes)? metadata = null;
            var entryCount = 0;
            var drainBuffer = new byte[8192];

            TarEntry? entry;
            while ((entry = tar.GetNextEntry()) is not null)
            {
                if (++entryCount > maxEntries)
                    throw new InvalidDataException("Chart archive exceeds the maximum allowed entry count.");

                var isRegularFile = entry.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile;
                var isTopLevelChartYaml = false;
                if (isRegularFile)
                {
                    var normalized = entry.Name.Replace('\\', '/').TrimStart('/');
                    while (normalized.StartsWith("./", StringComparison.Ordinal))
                        normalized = normalized[2..];

                    var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
                    isTopLevelChartYaml = parts.Length == 2 && string.Equals(parts[1], "Chart.yaml", StringComparison.Ordinal);
                }

                if (isTopLevelChartYaml && metadata is null)
                {
                    if (entry.DataStream is null)
                        throw new InvalidDataException("Chart archive contains an unreadable Chart.yaml entry.");

                    var chartYamlBytes = ReadBoundedSync(entry.DataStream, OciChartContentValidator.MetadataLimit);
                    var chartYamlText = Encoding.UTF8.GetString(chartYamlBytes);
                    metadata = ParseChartYamlMetadata(chartYamlText);
                }
                else if (entry.DataStream is not null)
                {
                    while (entry.DataStream.Read(drainBuffer, 0, drainBuffer.Length) != 0)
                    {
                        // BoundedDecompressionStream meters all decompressed bytes.
                    }
                }
            }

            // Drain any remaining gzip padding/trailer so truncated or corrupt gzip streams are rejected.
            while (boundedDecompressed.Read(drainBuffer, 0, drainBuffer.Length) != 0)
            {
                // BoundedDecompressionStream meters all decompressed bytes.
            }

            return metadata ?? throw new InvalidDataException("Chart archive does not contain a top-level Chart.yaml.");
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidDataException("Unable to validate chart archive.", ex);
        }
    }

    private sealed class BoundedDecompressionStream : Stream
    {
        private readonly Stream _inner;
        private readonly long _maxBytes;
        private long _totalRead;

        internal BoundedDecompressionStream(Stream inner, long maxBytes)
        {
            _inner = inner;
            _maxBytes = maxBytes;
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => _totalRead;
            set => throw new NotSupportedException();
        }

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = _inner.Read(buffer, offset, count);
            Account(read);
            return read;
        }

        public override int Read(Span<byte> buffer)
        {
            var read = _inner.Read(buffer);
            Account(read);
            return read;
        }

        public override int ReadByte()
        {
            var b = _inner.ReadByte();
            if (b >= 0)
                Account(1);
            return b;
        }

        private void Account(int read)
        {
            if (read <= 0)
                return;

            _totalRead += read;
            if (_totalRead > _maxBytes)
                throw new InvalidDataException("Chart archive exceeds the maximum allowed decompressed size.");
        }
    }

    private static byte[] ReadBoundedSync(Stream stream, int maxBytes)
    {
        using var output = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) != 0)
        {
            if (output.Length + read > maxBytes)
                throw new InvalidDataException("Chart.yaml exceeds the maximum allowed metadata size.");
            output.Write(buffer, 0, read);
        }

        return output.ToArray();
    }

    private static (string Name, string Version, byte[] ConfigBytes) ParseChartYamlMetadata(string chartYamlText)
    {
        YamlMappingNode root;
        try
        {
            var yaml = new YamlStream();
            using var reader = new StringReader(chartYamlText.TrimStart('\uFEFF'));
            yaml.Load(reader);
            if (yaml.Documents.Count == 0 || yaml.Documents[0].RootNode is not YamlMappingNode mapping)
                throw new InvalidDataException("Chart.yaml must define a YAML mapping.");
            root = mapping;
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (YamlException ex)
        {
            throw new InvalidDataException("Invalid Chart.yaml YAML syntax.", ex);
        }

        var resolvedRoot = ResolveYamlMapping(root, maxDepth: 16);
        var fields = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (key, valueNode) in resolvedRoot)
        {
            if (key is "name" or "version" or "apiVersion" or "appVersion" or "description" or "type" or "kubeVersion" or "home" or "icon")
            {
                if (valueNode is YamlScalarNode scalar && !IsYamlNull(scalar) && scalar.Value is not null)
                    fields[key] = scalar.Value;
            }
            else if (string.Equals(key, "deprecated", StringComparison.Ordinal))
            {
                if (valueNode is YamlScalarNode scalar && !IsYamlNull(scalar) && bool.TryParse(scalar.Value, out var deprecated))
                    fields[key] = deprecated;
            }
            else if (key is "keywords" or "sources" or "maintainers" or "annotations")
            {
                var converted = ConvertYamlNode(valueNode, maxDepth: 16);
                if (converted is not null)
                    fields[key] = converted;
            }
        }

        if (!fields.TryGetValue("name", out var nameObj) || nameObj is not string name || string.IsNullOrWhiteSpace(name) ||
            !fields.TryGetValue("version", out var versionObj) || versionObj is not string version || string.IsNullOrWhiteSpace(version))
        {
            throw new InvalidDataException("Chart.yaml must define non-empty name and version fields.");
        }

        _ = BuildSafeArchiveFileName(name, version);
        var configBytes = JsonSerializer.SerializeToUtf8Bytes(fields);
        return (name, version, configBytes);
    }

    private static Dictionary<string, YamlNode> ResolveYamlMapping(YamlMappingNode mapping, int maxDepth)
    {
        if (maxDepth <= 0)
            throw new InvalidDataException("Chart.yaml metadata exceeds maximum nesting depth.");

        var result = new Dictionary<string, YamlNode>(StringComparer.Ordinal);

        // Apply merge keys (<<) first so explicit keys always take precedence.
        foreach (var (keyNode, valueNode) in mapping.Children)
        {
            if (keyNode is not YamlScalarNode { Value: "<<" })
                continue;

            if (valueNode is YamlMappingNode mergeMapping)
            {
                foreach (var (k, v) in ResolveYamlMapping(mergeMapping, maxDepth - 1))
                    result[k] = v;
            }
            else if (valueNode is YamlSequenceNode mergeSequence)
            {
                foreach (var item in mergeSequence.Children)
                {
                    if (item is YamlMappingNode itemMapping)
                    {
                        foreach (var (k, v) in ResolveYamlMapping(itemMapping, maxDepth - 1))
                            result[k] = v;
                    }
                }
            }
        }

        // Apply explicit keys (highest precedence).
        foreach (var (keyNode, valueNode) in mapping.Children)
        {
            if (keyNode is YamlScalarNode { Value: "<<" })
                continue;

            if (keyNode is YamlScalarNode { Value: { Length: > 0 } key })
                result[key] = valueNode;
        }

        return result;
    }

    private static bool IsYamlNull(YamlScalarNode scalar)
        => scalar.Style == ScalarStyle.Plain &&
           (scalar.Value is null ||
            scalar.Value.Length == 0 ||
            string.Equals(scalar.Value, "null", StringComparison.OrdinalIgnoreCase) ||
            scalar.Value == "~");

    private static object? ConvertYamlNode(YamlNode node, int maxDepth)
    {
        if (maxDepth <= 0)
            throw new InvalidDataException("Chart.yaml metadata exceeds maximum nesting depth.");

        return node switch
        {
            YamlScalarNode scalar => IsYamlNull(scalar) ? null : scalar.Value,
            YamlSequenceNode sequence => sequence.Children.Select(child => ConvertYamlNode(child, maxDepth - 1)).ToList(),
            YamlMappingNode mapping => ConvertYamlMapping(mapping, maxDepth - 1),
            _ => null
        };
    }

    private static Dictionary<string, object?> ConvertYamlMapping(YamlMappingNode mapping, int maxDepth)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, valueNode) in ResolveYamlMapping(mapping, maxDepth))
            result[key] = ConvertYamlNode(valueNode, maxDepth);

        return result;
    }

    internal const int DefaultMaxTagListPages = 1_000;
    internal const int DefaultMaxTagListTags = 100_000;

    /// <summary>
    /// Lists all tags published for a normalized OCI repository over <see cref="OciRegistryTransport"/>
    /// with bounded <c>Link</c>-header pagination and deterministic lexical ordering.
    /// </summary>
    /// <param name="repository">Normalized OCI repository reference (for example, <c>oci://registry.example/team/chart</c>) without a tag or digest.</param>
    /// <param name="cancellationToken">Token used to cancel tag listing requests.</param>
    /// <returns>Deduplicated, ordinally sorted tags belonging to the requested repository.</returns>
    public Task<IReadOnlyList<string>> ListTagsAsync(string repository, CancellationToken cancellationToken = default)
        => ListTagsAsync(repository, DefaultMaxTagListPages, DefaultMaxTagListTags, explicitCredential: null, cancellationToken);

    internal async Task<IReadOnlyList<string>> ListTagsAsync(
        string repository,
        int maxPages,
        int maxTags,
        RegistryCredential? explicitCredential = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(repository);
        if (maxPages <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxPages), "Maximum tag list pages must be positive.");
        if (maxTags <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxTags), "Maximum tag count must be positive.");
        cancellationToken.ThrowIfCancellationRequested();

        var parsed = ParseRepositoryReference(repository);
        var expectedPath = $"/v2/{parsed.Repository}/tags/list";
        var scheme = _transport.AllowPlainHttp ? Uri.UriSchemeHttp : Uri.UriSchemeHttps;
        var baseUri = new Uri($"{scheme}://{parsed.Registry}{expectedPath}", UriKind.Absolute);
        var pageMaxBytes = Math.Min(_transport.MaxResponseBytes, OciChartContentValidator.MetadataLimit);

        var tags = new HashSet<string>(StringComparer.Ordinal);
        var visitedPaths = new HashSet<string>(StringComparer.Ordinal) { expectedPath };
        var seenLastCursors = new HashSet<string>(StringComparer.Ordinal);
        var currentPathAndQuery = expectedPath;
        var pageCount = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (++pageCount > maxPages)
                throw new InvalidDataException($"OCI tag listing exceeded the maximum allowed page count ({maxPages}).");

            var request = new OciRegistryRequest(HttpMethod.Get, parsed.Registry, currentPathAndQuery)
            {
                AcceptMediaTypes = ["application/json"],
                ExplicitCredential = explicitCredential,
                MaxResponseBytes = pageMaxBytes
            };

            string? nextPathAndQuery;
            using (var response = await _transport.SendAsync(request, cancellationToken).ConfigureAwait(false))
            {
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    throw new OciRegistryException(
                        OciRegistryErrorKind.Unknown,
                        $"OCI registry returned unexpected HTTP {(int)response.StatusCode} for tag listing.",
                        response.StatusCode);
                }

                var payload = await response.ReadContentAsBytesAsync(cancellationToken).ConfigureAwait(false);
                ParseTagListPage(payload, parsed.Repository, tags, maxTags);

                nextPathAndQuery = ResolveNextTagListLink(
                    response.LinkHeaders,
                    baseUri,
                    expectedPath,
                    visitedPaths,
                    seenLastCursors);
            }

            if (nextPathAndQuery is null)
                break;

            currentPathAndQuery = nextPathAndQuery;
        }

        var result = tags.ToArray();
        Array.Sort(result, StringComparer.Ordinal);
        return Array.AsReadOnly(result);
    }

    private static OciChartReference ParseRepositoryReference(string repository)
    {
        var parsed = OciChartReference.Parse(repository);
        if (parsed.Tag is not null || parsed.Digest is not null)
            throw new ArgumentException("OCI tag listing repository cannot specify a tag or digest.", nameof(repository));

        return parsed;
    }

    private static void ParseTagListPage(
        byte[] payload,
        string expectedRepository,
        HashSet<string> tags,
        int maxTags)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(payload);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("OCI tag list response is not valid JSON.", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("OCI tag list response must be a JSON object.");

            if (!root.TryGetProperty("name", out var nameElement) ||
                nameElement.ValueKind != JsonValueKind.String ||
                !string.Equals(nameElement.GetString(), expectedRepository, StringComparison.Ordinal))
            {
                throw new InvalidDataException("OCI tag list response repository name does not match the requested repository.");
            }

            if (!root.TryGetProperty("tags", out var tagsElement))
                throw new InvalidDataException("OCI tag list response is missing the 'tags' field.");

            if (tagsElement.ValueKind == JsonValueKind.Null)
                return;

            if (tagsElement.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("OCI tag list response 'tags' field must be an array or null.");

            foreach (var entry in tagsElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.String)
                    throw new InvalidDataException("OCI tag list response contains a non-string tag entry.");

                var tag = entry.GetString();
                if (tag is null || !OciChartReference.IsValidTag(tag))
                    throw new InvalidDataException("OCI tag list response contains an invalid tag name.");

                if (tags.Add(tag) && tags.Count > maxTags)
                    throw new InvalidDataException($"OCI tag listing exceeded the maximum allowed tag count ({maxTags}).");
            }
        }
    }

    private static string? ResolveNextTagListLink(
        IReadOnlyList<string> linkHeaders,
        Uri baseUri,
        string expectedPath,
        HashSet<string> visitedPaths,
        HashSet<string> seenLastCursors)
    {
        if (linkHeaders.Count == 0)
            return null;

        var nextUriReference = ExtractNextLinkUriReference(linkHeaders);
        if (nextUriReference is null)
            return null;

        if (string.IsNullOrWhiteSpace(nextUriReference) ||
            nextUriReference.StartsWith("//", StringComparison.Ordinal) ||
            nextUriReference.IndexOfAny(['\\', '#']) >= 0 ||
            nextUriReference.Any(char.IsControl))
        {
            throw new InvalidDataException("OCI tag list response contained a malformed pagination Link target.");
        }

        Uri resolvedUri;
        if (nextUriReference.StartsWith('/') || nextUriReference.StartsWith('?'))
        {
            if (!Uri.TryCreate(baseUri, nextUriReference, out resolvedUri!))
                throw new InvalidDataException("OCI tag list response contained a malformed pagination Link target.");
        }
        else if (Uri.TryCreate(nextUriReference, UriKind.Absolute, out var absoluteUri) && !absoluteUri.IsFile)
        {
            resolvedUri = absoluteUri;
        }
        else if (Uri.TryCreate(nextUriReference, UriKind.Relative, out var relativeUri) &&
                 Uri.TryCreate(baseUri, relativeUri, out var combinedUri))
        {
            resolvedUri = combinedUri;
        }
        else
        {
            throw new InvalidDataException("OCI tag list response contained a malformed pagination Link target.");
        }

        if (!string.Equals(resolvedUri.Scheme, baseUri.Scheme, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(resolvedUri.IdnHost, baseUri.IdnHost, StringComparison.OrdinalIgnoreCase) ||
            resolvedUri.Port != baseUri.Port ||
            resolvedUri.UserInfo.Length != 0 ||
            resolvedUri.Fragment.Length != 0)
        {
            throw new InvalidDataException("OCI tag list pagination Link targeted a disallowed origin or scheme.");
        }

        if (!string.Equals(resolvedUri.AbsolutePath, expectedPath, StringComparison.Ordinal))
            throw new InvalidDataException("OCI tag list pagination Link targeted a different repository path.");

        var nextPathAndQuery = resolvedUri.PathAndQuery;
        if (resolvedUri.Query.Length <= 1)
            throw new InvalidDataException("OCI tag list pagination Link did not advance the pagination cursor.");

        if (!visitedPaths.Add(nextPathAndQuery))
            throw new InvalidDataException("OCI tag list pagination Link repeated a previously requested page.");

        var lastCursor = ExtractLastCursor(resolvedUri.Query);
        if (lastCursor is not null && !seenLastCursors.Add(lastCursor))
            throw new InvalidDataException("OCI tag list pagination Link repeated a previously seen cursor.");

        return nextPathAndQuery;
    }

    private static string? ExtractNextLinkUriReference(IReadOnlyList<string> linkHeaders)
    {
        string? nextUri = null;
        foreach (var header in linkHeaders)
        {
            if (string.IsNullOrWhiteSpace(header) || header.Any(char.IsControl))
                throw new InvalidDataException("OCI tag list response contained a malformed Link header.");

            var index = 0;
            while (true)
            {
                SkipOptionalWhitespace(header, ref index);
                if (index >= header.Length || header[index] != '<')
                    throw new InvalidDataException("OCI tag list response contained a malformed Link header.");

                index++;
                var uriStart = index;
                var uriEnd = header.IndexOf('>', uriStart);
                if (uriEnd < 0)
                    throw new InvalidDataException("OCI tag list response contained a malformed Link header.");

                var uriReference = header[uriStart..uriEnd].Trim();
                if (uriReference.Length == 0)
                    throw new InvalidDataException("OCI tag list response contained an empty Link target.");

                index = uriEnd + 1;

                string? relValue = null;
                while (true)
                {
                    SkipOptionalWhitespace(header, ref index);
                    if (index >= header.Length || header[index] == ',')
                        break;

                    if (header[index] != ';')
                        throw new InvalidDataException("OCI tag list response contained a malformed Link header.");

                    index++;
                    SkipOptionalWhitespace(header, ref index);

                    var nameStart = index;
                    while (index < header.Length && IsLinkTokenChar(header[index]))
                        index++;

                    if (index == nameStart)
                        throw new InvalidDataException("OCI tag list response contained a malformed Link parameter.");

                    var paramName = header[nameStart..index];
                    SkipOptionalWhitespace(header, ref index);

                    string? paramValue = null;
                    if (index < header.Length && header[index] == '=')
                    {
                        index++;
                        SkipOptionalWhitespace(header, ref index);
                        if (index >= header.Length)
                            throw new InvalidDataException("OCI tag list response contained a malformed Link parameter.");

                        if (header[index] == '"')
                        {
                            index++;
                            var sb = new StringBuilder();
                            var closed = false;
                            while (index < header.Length)
                            {
                                var ch = header[index++];
                                if (ch == '\\')
                                {
                                    if (index >= header.Length)
                                        throw new InvalidDataException("OCI tag list response contained a malformed Link parameter.");
                                    sb.Append(header[index++]);
                                }
                                else if (ch == '"')
                                {
                                    closed = true;
                                    break;
                                }
                                else
                                {
                                    sb.Append(ch);
                                }
                            }

                            if (!closed)
                                throw new InvalidDataException("OCI tag list response contained an unterminated quoted Link parameter.");

                            paramValue = sb.ToString();
                        }
                        else
                        {
                            var valueStart = index;
                            while (index < header.Length && header[index] != ';' && header[index] != ',' && !char.IsWhiteSpace(header[index]))
                                index++;

                            if (index == valueStart)
                                throw new InvalidDataException("OCI tag list response contained an empty Link parameter value.");

                            paramValue = header[valueStart..index];
                        }
                    }

                    if (string.Equals(paramName, "rel", StringComparison.OrdinalIgnoreCase))
                    {
                        if (paramValue is null)
                            throw new InvalidDataException("OCI tag list response contained a Link 'rel' parameter without a value.");

                        relValue ??= paramValue;
                    }
                }

                if (string.IsNullOrWhiteSpace(relValue))
                    throw new InvalidDataException("OCI tag list response contained a Link header without a 'rel' parameter.");

                if (HasNextRelation(relValue))
                {
                    if (nextUri is not null)
                        throw new InvalidDataException("OCI tag list response contained multiple 'next' Link headers.");
                    nextUri = uriReference;
                }

                if (index >= header.Length)
                    break;

                if (header[index] != ',')
                    throw new InvalidDataException("OCI tag list response contained a malformed Link header.");

                index++;
            }
        }

        return nextUri;
    }

    private static string? ExtractLastCursor(string query)
    {
        var trimmed = query.StartsWith('?') ? query[1..] : query;
        string? lastCursor = null;
        foreach (var pair in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=');
            var rawKey = eq >= 0 ? pair[..eq] : pair;
            string key;
            try
            {
                key = Uri.UnescapeDataString(rawKey);
            }
            catch (UriFormatException ex)
            {
                throw new InvalidDataException("OCI tag list pagination Link contained a malformed query parameter.", ex);
            }

            if (!string.Equals(key, "last", StringComparison.OrdinalIgnoreCase))
                continue;

            if (lastCursor is not null)
                throw new InvalidDataException("OCI tag list pagination Link contained duplicate 'last' cursors.");

            if (eq < 0)
                throw new InvalidDataException("OCI tag list pagination Link contained an empty 'last' cursor.");

            string decodedValue;
            try
            {
                decodedValue = Uri.UnescapeDataString(pair[(eq + 1)..]);
            }
            catch (UriFormatException ex)
            {
                throw new InvalidDataException("OCI tag list pagination Link contained a malformed 'last' cursor.", ex);
            }

            if (string.IsNullOrEmpty(decodedValue))
                throw new InvalidDataException("OCI tag list pagination Link contained an empty 'last' cursor.");

            lastCursor = decodedValue;
        }

        return lastCursor;
    }

    private static void SkipOptionalWhitespace(string value, ref int index)
    {
        while (index < value.Length && (value[index] == ' ' || value[index] == '\t'))
            index++;
    }

    private static bool IsLinkTokenChar(char ch)
        => ch is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9')
            or '!' or '#' or '$' or '%' or '&' or '\'' or '*' or '+' or '-' or '.' or '^' or '_' or '`' or '|' or '~';

    private static bool HasNextRelation(string relValue)
    {
        foreach (var token in relValue.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.Equals(token, "next", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Disposes the underlying transport when owned by this client.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_ownsTransport)
            _transport.Dispose();
    }

    internal sealed record OciPulledChart(
        OciChartReference Reference,
        string Name,
        string Version,
        byte[] ChartArchive,
        byte[]? Provenance,
        string ChartDigest,
        string ResolvedReference);

    internal async Task<OciPulledChart> PullContentAsync(
        string reference,
        string? version = null,
        RegistryCredential? explicitCredential = null,
        long? maxChartBytes = null,
        Action<long>? validateChartCompressedSize = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(reference);
        cancellationToken.ThrowIfCancellationRequested();

        var parsed = OciChartReference.Parse(reference);
        string manifestSelector;
        if (version is not null)
        {
            if (parsed.Digest is not null)
                throw new ArgumentException("OCI chart reference with a digest cannot also specify a version.", nameof(version));

            var normalizedVersion = OciChartReference.NormalizeVersion(version);
            // Helm compares the literal version and tag before normalizing build metadata.
            if (parsed.Tag is not null && !string.Equals(version, parsed.Tag, StringComparison.Ordinal))
                throw new ArgumentException("OCI chart reference and version specify different tags.", nameof(version));

            manifestSelector = parsed.Tag ?? normalizedVersion;
        }
        else
        {
            manifestSelector = parsed.Digest ?? parsed.Tag ?? "latest";
        }

        var manifestRequest = new OciRegistryRequest(
            HttpMethod.Get,
            parsed.Registry,
            $"/v2/{parsed.Repository}/manifests/{manifestSelector}")
        {
            AcceptMediaTypes = [OciChartContentValidator.ManifestType],
            ExplicitCredential = explicitCredential,
            MaxResponseBytes = OciChartContentValidator.MetadataLimit
        };

        var effectiveChartLimit = maxChartBytes ?? OciChartContentValidator.ChartLimit;
        if (effectiveChartLimit <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxChartBytes), "Maximum chart size must be positive.");

        // When a caller supplies validateChartCompressedSize (for example, HelmChartArchiveLimits),
        // allow manifest parsing up to at least the default 100 MiB ceiling so stricter budgets
        // report ChartArchiveLimitExceededException rather than a generic manifest error, while
        // raised budgets above 100 MiB are honored end-to-end.
        var manifestChartLimit = validateChartCompressedSize is null
            ? effectiveChartLimit
            : Math.Max(effectiveChartLimit, OciChartContentValidator.ChartLimit);

        OciChartContentValidator.Manifest manifest;
        using (var manifestResponse = await _transport.SendAsync(manifestRequest, cancellationToken).ConfigureAwait(false))
        {
            manifest = await OciChartContentValidator.ReadManifestAsync(
                manifestResponse.Content,
                parsed.Digest,
                manifestResponse.ContentType,
                manifestChartLimit,
                cancellationToken).ConfigureAwait(false);
        }

        var configRequest = new OciRegistryRequest(
            HttpMethod.Get,
            parsed.Registry,
            $"/v2/{parsed.Repository}/blobs/{manifest.Config.Digest}")
        {
            AcceptMediaTypes = [OciChartContentValidator.ConfigType],
            ExplicitCredential = explicitCredential,
            MaxResponseBytes = OciChartContentValidator.MetadataLimit
        };

        string chartName;
        string chartVersion;
        using (var configResponse = await _transport.SendAsync(configRequest, cancellationToken).ConfigureAwait(false))
        {
            var configBytes = await OciChartContentValidator.ReadDescriptorAsync(
                configResponse.Content,
                manifest.Config,
                OciChartContentValidator.MetadataLimit,
                cancellationToken).ConfigureAwait(false);
            (chartName, chartVersion) = OciChartContentValidator.ParseConfig(configBytes);
        }

        // Validate chart metadata filename safety before downloading the chart blob.
        _ = BuildSafeArchiveFileName(chartName, chartVersion);

        // Enforce caller-configured compressed size limits before requesting the chart layer.
        validateChartCompressedSize?.Invoke(manifest.Chart.Size);

        var chartRequest = new OciRegistryRequest(
            HttpMethod.Get,
            parsed.Registry,
            $"/v2/{parsed.Repository}/blobs/{manifest.Chart.Digest}")
        {
            AcceptMediaTypes = [OciChartContentValidator.ChartType],
            ExplicitCredential = explicitCredential,
            MaxResponseBytes = effectiveChartLimit
        };

        byte[] chartBytes;
        using (var chartResponse = await _transport.SendAsync(chartRequest, cancellationToken).ConfigureAwait(false))
        {
            chartBytes = await OciChartContentValidator.ReadDescriptorAsync(
                chartResponse.Content,
                manifest.Chart,
                effectiveChartLimit,
                cancellationToken).ConfigureAwait(false);
        }

        byte[]? provenanceBytes = null;
        if (manifest.Provenance is not null)
        {
            var provenanceRequest = new OciRegistryRequest(
                HttpMethod.Get,
                parsed.Registry,
                $"/v2/{parsed.Repository}/blobs/{manifest.Provenance.Digest}")
            {
                AcceptMediaTypes = [OciChartContentValidator.ProvenanceType],
                ExplicitCredential = explicitCredential,
                MaxResponseBytes = OciChartContentValidator.MetadataLimit
            };

            using var provenanceResponse = await _transport.SendAsync(provenanceRequest, cancellationToken).ConfigureAwait(false);
            provenanceBytes = await OciChartContentValidator.ReadDescriptorAsync(
                provenanceResponse.Content,
                manifest.Provenance,
                OciChartContentValidator.MetadataLimit,
                cancellationToken).ConfigureAwait(false);
        }

        var resolvedReference = parsed.Digest is not null || parsed.Tag is not null
            ? parsed.ToString()
            : $"{parsed}:{manifestSelector}";
        return new OciPulledChart(parsed, chartName, chartVersion, chartBytes, provenanceBytes,
            manifest.Chart.Digest, resolvedReference);
    }

    internal static string BuildSafeArchiveFileName(string name, string version)
    {
        ValidateArchiveFileNameSegment(name);
        ValidateArchiveFileNameSegment(version);

        var fileName = $"{name}-{version}.tgz";
        if (!string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal))
            throw new InvalidDataException("OCI chart metadata produced an unsafe archive filename.");

        return fileName;
    }

    internal static string ResolveSafeArchivePath(string destinationDirectory, string fileName)
    {
        var root = Path.GetFullPath(destinationDirectory);
        var fullPath = Path.GetFullPath(Path.Combine(root, fileName));
        var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("OCI chart archive path resolves outside the destination directory.");

        return fullPath;
    }

    private static void ValidateArchiveFileNameSegment(string value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value is "." or ".." ||
            value.Contains("..", StringComparison.Ordinal) ||
            value.IndexOfAny(['/', '\\', ':', '\0']) >= 0 ||
            value.IndexOfAny(InvalidFileNameChars) >= 0 ||
            value.Any(char.IsControl))
        {
            throw new InvalidDataException("OCI chart metadata contains an unsafe archive filename segment.");
        }
    }

    internal static async Task StageChartFilesAtomicallyAsync(
        string archivePath,
        byte[] archiveBytes,
        string? provenancePath,
        byte[]? provenanceBytes,
        CancellationToken cancellationToken,
        string? extractDirectory = null,
        string? stagedExtractDirectory = null)
    {
        if (Directory.Exists(archivePath))
            throw new IOException($"Archive destination '{archivePath}' is an existing directory.");
        if (provenancePath is not null && Directory.Exists(provenancePath))
            throw new IOException($"Provenance destination '{provenancePath}' is an existing directory.");
        if (extractDirectory is not null && File.Exists(extractDirectory))
            throw new IOException($"Extraction destination '{extractDirectory}' is an existing file.");

        var archiveTempPath = $"{archivePath}.tmp-{Guid.NewGuid():N}";
        var provenanceTempPath = provenancePath is null ? null : $"{provenancePath}.tmp-{Guid.NewGuid():N}";
        var archiveBackupPath = $"{archivePath}.bak-{Guid.NewGuid():N}";
        var provenanceBackupPath = provenancePath is null ? null : $"{provenancePath}.bak-{Guid.NewGuid():N}";
        var extractBackupDirectory = extractDirectory is null ? null : $"{extractDirectory}.bak-{Guid.NewGuid():N}";

        var backedUpArchive = false;
        var backedUpProvenance = false;
        var backedUpExtract = false;
        var movedArchive = false;
        var movedProvenance = false;
        var movedExtract = false;

        try
        {
            await File.WriteAllBytesAsync(archiveTempPath, archiveBytes, cancellationToken).ConfigureAwait(false);
            if (provenanceTempPath is not null && provenanceBytes is not null)
                await File.WriteAllBytesAsync(provenanceTempPath, provenanceBytes, cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (File.Exists(archivePath))
            {
                File.Move(archivePath, archiveBackupPath);
                backedUpArchive = true;
            }
            File.Move(archiveTempPath, archivePath);
            movedArchive = true;

            if (provenanceTempPath is not null && provenancePath is not null)
            {
                if (File.Exists(provenancePath) && provenanceBackupPath is not null)
                {
                    File.Move(provenancePath, provenanceBackupPath);
                    backedUpProvenance = true;
                }
                File.Move(provenanceTempPath, provenancePath);
                movedProvenance = true;
            }

            if (extractDirectory is not null && stagedExtractDirectory is not null)
            {
                if (Directory.Exists(extractDirectory) && extractBackupDirectory is not null)
                {
                    Directory.Move(extractDirectory, extractBackupDirectory);
                    backedUpExtract = true;
                }
                Directory.Move(stagedExtractDirectory, extractDirectory);
                movedExtract = true;
            }
        }
        catch
        {
            if (movedExtract && extractDirectory is not null)
                TryDeleteDirectory(extractDirectory);
            if (backedUpExtract && extractDirectory is not null && extractBackupDirectory is not null)
                TryRestoreDirectory(extractBackupDirectory, extractDirectory);

            if (movedProvenance && provenancePath is not null)
                TryDeleteFile(provenancePath);
            if (backedUpProvenance && provenancePath is not null && provenanceBackupPath is not null)
                TryRestoreFile(provenanceBackupPath, provenancePath);

            if (movedArchive)
                TryDeleteFile(archivePath);
            if (backedUpArchive)
                TryRestoreFile(archiveBackupPath, archivePath);

            throw;
        }
        finally
        {
            TryDeleteFile(archiveTempPath);
            if (provenanceTempPath is not null)
                TryDeleteFile(provenanceTempPath);
        }

        if (backedUpArchive)
            TryDeleteFile(archiveBackupPath);
        if (backedUpProvenance && provenanceBackupPath is not null)
            TryDeleteFile(provenanceBackupPath);
        if (backedUpExtract && extractBackupDirectory is not null)
            TryDeleteDirectory(extractBackupDirectory);
    }

    private static void TryRestoreFile(string backupPath, string originalPath)
    {
        try
        {
            if (File.Exists(backupPath))
                File.Move(backupPath, originalPath, overwrite: true);
        }
        catch
        {
            // Best-effort rollback restoration.
        }
    }

    private static void TryRestoreDirectory(string backupPath, string originalPath)
    {
        try
        {
            if (Directory.Exists(backupPath))
                Directory.Move(backupPath, originalPath);
        }
        catch
        {
            // Best-effort rollback restoration.
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best-effort cleanup of temporary staged files.
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Best-effort cleanup of temporary staged directories.
        }
    }
}

internal sealed class DefaultRegistryCredentialProvider : IRegistryCredentialProvider
{
    private readonly SecureRegistryCredentialStore _store;

    internal DefaultRegistryCredentialProvider(SecureRegistryCredentialStore? store = null)
    {
        _store = store ?? new SecureRegistryCredentialStore();
    }

    public Task<RegistryCredential?> GetAsync(string authority, CancellationToken cancellationToken = default)
        => _store.TryGetIfAvailableAsync(authority, cancellationToken);
}
