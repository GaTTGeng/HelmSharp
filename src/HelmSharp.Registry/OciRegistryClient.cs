using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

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
        var fields = new Dictionary<string, object>(StringComparer.Ordinal);
        using var reader = new StringReader(chartYamlText.TrimStart('\uFEFF'));
        int? rootIndent = null;
        string? rawLine;
        while ((rawLine = reader.ReadLine()) is not null)
        {
            var trimmed = rawLine.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#') || trimmed is "---" or "...")
                continue;

            var indent = 0;
            while (indent < rawLine.Length && rawLine[indent] == ' ')
                indent++;

            if (indent < rawLine.Length && rawLine[indent] == '\t')
                continue;

            if (rootIndent is null)
            {
                rootIndent = indent;
            }
            else if (indent != rootIndent.Value)
            {
                continue;
            }

            var colon = trimmed.IndexOf(':');
            if (colon <= 0)
                continue;

            var key = trimmed[..colon].Trim();
            if (key is not ("name" or "version" or "apiVersion" or "appVersion" or "description" or "type" or "kubeVersion" or "home" or "icon" or "deprecated"))
                continue;

            var rawValue = trimmed[(colon + 1)..].Trim();
            if (rawValue.Length == 0 || rawValue.StartsWith('|') || rawValue.StartsWith('>'))
                continue;

            var value = UnquoteYamlScalar(rawValue);
            if (value is null)
                continue;

            if (string.Equals(key, "deprecated", StringComparison.Ordinal))
            {
                if (bool.TryParse(value, out var deprecated))
                    fields[key] = deprecated;
            }
            else
            {
                fields[key] = value;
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

    private static string? UnquoteYamlScalar(string rawValue)
    {
        if (rawValue.Length == 0)
            return null;

        if (rawValue[0] == '"')
        {
            var sb = new StringBuilder(rawValue.Length);
            for (var i = 1; i < rawValue.Length; i++)
            {
                var ch = rawValue[i];
                if (ch == '\\')
                {
                    if (i + 1 >= rawValue.Length)
                        throw new InvalidDataException("Unterminated escape sequence in Chart.yaml.");

                    var next = rawValue[++i];
                    switch (next)
                    {
                        case '0': sb.Append('\0'); break;
                        case 'a': sb.Append('\a'); break;
                        case 'b': sb.Append('\b'); break;
                        case 't': sb.Append('\t'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'v': sb.Append('\v'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'e': sb.Append('\x1B'); break;
                        case ' ': sb.Append(' '); break;
                        case '"': sb.Append('"'); break;
                        case '/': sb.Append('/'); break;
                        case '\\': sb.Append('\\'); break;
                        case 'N': sb.Append('\u0085'); break;
                        case '_': sb.Append('\u00A0'); break;
                        case 'L': sb.Append('\u2028'); break;
                        case 'P': sb.Append('\u2029'); break;
                        case 'x':
                            sb.Append((char)ParseHexEscape(rawValue, ref i, 2));
                            break;
                        case 'u':
                            sb.Append((char)ParseHexEscape(rawValue, ref i, 4));
                            break;
                        case 'U':
                            var codePoint = ParseHexEscape(rawValue, ref i, 8);
                            if (codePoint > 0x10FFFF || (codePoint >= 0xD800 && codePoint <= 0xDFFF))
                                throw new InvalidDataException("Invalid Unicode code point in Chart.yaml.");
                            sb.Append(char.ConvertFromUtf32(codePoint));
                            break;
                        default:
                            throw new InvalidDataException("Unsupported escape sequence in Chart.yaml.");
                    }

                    continue;
                }

                if (ch == '"')
                {
                    var trailing = rawValue[(i + 1)..].TrimStart();
                    if (trailing.Length == 0 || trailing[0] == '#')
                        return sb.ToString();
                    break;
                }

                sb.Append(ch);
            }
        }
        else if (rawValue[0] == '\'')
        {
            var sb = new StringBuilder(rawValue.Length);
            for (var i = 1; i < rawValue.Length; i++)
            {
                var ch = rawValue[i];
                if (ch == '\'')
                {
                    if (i + 1 < rawValue.Length && rawValue[i + 1] == '\'')
                    {
                        sb.Append('\'');
                        i++;
                        continue;
                    }

                    var trailing = rawValue[(i + 1)..].TrimStart();
                    if (trailing.Length == 0 || trailing[0] == '#')
                        return sb.ToString();
                    break;
                }

                sb.Append(ch);
            }
        }

        var commentIndex = -1;
        for (var i = 0; i < rawValue.Length; i++)
        {
            if (rawValue[i] == '#' && (i == 0 || char.IsWhiteSpace(rawValue[i - 1])))
            {
                commentIndex = i;
                break;
            }
        }

        var value = (commentIndex >= 0 ? rawValue[..commentIndex] : rawValue).Trim();
        return value.Length == 0 || string.Equals(value, "null", StringComparison.OrdinalIgnoreCase) || value == "~"
            ? null
            : value;
    }

    private static int ParseHexEscape(string rawValue, ref int index, int digits)
    {
        if (index + digits >= rawValue.Length)
            throw new InvalidDataException("Incomplete hex escape sequence in Chart.yaml.");

        var slice = rawValue.AsSpan(index + 1, digits);
        if (!int.TryParse(slice, System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out var value))
            throw new InvalidDataException("Invalid hex escape sequence in Chart.yaml.");

        index += digits;
        return value;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> ListTagsAsync(string repository, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotSupportedException("OCI tag listing is not yet supported.");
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
        string ChartDigest);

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

        return new OciPulledChart(parsed, chartName, chartVersion, chartBytes, provenanceBytes, manifest.Chart.Digest);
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
