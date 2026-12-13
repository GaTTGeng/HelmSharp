using System.Text.Json;
using HelmSharp.Repo;
using static HelmSharp.Action.RepositoryQueryCatalog;
using YamlDotNet.Core;

namespace HelmSharp.Action;

/// <summary>
/// Read-only repository, package and version queries. Only Artifact Hub search contacts a service.
/// Authorize callers before returning identities. Caller cancellation throws; no operation writes to Kubernetes.
/// </summary>
public sealed class HelmRepositoryQueries
{
    private readonly HelmRepositoryOptions _locations;
    private readonly HubSearchOperation _hub;

    /// <summary>Uses the specified locations or Helm's configured defaults. Missing directories are not created.</summary>
    public HelmRepositoryQueries(string? repositoryConfigPath = null, string? cacheDirectory = null)
        : this(new HelmRepositoryOptions { RepositoryConfigPath = repositoryConfigPath, CacheDirectory = cacheDirectory },
            HubSearchOperation.Shared)
    {
        if (repositoryConfigPath is not null) ArgumentException.ThrowIfNullOrWhiteSpace(repositoryConfigPath);
        if (cacheDirectory is not null) ArgumentException.ThrowIfNullOrWhiteSpace(cacheDirectory);
    }

    internal HelmRepositoryQueries(HelmRepositoryOptions locations, HubSearchOperation hub)
    {
        _locations = locations;
        _hub = hub;
    }

    /// <summary>Returns configured names and HTTP(S) origins. No URL paths or repository settings are returned.</summary>
    public Task<HelmOperationResult<IReadOnlyList<HelmRepositorySummary>>> RepoListResultAsync(
        CancellationToken cancellationToken = default)
        => QueryAsync<HelmRepositorySummary>(nameof(IHelmClient.RepoListAsync), cancellationToken, async result =>
        {
            var catalog = await ReadAsync(_locations, cancellationToken);
            if (catalog.Omitted)
                result.Report("repository.omitted");
            result.Items.AddRange(catalog.Entries);
        });

