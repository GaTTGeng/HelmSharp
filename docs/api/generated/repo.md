# HelmSharp.Repo Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net8.0`, `net9.0`, `net10.0`

## `HelmChartRepository`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Repo` |
| Kind | `class` |
| Source | [`src/HelmSharp.Repo/HelmChartRepository.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L19) |

```csharp
public sealed class HelmChartRepository : IDisposable
```

Chart repository client for downloading charts from HTTP repositories and OCI registries.

### Constructors

```csharp
public HelmChartRepository(HelmRepositoryOptions options)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L49`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L49)

Creates a repository client with explicit configuration and cache locations.

**Parameters:**

- `options`: Cache/config locations and Helm environment overrides.

```csharp
public HelmChartRepository(string? cacheDir = null)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L38)

Creates a repository client using Helm-compatible environment settings and defaults.

**Parameters:**

- `cacheDir`: Optional cache and configuration directory. When null, Helm's standard cache locations are used ($HELM_CACHE_HOME, then platform defaults).

### Properties

```csharp
public string CacheDirectory { get; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L101`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L101)

Gets the directory used for downloaded charts and repository indexes.

```csharp
public string RepositoryConfigPath { get; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L104`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L104)

Gets the Helm-compatible repositories.yaml configuration path.

### Methods

```csharp
public Task AddRepositoryAsync(string name, string url, string? username = null, string? password = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L189`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L189)

Registers a chart repository in the Helm-compatible repositories.yaml. Adding an identical existing entry is a no-op; a conflicting entry with the same name must be removed first.

**Parameters:**

- `name`: Repository short name used in repo/chart references.
- `url`: Repository base URL; index.yaml is appended when fetching.
- `username`: Optional basic-auth username.
- `password`: Optional basic-auth password.
- `cancellationToken`: Cancels config file IO.

```csharp
public void Dispose()
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1862`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1862)

Disposes the underlying HTTP client and OCI registry client.

```csharp
public Task<HelmRepoIndex> FetchRepoIndexAsync(HelmRepository repository, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L409`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L409)

Fetches an index using the TLS and credential options configured for a repository.

**Parameters:**

- `repository`: Configured repository supplying URL, credentials, and TLS options.
- `cancellationToken`: Cancels the HTTP request.

```csharp
public Task<HelmRepoIndex> FetchRepoIndexAsync(string repoUrl, string? username = null, string? password = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L368`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L368)

Fetches index.yaml from a repository URL and caches it for offline search.

**Parameters:**

- `repoUrl`: Repository base URL; index.yaml is appended.
- `username`: Optional basic-auth username.
- `password`: Optional basic-auth password.
- `cancellationToken`: Cancels the HTTP request.

```csharp
public Task<HelmRepoIndex> FetchRepoIndexAsync(string repoUrl, string? username, string? password, string? repositoryName, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L383`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L383)

Fetches and caches a repository index using the provided repository name for the cache filename.

**Parameters:**

- `repoUrl`: Repository base URL; index.yaml is appended.
- `username`: Optional basic-auth username.
- `password`: Optional basic-auth password.
- `repositoryName`: Cache key; when null, the cache filename is derived from the URL.
- `cancellationToken`: Cancels the HTTP request.

```csharp
public Task<List<HelmRepository>> ListRepositoriesAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L234`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L234)

Lists configured repositories sorted by name.

```csharp
public Task<string> PullChartAsync(HelmPullRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L151`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L151)

Downloads a chart using an extensible request object (destination, untar, digest verification, credentials, and exact-version selection).

**Parameters:**

- `request`: Pull options; HelmSharp.Repo.HelmPullRequest.ChartReference is required.
- `cancellationToken`: Cancels the download.

**Returns:** Archive path, or the extracted chart directory when Untar is set.

**Exceptions:**

- `System.InvalidOperationException`: Thrown when the reference cannot be resolved to a downloadable chart.

```csharp
public Task<string> PullChartAsync(string chartRef, string? version = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L119`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L119)

