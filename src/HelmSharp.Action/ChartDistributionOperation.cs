using System.Text.Json;
using HelmSharp.Chart;
using HelmSharp.Registry;
using HelmSharp.Repo;
using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Package, pull and publish charts. Each call owns its repository or registry client.</summary>
internal sealed class ChartDistributionOperation(
    OperationContextFactory contexts,
    Func<HelmRepositoryOptions?, HelmChartRepository> createChartRepository,
    Func<HelmDependencyUpdateRequest, CancellationToken, Task<CommandResult>> updateDependencies,
    Func<HelmExecutionOptions, OciRegistryClient> createRegistryClient)
{
    public ChartDistributionOperation(
        OperationContextFactory contexts,
        Func<HelmRepositoryOptions?, HelmChartRepository> createChartRepository,
        Func<HelmDependencyUpdateRequest, CancellationToken, Task<CommandResult>> updateDependencies)
        : this(contexts, createChartRepository, updateDependencies, static options =>
            new OciRegistryClient(options.OciRegistryTransportOptions, options.RegistryCredentialStore, downloadDirectory: null))
    {
    }

    public async Task<CommandResult> PullAsync(
        string chartRef,
        string? version = null,
        string? destination = null,
        CancellationToken cancellationToken = default)
        => await PullAsync(
            new HelmPullRequest
            {
                ChartReference = chartRef,
                Version = version,
                Destination = destination
            },
            cancellationToken);

    public async Task<CommandResult> PullAsync(
        HelmPullRequest request,
        CancellationToken cancellationToken = default)
    {
        var download = await DownloadAsync(request, cancellationToken);
        return Ok($"Chart pulled to: {download.Path}");
    }

    internal async Task<HelmChartDownload> DownloadAsync(
        HelmPullRequest request, CancellationToken cancellationToken, DistributionAttempt? attempt = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var options = await contexts.GetOptionsAsync(cancellationToken);
        attempt?.Enter(DistributionStep.Download);
        using var repo = createChartRepository(ChartResolver.CreateRepositoryOptions(options));
        var (path, reference) = await repo.PullWithReferenceAsync(request, cancellationToken);
        return new HelmChartDownload(path, reference);
    }

    public async Task<CommandResult> PackageAsync(
        string chartPath,
        string? destination = null,
        string? version = null,
        string? appVersion = null,
        CancellationToken cancellationToken = default)
        => await PackageAsync(
            new HelmPackageRequest
            {
                ChartPath = chartPath,
                Destination = destination,
                Version = version,
                AppVersion = appVersion
            },
            cancellationToken);

    public async Task<CommandResult> PackageAsync(
        HelmPackageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            if (request.DependencyUpdate)
            {
                var dependencyResult = await updateDependencies(
                    new HelmDependencyUpdateRequest { ChartPath = request.ChartPath },
                    cancellationToken);
                if (!dependencyResult.Succeeded)
                    return dependencyResult;
            }

            var path = await HelmChartPackager.PackageAsync(
                request.ChartPath,
                request.Destination,
                request.Version,
                request.AppVersion,
                cancellationToken);
            return Ok($"Successfully packaged chart and saved it to: {path}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Fail($"Error: {ex.Message}");
        }
    }

    public async Task<CommandResult> PushAsync(
        string chartRef,
        string remote,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!RequestValidator.IsValidPushDestination(remote))
            return Fail(InvalidPushDestination);

        var isArchive = IsArchive(chartRef);
        var isDirectory = !isArchive && Directory.Exists(chartRef);
        if (!isArchive && !isDirectory)
            return Fail($"Chart not found: {chartRef}");

        var options = await contexts.GetOptionsAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var pushResult = await PublishAsync(chartRef, remote, isArchive, options, cancellationToken).ConfigureAwait(false);
            return Ok($"Pushed: {pushResult.Reference}\nDigest: {pushResult.Digest}\nResolved: {pushResult.ResolvedReference}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ArgumentException)
        {
            return Fail(InvalidPushDestination);
        }
        catch (Exception ex) when (ex is OciRegistryException
            or InvalidDataException
            or InvalidOperationException
            or FileNotFoundException
            or DirectoryNotFoundException
            or YamlDotNet.Core.YamlException
            or ChartArchiveLimitExceededException
            or RegistryCredentialStoreException
            or TimeoutException)
        {
            return Fail(ex.Message);
        }
        catch (HttpRequestException)
        {
            return Fail("OCI chart push failed: unable to reach registry.");
        }
    }

    internal static bool IsArchive(string chartRef)
        => File.Exists(chartRef) && chartRef.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase);

    internal async Task<OciChartPushResult> PublishAsync(
        string chartRef, string remote, bool isArchive, HelmExecutionOptions options,
        CancellationToken cancellationToken, DistributionAttempt? attempt = null)
    {
        string? tempDir = null;
        try
        {
            string archivePath;
            if (!isArchive)
            {
                tempDir = Path.Combine(Path.GetTempPath(), "helmsharp-push-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tempDir);
                archivePath = await HelmChartPackager.PackageAsync(
                    chartRef,
                    destination: tempDir,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            else
            {
                archivePath = chartRef;
            }

            var chart = await HelmChartLoader.LoadAsync(archivePath, options.ArchiveLimits, cancellationToken).ConfigureAwait(false);
            var maxChartBytes = options.ArchiveLimits?.MaxCompressedBytes ?? OciChartContentValidator.ChartLimit;
            var archiveBytes = await ReadBoundedPushFileAsync(archivePath, maxChartBytes, cancellationToken).ConfigureAwait(false);

            // Validate the archived Chart.yaml directly so HelmChartLoader's filename fallback
            // cannot invent a chart name when Chart.yaml omits it.
            var (declaredName, declaredVersion, _) = OciRegistryClient.ReadChartMetadataFromArchive(
                archiveBytes,
                maxDecompressedBytes: options.ArchiveLimits?.MaxTotalExtractedBytes ?? 200L * 1024 * 1024,
                maxEntries: options.ArchiveLimits?.MaxEntryCount ?? 10_000);

            var normalizedTag = OciChartReference.NormalizeVersion(declaredVersion);
            var targetReference = $"{remote}/{declaredName}:{normalizedTag}";
            _ = OciChartReference.Parse(targetReference);

            var configBytes = BuildHelmOciConfigBytes(chart);

            byte[]? provenanceBytes = null;
            if (isArchive)
            {
                var provenancePath = archivePath + ".prov";
                if (File.Exists(provenancePath))
                {
                    provenanceBytes = await ReadBoundedPushFileAsync(
                        provenancePath,
                        OciChartContentValidator.MetadataLimit,
                        cancellationToken).ConfigureAwait(false);
                }
            }

            attempt?.Enter(DistributionStep.Publish);
            using var ociClient = createRegistryClient(options);

            return await ociClient.PushContentAsync(
                targetReference,
                archiveBytes,
                configBytes,
                declaredName,
                declaredVersion,
                provenanceBytes,
                explicitCredential: null,
                maxChartBytes: maxChartBytes,
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (tempDir is not null && Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, recursive: true); }
                catch { /* Best-effort cleanup of temporary packaged archive. */ }
            }
        }
    }

    private static byte[] BuildHelmOciConfigBytes(HelmChart chart)
    {
        var metadata = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["name"] = chart.Name,
            ["version"] = chart.Version
        };

        if (!string.IsNullOrWhiteSpace(chart.ApiVersion))
            metadata["apiVersion"] = chart.ApiVersion;
        if (!string.IsNullOrWhiteSpace(chart.AppVersion))
            metadata["appVersion"] = chart.AppVersion;
        if (!string.IsNullOrWhiteSpace(chart.Description))
            metadata["description"] = chart.Description;
        if (!string.IsNullOrWhiteSpace(chart.Type))
            metadata["type"] = chart.Type;
        if (!string.IsNullOrWhiteSpace(chart.KubeVersion))
            metadata["kubeVersion"] = chart.KubeVersion;
        if (!string.IsNullOrWhiteSpace(chart.Home))
            metadata["home"] = chart.Home;
        if (!string.IsNullOrWhiteSpace(chart.Icon))
            metadata["icon"] = chart.Icon;
        if (chart.Deprecated)
            metadata["deprecated"] = true;
        if (chart.Keywords is { Count: > 0 })
            metadata["keywords"] = chart.Keywords;
        if (chart.Sources is { Count: > 0 })
            metadata["sources"] = chart.Sources;
        if (chart.Maintainers is { Count: > 0 })
            metadata["maintainers"] = chart.Maintainers;
        if (chart.Annotations is { Count: > 0 })
            metadata["annotations"] = chart.Annotations;

        return JsonSerializer.SerializeToUtf8Bytes(metadata);
    }

    private static async Task<byte[]> ReadBoundedPushFileAsync(string path, long maxBytes, CancellationToken cancellationToken)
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
}
