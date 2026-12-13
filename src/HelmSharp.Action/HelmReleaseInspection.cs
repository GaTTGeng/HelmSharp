using HelmSharp.Release;
using k8s;
using k8s.Autorest;
using k8s.Exceptions;
using YamlDotNet.Core;

namespace HelmSharp.Action;

/// <summary>
/// Reads stored release data through the built-in read-only session. Each call opens one
/// reader with the current provider options and returns a snapshot, never command text.
/// </summary>
/// <remarks>
/// Authorize access to the selected release and payload before returning it to a caller.
/// These reads never write to the cluster. Caller cancellation throws rather than returning a result.
/// </remarks>
public sealed class HelmReleaseInspection
{
    private readonly OperationContextFactory _contexts;
    private readonly Func<HelmExecutionOptions, CancellationToken, Task<IReleaseReader>> _openReader;

    /// <summary>Uses the built-in client's Kubernetes configuration and release store.</summary>
    /// <param name="optionsProvider">Application-owned options resolved separately for each read.</param>
    public HelmReleaseInspection(IHelmOptionsProvider optionsProvider)
        : this(optionsProvider, new ReleaseSessionFactory(KubernetesClientFactory.CreateAsync).OpenReaderAsync)
    {
    }

    internal HelmReleaseInspection(
        IHelmOptionsProvider optionsProvider,
        Func<HelmExecutionOptions, CancellationToken, Task<IReleaseReader>> openReader)
    {
        ArgumentNullException.ThrowIfNull(optionsProvider);
        _contexts = new OperationContextFactory(optionsProvider);
        _openReader = openReader;
    }

    /// <summary>Lists deployed releases in store order. No matches is a successful empty list.</summary>
    /// <param name="namespace">Namespace to read, or null for the configured default.</param>
    /// <param name="allNamespaces">Explicitly request an all-namespace read instead.</param>
    /// <param name="selector">Comma-separated exact key=value terms.</param>
    /// <param name="limit">A positive limit applies after filtering. Otherwise all matches are returned.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async Task<HelmOperationResult<IReadOnlyList<HelmReleaseSummary>>> ListReleasesResultAsync(
        string? @namespace = null,
        bool allNamespaces = false,
        string? selector = null,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        const string operation = nameof(IHelmClient.ListReleasesAsync);
        cancellationToken.ThrowIfCancellationRequested();
        if (!ReleaseInspector.TryParseExactLabelSelector(selector, out var terms))
            return Failure<IReadOnlyList<HelmReleaseSummary>>(operation, "validation.unsupported", field: "Selector");