Downloads a chart to a local directory. Supports: - Local paths (returned as-is) - HTTP/HTTPS chart repository URLs - OCI references (oci://registry/repo/chart)

**Parameters:**

- `chartRef`: Local path, direct archive URL, repository URL, or oci:// reference.
- `version`: Optional SemVer constraint or exact version; null selects the latest stable release.
- `cancellationToken`: Cancels the download.

**Returns:** Path to the local chart: unchanged for local inputs, the cached extraction directory for HTTP and OCI downloads.

```csharp
public Task<string> PushToOciAsync(string chartTgzPath, string registry, string repository, string tag, string? username = null, string? password = null, CancellationToken ct = default)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1749`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1749)

Pushes a packaged chart to an OCI registry using the Helm OCI media types (chart content layer, Helm config, OCI image manifest).

**Parameters:**

- `chartTgzPath`: Path to the packaged chart archive (.tgz).
- `registry`: Registry host, without scheme.
- `repository`: Repository path within the registry.
- `tag`: Image tag to publish under.
- `username`: Optional basic-auth username.
- `password`: Optional basic-auth password.
- `ct`: Cancels the upload.

**Returns:** The canonical oci://registry/repository:tag reference.

```csharp
public Task RemoveRepositoryAsync(string name, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L219`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L219)

Removes a repository from the configuration and deletes its cached index.

**Exceptions:**

- `System.InvalidOperationException`: Thrown when the repository name is not configured.

```csharp
public Task<List<HelmChartSearchResult>> SearchRepoAsync(string keyword, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L250`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L250)

Searches cached indexes for all configured repositories. This operation does not access the network. Run a repository update first to populate the caches.

**Parameters:**

- `keyword`: Substring matched against chart names and descriptions, case-insensitive.
- `cancellationToken`: Cancels cache file IO.

**Returns:** Matching charts, one entry per chart at its latest stable version, sorted by name.

```csharp
public Task<List<HelmChartSearchResult>> SearchRepoAsync(string repoUrl, string keyword, string? username = null, string? password = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L294`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L294)

Searches for charts in a repository by keyword, fetching the index from the network.

**Parameters:**

- `repoUrl`: Repository base URL.
- `keyword`: Substring matched against chart names and descriptions, case-insensitive.
- `username`: Optional basic-auth username.
- `password`: Optional basic-auth password.
- `cancellationToken`: Cancels the index fetch.

## `HelmChartSearchResult`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Repo` |
| Kind | `class` |
| Source | [`src/HelmSharp.Repo/HelmChartRepository.cs#L1983`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1983) |

```csharp
public class HelmChartSearchResult
```

A chart matched by repository search.

### Properties

```csharp
public string? AppVersion { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1995`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1995)

Application version of the matched chart version, when present.

```csharp
public string? Description { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1992`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1992)

Chart description, when present in the index entry.

```csharp
public string Name { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1986`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1986)

Chart name, prefixed with repo/ when searching all configured repositories.

```csharp
public string Version { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1989`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1989)

Latest stable version matching the search.

## `HelmChartVersion`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Repo` |
| Kind | `class` |
| Source | [`src/HelmSharp.Repo/HelmChartRepository.cs#L1948`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1948) |

```csharp
public class HelmChartVersion
```

One published chart version entry from a repository index.

### Properties

```csharp
public string? AppVersion { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1960`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1960)

Optional application version from Chart.yaml.

```csharp
public string? Created { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1966`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1966)

Publication timestamp of this version entry.

```csharp
public string? Description { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1957`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1957)

Optional chart description from Chart.yaml.

```csharp
public string? Digest { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1963`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1963)

Expected SHA-256 digest of the chart archive, used for download verification.

```csharp
public string Name { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1951`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1951)

Chart name.

```csharp
public List<string> Urls { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1969`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1969)

Download URLs for the chart archive; relative URLs resolve against the repository base.

```csharp
public string Version { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1954`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1954)

SemVer chart version.