    /// <summary>Searches local indexes by name or description. Direct URLs require the cache-writing command API.</summary>
    public Task<HelmOperationResult<IReadOnlyList<HelmRepositoryMatch>>> SearchRepoResultAsync(
        string keyword, string? repoUrl = null, CancellationToken cancellationToken = default)
        => QueryAsync<HelmRepositoryMatch>(nameof(IHelmClient.SearchRepoAsync), cancellationToken, async result =>
        {
            ArgumentNullException.ThrowIfNull(keyword);
            if (repoUrl is not null)
            {
                result.Report("validation.unsupported", field: "RepoUrl");
                return;
            }

            var catalog = await ReadAsync(_locations, cancellationToken);
            if (catalog.Omitted)
                result.Report("repository.omitted");
            if (catalog.Entries.Count == 0)
            {
                result.Report("repository.unconfigured");
                return;
            }

            var cache = HelmChartRepository.ResolveCacheDirectory(_locations);
            var skipped = 0;
            foreach (var entry in catalog.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var file = Path.Combine(cache, HelmChartRepository.GetRepositoryIndexCacheFileName(entry.Name));
                try
                {
                    var index = HelmChartRepository.ParseRepoIndex(await File.ReadAllTextAsync(file, cancellationToken));
                    foreach (var chart in HelmChartRepository.SearchIndex(index, keyword, repositoryName: null))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (!IsIdentity(chart.Name) || !IsIdentity(chart.Version))
                        {
                            result.Report("repository.omitted");
                            continue;
                        }

                        result.Items.Add(new(entry.Name, chart.Name, chart.Version));
                    }
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or YamlException)
                {
                    skipped++;
                }
            }

            if (skipped > 0)
                result.Report(skipped == catalog.Entries.Count ? "repository.cache_unavailable" : "repository.cache_skipped");
            result.Items.Sort((left, right) =>
            {
                var comparison = string.Compare(left.Repository, right.Repository, StringComparison.OrdinalIgnoreCase);
                if (comparison != 0) return comparison;
                comparison = string.Compare(left.Chart, right.Chart, StringComparison.OrdinalIgnoreCase);
                if (comparison != 0) return comparison;
                comparison = string.CompareOrdinal(left.Repository, right.Repository);
                return comparison != 0 ? comparison : string.CompareOrdinal(left.Chart, right.Chart);
            });
        });

    /// <summary>Searches Artifact Hub once, returning at most twenty package identities in response order.</summary>
    public Task<HelmOperationResult<IReadOnlyList<HelmHubMatch>>> SearchHubResultAsync(
        string keyword, CancellationToken cancellationToken = default)
        => QueryAsync<HelmHubMatch>(nameof(IHelmClient.SearchHubAsync), cancellationToken, async result =>
        {
            ArgumentNullException.ThrowIfNull(keyword);
            if (string.IsNullOrWhiteSpace(keyword))
            {
                result.Report("validation.invalid_option", field: "Keyword");
                return;
            }

            using var response = await _hub.QueryAsync(keyword, cancellationToken);
            response.EnsureSuccessStatusCode();
            using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var data = await JsonDocument.ParseAsync(input, cancellationToken: cancellationToken);
            if (data.RootElement.ValueKind != JsonValueKind.Object ||
                !data.RootElement.TryGetProperty("packages", out var packages) || packages.ValueKind != JsonValueKind.Array)
            {
                result.Report("hub.invalid_response");
                return;
            }

            foreach (var package in packages.EnumerateArray().Take(20))
            {
                var name = StringField(package, "name");
                var version = StringField(package, "version");
                if (!IsIdentity(name) || !IsIdentity(version))
                {
                    result.Report("hub.invalid_response");
                    return;
                }

                var repository = package.TryGetProperty("repository", out var nested) ? StringField(nested, "name") : null;
                result.Items.Add(new(name, version, IsIdentity(repository) ? repository : null));
            }
        });

    /// <summary>Returns the product version without reading environment settings or executing the CLI.</summary>
    public Task<HelmOperationResult<HelmProductVersion>> VersionResultAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new HelmOperationResult<HelmProductVersion>(
            true, new(EnvironmentOperation.ProductVersion), [], HelmClusterMutation.None));
    }

    private sealed class Query<T>(string operation)
    {
        internal List<T> Items { get; } = [];
        internal List<HelmDiagnostic> Diagnostics { get; } = [];

        internal void Report(string code, int? status = null, string? field = null)
        {
            if (Diagnostics.Any(d => d.Code == code)) return;
            Diagnostics.Add(new(operation, code, field is null ? HelmOperationPhase.Load : HelmOperationPhase.Validate,
                httpStatus: status is >= 100 and <= 599 ? status : null, field: field));
        }
    }

    private static async Task<HelmOperationResult<IReadOnlyList<T>>> QueryAsync<T>(
        string operation, CancellationToken token, Func<Query<T>, Task> execute)
    {
        token.ThrowIfCancellationRequested();
        var query = new Query<T>(operation);
        var hub = operation == nameof(IHelmClient.SearchHubAsync);
        try
        {
            await execute(query);
        }
        catch (OperationCanceledException error) when (hub && error.InnerException is TimeoutException)
        {
            query.Report("operation.timeout");
        }
        catch (HttpRequestException error) when (hub)
        {
            var status = (int?)error.StatusCode;
            query.Report(status is 401 or 403 ? "hub.denied" : "hub.unavailable", status);
        }
        catch (Exception error) when (error is InvalidDataException or YamlException or JsonException)
        {
            query.Report(hub ? "hub.invalid_response" : "repository.invalid");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            query.Report(hub ? "hub.unavailable" : "operation.io");
        }

        token.ThrowIfCancellationRequested();
        var success = !query.Diagnostics.Any(d => d.Severity == HelmDiagnosticSeverity.Error);
        return new(success, success ? query.Items.AsReadOnly() : null, query.Diagnostics, HelmClusterMutation.None);
    }
}