        return await ReadAsync(operation, @namespace, allNamespaces, async (reader, ns) =>
        {
            var records = await reader.ListAsync(ns, allNamespaces, cancellationToken);
            var matches = ReleaseInspector.FilterReleases(records, terms, limit);
            return Success<IReadOnlyList<HelmReleaseSummary>>(
                Array.AsReadOnly(matches.Select(record => new HelmReleaseSummary(record)).ToArray()));
        }, cancellationToken);
    }

    /// <summary>Returns ordered history including failed, superseded and uninstalled revisions.</summary>
    public Task<HelmOperationResult<IReadOnlyList<HelmRevisionSummary>>> HistoryResultAsync(
        string releaseName, string? @namespace = null, CancellationToken cancellationToken = default)
        => ReadHistoryAsync(nameof(IHelmClient.HistoryAsync), releaseName, @namespace, 0,
            static (history, _) => Success<IReadOnlyList<HelmRevisionSummary>>(
                Array.AsReadOnly(history.Select(record => new HelmRevisionSummary(record)).ToArray())), cancellationToken);

    /// <summary>Reads status and optional notes. Zero selects the highest stored revision, regardless of status.</summary>
    public Task<HelmOperationResult<HelmReleaseStatus>> StatusResultAsync(
        string releaseName, string? @namespace = null, int revision = 0,
        CancellationToken cancellationToken = default)
        => InspectAsync(revision == 0 ? nameof(IHelmClient.StatusAsync) : nameof(IHelmClient.StatusRevisionAsync),
            releaseName, @namespace, revision, static (record, _) => Success(new HelmReleaseStatus(record)), cancellationToken);

    /// <summary>Reads user or computed values. Reconstruction for older records returns a warning.</summary>
    /// <param name="releaseName">Release to inspect.</param>
    /// <param name="namespace">Namespace to read, or null for the configured default.</param>
    /// <param name="allValues">Include chart defaults instead of returning user values alone.</param>
    /// <param name="revision">Stored revision, or zero for the highest stored revision.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public Task<HelmOperationResult<HelmReleaseValues>> GetValuesResultAsync(
        string releaseName, string? @namespace = null, bool allValues = false, int revision = 0,
        CancellationToken cancellationToken = default)
    {
        var operation = revision == 0 ? nameof(IHelmClient.GetValuesAsync) : nameof(IHelmClient.GetValuesRevisionAsync);
        return InspectAsync(operation, releaseName, @namespace, revision, (record, _) =>
        {
            var yaml = ReleaseInspector.GetStoredValuesYaml(record, allValues, out var reconstructed);
            var values = new HelmReleaseValues(record, yaml, allValues);
            return reconstructed
                ? Success(values, new HelmDiagnostic(operation, "release.values_reconstructed", HelmOperationPhase.Load,
                    revision: record.Revision > 0 ? record.Revision : null))
                : Success(values);
        }, cancellationToken);
    }

    /// <summary>Reads the original manifest at a revision, or the latest stored revision for zero.</summary>
    public Task<HelmOperationResult<HelmStoredManifest>> GetManifestResultAsync(
        string releaseName, string? @namespace = null, int revision = 0,
        CancellationToken cancellationToken = default)
        => InspectAsync(nameof(IHelmClient.GetManifestAsync), releaseName, @namespace, revision,
            static (record, _) => Success(new HelmStoredManifest(record)), cancellationToken);

    /// <summary>Reads optional notes at a revision, or the latest stored revision for zero.</summary>
    public Task<HelmOperationResult<HelmStoredNotes>> GetNotesResultAsync(
        string releaseName, string? @namespace = null, int revision = 0,
        CancellationToken cancellationToken = default)
        => InspectAsync(nameof(IHelmClient.GetNotesAsync), releaseName, @namespace, revision,
            static (record, _) => Success(new HelmStoredNotes(record)), cancellationToken);

    /// <summary>Inspects hooks without running them. Zero selects the latest stored revision.</summary>
    public Task<HelmOperationResult<HelmReleaseHooks>> GetHooksResultAsync(
        string releaseName, string? @namespace = null, int revision = 0,
        CancellationToken cancellationToken = default)
        => InspectAsync(nameof(IHelmClient.GetHooksAsync), releaseName, @namespace, revision,
            static (record, ns) => Success(new HelmReleaseHooks(record, ns)), cancellationToken);

    /// <summary>Reads metadata, manifest and user values together. Zero selects the latest stored revision.</summary>
    public Task<HelmOperationResult<HelmReleaseSnapshot>> GetAllResultAsync(
        string releaseName, string? @namespace = null, int revision = 0,
        CancellationToken cancellationToken = default)
        => InspectAsync(nameof(IHelmClient.GetAllAsync), releaseName, @namespace, revision,
            static (record, _) => Success(new HelmReleaseSnapshot(record)), cancellationToken);

    private Task<HelmOperationResult<T>> InspectAsync<T>(
        string operation, string releaseName, string? namespaceName, int revision,
        Func<HelmReleaseRecord, string, HelmOperationResult<T>> project, CancellationToken cancellationToken) where T : class
        => ReadHistoryAsync(operation, releaseName, namespaceName, revision, (history, ns) =>
        {
            var record = ReleaseInspector.SelectRevision(history, revision);
            return record is null ? Failure<T>(operation, "release.revision_missing") : project(record, ns);
        }, cancellationToken);

    private async Task<HelmOperationResult<T>> ReadHistoryAsync<T>(
        string operation, string releaseName, string? namespaceName, int revision,
        Func<IReadOnlyList<HelmReleaseRecord>, string, HelmOperationResult<T>> project,
        CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(releaseName);
        // History uses the release name as a single Kubernetes label value.
        if (releaseName.Length is 0 or > 63 || !char.IsAsciiLetterOrDigit(releaseName[0]) ||
            !char.IsAsciiLetterOrDigit(releaseName[^1]) ||
            releaseName.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '.' or '_')))
            return Failure<T>(operation, "validation.invalid_option", field: "ReleaseName");
        if (revision < 0)
            return Failure<T>(operation, "validation.invalid_option", field: "Revision");

        return await ReadAsync(operation, namespaceName, false, async (reader, ns) =>
        {
            var history = await reader.HistoryAsync(releaseName, ns, cancellationToken);
            return history.Count == 0 ? Failure<T>(operation, "release.not_found") : project(history, ns);
        }, cancellationToken);
    }

    private async Task<HelmOperationResult<T>> ReadAsync<T>(
        string operation, string? namespaceName, bool allNamespaces,
        Func<IReleaseReader, string, Task<HelmOperationResult<T>>> read, CancellationToken cancellationToken) where T : class
    {
        HelmOperationResult<T> result;
        try
        {
            var context = await _contexts.CreateAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var ns = context.ResolveNamespace(namespaceName);
            if (!allNamespaces && string.IsNullOrWhiteSpace(ns))
                return Failure<T>(operation, "validation.invalid_option", field: "Namespace");

            using var reader = await _openReader(context.Options, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                result = await read(reader, ns);
            }
            catch (Exception error) when (error is HelmReleaseStoreException or YamlException or InvalidDataException)
            {
                result = Failure<T>(operation, "storage.read");
            }
        }
        catch (HttpOperationException error)
        {
            result = KubernetesFailure<T>(operation, (int?)error.Response?.StatusCode);
        }
        catch (KubernetesException error)
        {
            result = KubernetesFailure<T>(operation, error.Status?.Code);
        }
        catch (HttpRequestException error)
        {
            result = KubernetesFailure<T>(operation, (int?)error.StatusCode);
        }
        catch (Exception error) when (error is KubeConfigException or YamlException)
        {
            result = Failure<T>(operation, "kube.failed");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            result = Failure<T>(operation, "operation.io");
        }

        // A provider can finish a read (or report a transport error) after cancellation.
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    private static HelmOperationResult<T> KubernetesFailure<T>(string operation, int? status) where T : class
        => Failure<T>(operation, status == 403 ? "kube.forbidden" : "kube.failed",
            httpStatus: status is >= 100 and <= 599 ? status : null);

    private static HelmOperationResult<T> Success<T>(T value, params HelmDiagnostic[] diagnostics) where T : class
        => new(true, value, diagnostics, HelmClusterMutation.None);

    private static HelmOperationResult<T> Failure<T>(
        string operation, string code, string? field = null, int? httpStatus = null) where T : class
    {
        var phase = field is null ? HelmOperationPhase.Load : HelmOperationPhase.Validate;
        return new(false, null, [new HelmDiagnostic(operation, code, phase, httpStatus: httpStatus, field: field)],
            HelmClusterMutation.None);
    }
}
