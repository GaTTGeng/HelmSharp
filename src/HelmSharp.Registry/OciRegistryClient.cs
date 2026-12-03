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
    public Task PushAsync(string reference, string chartTgzPath, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotSupportedException("OCI chart push is not yet supported.");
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