## `HelmPullRequest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Repo` |
| Kind | `class` |
| Source | [`src/HelmSharp.Repo/HelmPullRequest.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmPullRequest.cs#L10) |

```csharp
public sealed class HelmPullRequest
```

Describes a chart pull operation from a traditional chart repository or direct archive URL.

### Properties

```csharp
public string ChartReference { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmPullRequest.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmPullRequest.cs#L13)

Gets or sets the chart reference, such as repo/chart or an archive URL.

```csharp
public string? Destination { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmPullRequest.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmPullRequest.cs#L19)

Gets or sets the requested archive output directory.

```csharp
public bool PassCredentialsAll { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmPullRequest.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmPullRequest.cs#L40)

Gets or sets whether repository credentials may be sent to chart archive URLs on other origins. The default is false, which limits credentials to the repository origin.

```csharp
public string? Password { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmPullRequest.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmPullRequest.cs#L34)

Gets or sets the repository password.

```csharp
public string? RepositoryUrl { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmPullRequest.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmPullRequest.cs#L28)

Gets or sets an explicit repository URL used to resolve the chart reference.

```csharp
public bool Untar { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmPullRequest.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmPullRequest.cs#L22)

Gets or sets whether extraction of the downloaded archive is requested. The default is false.

```csharp
public string? UntarDirectory { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmPullRequest.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmPullRequest.cs#L25)

Gets or sets the requested extraction directory.

```csharp
public string? Username { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmPullRequest.cs#L31`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmPullRequest.cs#L31)

Gets or sets the repository username.

```csharp
public bool VerifyDigest { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmPullRequest.cs#L43`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmPullRequest.cs#L43)

Gets or sets whether repository-provided archive digest validation is requested. The default is true.

```csharp
public string? Version { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmPullRequest.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmPullRequest.cs#L16)

Gets or sets an exact version or semantic version constraint. The latest stable version is selected by default.

## `HelmRepoIndex`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Repo` |
| Kind | `class` |
| Source | [`src/HelmSharp.Repo/HelmChartRepository.cs#L1925`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1925) |

```csharp
public class HelmRepoIndex
```

A parsed chart repository index.yaml (Helm repository index format v1).

### Properties

```csharp
public string ApiVersion { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1928`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1928)

Index format version; Helm emits v1.

```csharp
public Dictionary<string, List<HelmChartVersion>> Entries { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1934`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1934)

Chart name to published version entries, newest content as published by the repository.

```csharp
public string Generated { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1931`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1931)

Timestamp of when the index was generated.

## `HelmRepoIndexDiagnostic`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Repo` |
| Kind | `record class` |
| Source | [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L372`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L372) |

```csharp
public sealed record HelmRepoIndexDiagnostic
```

Describes an invalid chart package skipped while generating a repository index.

**Parameters:**

- `PackagePath`: The invalid chart package path.
- `Message`: The diagnostic message describing why the package was skipped.
- `Exception`: The underlying exception.

### Constructors

```csharp
public HelmRepoIndexDiagnostic(string PackagePath, string Message, Exception Exception)
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L372`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L372)

Describes an invalid chart package skipped while generating a repository index.

**Parameters:**

- `PackagePath`: The invalid chart package path.
- `Message`: The diagnostic message describing why the package was skipped.
- `Exception`: The underlying exception.

### Properties

```csharp
public Exception Exception { get; init; }
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L375`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L375)

The underlying exception.

```csharp
public string Message { get; init; }
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L374`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L374)

The diagnostic message describing why the package was skipped.

```csharp
public string PackagePath { get; init; }
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L373`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L373)

The invalid chart package path.

## `HelmRepoIndexGenerationResult`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Repo` |
| Kind | `record class` |
| Source | [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L362`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L362) |

```csharp
public sealed record HelmRepoIndexGenerationResult
```

Describes the generated repository index and packages that were skipped.

**Parameters:**

- `IndexPath`: The path to the generated index.yaml file.
- `Diagnostics`: Diagnostics for invalid chart packages skipped during indexing.

### Constructors

```csharp
public HelmRepoIndexGenerationResult(string IndexPath, IReadOnlyList<HelmRepoIndexDiagnostic> Diagnostics)
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L362`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L362)

Describes the generated repository index and packages that were skipped.

**Parameters:**

- `IndexPath`: The path to the generated index.yaml file.
- `Diagnostics`: Diagnostics for invalid chart packages skipped during indexing.

### Properties

```csharp
public IReadOnlyList<HelmRepoIndexDiagnostic> Diagnostics { get; init; }
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L364`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L364)

Diagnostics for invalid chart packages skipped during indexing.

```csharp
public string IndexPath { get; init; }
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L363`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L363)

The path to the generated index.yaml file.

## `HelmRepoIndexRequest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Repo` |
| Kind | `class` |
| Source | [`src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L12) |

```csharp
public sealed class HelmRepoIndexRequest
```

Describes generation of a Helm repository index.

### Properties

```csharp
public HelmChartArchiveLimits? ArchiveLimits { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L30`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L30)

Gets or sets the decompression budgets used to inspect chart archives; null applies the defaults.

```csharp
public string DirectoryPath { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L15`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L15)

Gets or sets the directory containing chart archives.

```csharp
public bool FailOnInvalidPackage { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L27)

Gets or sets whether an invalid chart archive fails generation. Invalid archives are skipped by default.

```csharp
public string? MergeIndexPath { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L21`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L21)

Gets or sets an existing index.yaml path whose entries are merged into the generated index.

```csharp
public string? OutputPath { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L24`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L24)

Gets or sets the generated index output path. By default, index.yaml is written under HelmSharp.Repo.HelmRepoIndexRequest.DirectoryPath.

```csharp
public string? Url { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexRequest.cs#L18)

Gets or sets the base URL prepended to generated chart archive URLs.

## `HelmRepoIndexer`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Repo` |
| Kind | `class` |
| Source | [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L10) |

```csharp
public static class HelmRepoIndexer
```

Repository index generator — matches `helm repo index`. Generates index.yaml from a directory of chart packages.

### Methods

```csharp
public static Task<string> GenerateIndexAsync(HelmRepoIndexRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L20)

Generates an index.yaml using an extensible request object.

**Parameters:**

- `request`: Directory, output path, base URL, merge index, and failure behavior.
- `cancellationToken`: Cancels package reads and index writing.

**Returns:** The path of the generated index file.

**Exceptions:**

- `System.IO.DirectoryNotFoundException`: Thrown when the chart directory does not exist.
- `System.IO.InvalidDataException`: Thrown when FailOnInvalidPackage is set and any package fails to index.

```csharp
public static Task<string> GenerateIndexAsync(string dirPath, string? url = null, CancellationToken ct = default)
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L88`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L88)

Generates an index.yaml for a directory containing .tgz chart packages. Writes index.yaml into the chart directory and returns its path.

**Parameters:**

- `dirPath`: Directory containing .tgz chart packages.
- `url`: Optional base URL prepended to each package's download URL.
- `ct`: Cancels package reads and index writing.

```csharp
public static Task<string> GenerateIndexAsync(string dirPath, string? url, CancellationToken ct, string? mergeIndexPath)
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L101`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L101)

Generates an index.yaml for a directory containing .tgz chart packages, optionally merging an existing index.

**Parameters:**

- `dirPath`: Directory containing .tgz chart packages.
- `url`: Optional base URL prepended to each package's download URL.
- `ct`: Cancels package reads and index writing.
- `mergeIndexPath`: Existing index whose version entries are preserved when not regenerated locally.

```csharp
public static Task<HelmRepoIndexGenerationResult> GenerateIndexWithDiagnosticsAsync(string dirPath, string? url = null, CancellationToken ct = default)
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L118`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L118)

Generates an index.yaml and returns diagnostics for packages that could not be indexed. Invalid packages are skipped and reported rather than failing the run.

**Parameters:**

- `dirPath`: Directory containing .tgz chart packages.
- `url`: Optional base URL prepended to each package's download URL.
- `ct`: Cancels package reads and index writing.

```csharp
public static Task<HelmRepoIndexGenerationResult> GenerateIndexWithDiagnosticsAsync(string dirPath, string? url, CancellationToken ct, string? mergeIndexPath)
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L131`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L131)

Generates an index.yaml and returns diagnostics for packages that could not be indexed, optionally merging an existing index.

**Parameters:**

- `dirPath`: Directory containing .tgz chart packages.
- `url`: Optional base URL prepended to each package's download URL.
- `ct`: Cancels package reads and index writing.
- `mergeIndexPath`: Existing index whose version entries are preserved when not regenerated locally.

```csharp
public static Task<HelmRepoIndexGenerationResult> GenerateIndexWithDiagnosticsAsync(string dirPath, string? url, CancellationToken ct, string? mergeIndexPath, HelmChartArchiveLimits? archiveLimits)
```

Source: [`src/HelmSharp.Repo/HelmRepoIndexer.cs#L153`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepoIndexer.cs#L153)

Generates an index.yaml and returns diagnostics using explicit chart archive budgets. Invalid packages are skipped and reported rather than failing the run.

**Parameters:**

- `dirPath`: Directory containing .tgz chart packages.
- `url`: Optional base URL prepended to each package's download URL.
- `ct`: Cancels package reads and index writing.
- `mergeIndexPath`: Existing index whose version entries are preserved when not regenerated locally.
- `archiveLimits`: Archive decompression budgets; null applies the defaults.

## `HelmRepository`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Repo` |
| Kind | `class` |
| Source | [`src/HelmSharp.Repo/HelmChartRepository.cs#L1877`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1877) |

```csharp
public class HelmRepository
```

A chart repository entry from the Helm-compatible repositories.yaml configuration.

### Properties

```csharp
public string? CaFile { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1898`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1898)

Optional custom CA bundle used in place of the system trust store.

```csharp
public string? CertFile { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1892`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1892)

Optional client certificate file for mutual TLS.

```csharp
public bool InsecureSkipTlsVerify { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1901`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1901)

Skips TLS certificate verification for this repository.

```csharp
public string? KeyFile { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1895`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1895)

Optional private key file paired with HelmSharp.Repo.HelmRepository.CertFile.

```csharp
public string Name { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1880`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1880)

Short name used in repo/chart references.

```csharp
public bool PassCredentialsAll { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1907`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1907)

Sends credentials to every request, including cross-origin redirects and chart archive URLs. When false, credentials only go to the repository origin.

```csharp
public string? Password { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1889`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1889)

Optional basic-auth password.

```csharp
public string Url { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1883`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1883)

Repository base URL; index.yaml is appended for index fetches.

```csharp
public string? Username { get; set; }
```

Source: [`src/HelmSharp.Repo/HelmChartRepository.cs#L1886`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmChartRepository.cs#L1886)

Optional basic-auth username.

## `HelmRepositoryOptions`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Repo` |
| Kind | `class` |
| Source | [`src/HelmSharp.Repo/HelmRepositoryOptions.cs#L9`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepositoryOptions.cs#L9) |

```csharp
public sealed class HelmRepositoryOptions
```

Configures the durable repository configuration and cache locations.

### Properties

```csharp
public HelmChartArchiveLimits? ArchiveLimits { get; init; }
```

Source: [`src/HelmSharp.Repo/HelmRepositoryOptions.cs#L33`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepositoryOptions.cs#L33)

Gets or sets the decompression budgets enforced when downloading and extracting chart archives. Null applies HelmSharp.Chart.HelmChartArchiveLimits.Default; raise them only for trusted chart sources.

```csharp
public string? CacheDirectory { get; init; }
```

Source: [`src/HelmSharp.Repo/HelmRepositoryOptions.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepositoryOptions.cs#L19)

Gets or sets the directory used for downloaded charts and repository indexes.

```csharp
public string? ConfigDirectory { get; init; }
```

Source: [`src/HelmSharp.Repo/HelmRepositoryOptions.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepositoryOptions.cs#L14)

Gets or sets the directory that contains repositories.yaml.

```csharp
public OciRegistryTransportOptions? OciTransportOptions { get; init; }
```

Source: [`src/HelmSharp.Repo/HelmRepositoryOptions.cs#L39`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepositoryOptions.cs#L39)

Gets or sets optional OCI registry transport options (TLS, custom CA, client certificates, proxy, plain HTTP, redirects, and timeouts) used for oci:// chart pulls.

```csharp
public IRegistryCredentialProvider? RegistryCredentialProvider { get; init; }
```

Source: [`src/HelmSharp.Repo/HelmRepositoryOptions.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepositoryOptions.cs#L44)

Gets or sets an optional credential provider used when authenticating to oci:// registries.

```csharp
public string? RepositoryConfigPath { get; init; }
```

Source: [`src/HelmSharp.Repo/HelmRepositoryOptions.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Repo/HelmRepositoryOptions.cs#L26)

Gets or sets the full path of the Helm-compatible repository configuration file. This takes precedence over HelmSharp.Repo.HelmRepositoryOptions.ConfigDirectory and HELM_REPOSITORY_CONFIG.
