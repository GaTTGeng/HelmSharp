# HelmSharp.Chart Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net8.0`, `net9.0`, `net10.0`

## `ChartArchiveLimitExceededException`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Chart` |
| Kind | `class` |
| Source | [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L30`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L30) |

```csharp
public sealed class ChartArchiveLimitExceededException : IOException
```

Thrown when chart archive loading or extraction exceeds a configured resource budget (HelmSharp.Chart.HelmChartArchiveLimits). The message reports only the limit kind and numeric magnitudes so untrusted archive content is never echoed.

### Constructors

```csharp
public ChartArchiveLimitExceededException(ChartArchiveLimitKind limit, long limitValue, long observedValue)
```

Source: [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L38)

Creates the exception for an exceeded budget.

**Parameters:**

- `limit`: Which budget was exceeded.
- `limitValue`: Configured bound in the limit's natural unit (bytes, count, depth, or max extracted bytes implied by the ratio).
- `observedValue`: Observed value that crossed the bound.

### Properties

```csharp
public ChartArchiveLimitKind Limit { get; }
```

Source: [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L47)

Gets the budget that was exceeded.

```csharp
public long LimitValue { get; }
```

Source: [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L50`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L50)

Gets the configured bound that was exceeded.

```csharp
public long ObservedValue { get; }
```

Source: [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L53)

Gets the observed value that crossed the bound.

## `ChartArchiveLimitKind`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Chart` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L4) |

```csharp
public enum ChartArchiveLimitKind
```

Identifies which chart-archive resource budget was exceeded.

### Enum members

```csharp
CompressedBytes = 0
```

Source: [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L7)

The compressed archive input exceeded HelmSharp.Chart.HelmChartArchiveLimits.MaxCompressedBytes.

```csharp
CompressionRatio = 4
```

Source: [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L19)

One archive stream expanded past HelmSharp.Chart.HelmChartArchiveLimits.MaxCompressionRatio times its compressed size.

```csharp
DependencyDepth = 5
```

Source: [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L22)

Packaged dependency nesting exceeded HelmSharp.Chart.HelmChartArchiveLimits.MaxDependencyDepth.

```csharp
EntryBytes = 2
```

Source: [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L13)

A single entry's extracted bytes exceeded HelmSharp.Chart.HelmChartArchiveLimits.MaxEntryBytes.

```csharp
EntryCount = 3
```

Source: [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L16)

The tar entry count (all entry kinds) exceeded HelmSharp.Chart.HelmChartArchiveLimits.MaxEntryCount.

```csharp
TotalExtractedBytes = 1
```

Source: [`src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/ChartArchiveLimitExceededException.cs#L10)

Decompressed bytes (headers, padding, and payloads) exceeded HelmSharp.Chart.HelmChartArchiveLimits.MaxTotalExtractedBytes.

## `HelmChart`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Chart` |
| Kind | `class` |
| Source | [`src/HelmSharp.Chart/HelmChartLoader.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L12) |

```csharp
public sealed class HelmChart
```

Chart metadata and contents loaded from a chart directory or a packaged .tgz archive, matching the shape Helm derives from Chart.yaml and the chart file layout (values.yaml, templates/, crds/, charts/).

### Properties

```csharp
public Dictionary<string, object?>? Annotations { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L56`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L56)

Arbitrary annotation map from Chart.yaml, including Helm's artifact hub metadata.

```csharp
public string ApiVersion { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L17)

Gets the chart metadata API version from Chart.yaml.

```csharp
public string? AppVersion { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L26)

Optional application version from Chart.yaml; informational only.

```csharp
public List<Dictionary<string, object?>> Crds { get; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L82`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L82)

Parsed CRD manifests from crds/, applied before templates during install.

```csharp
public List<HelmChartDependency> Dependencies { get; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L59`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L59)

Dependency declarations from Chart.yaml's dependencies list.

```csharp
public bool Deprecated { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L50`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L50)

Whether Chart.yaml marks the chart as deprecated.

```csharp
public string? Description { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L29`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L29)

Optional chart description from Chart.yaml.

```csharp
public Dictionary<string, byte[]> Files { get; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L79`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L79)

Non-template chart files keyed by chart-relative path, exposed to templates via .Files.

```csharp
public string? Home { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L32)

Optional project home page URL from Chart.yaml.

```csharp
public string? Icon { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L35`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L35)

Optional icon URL from Chart.yaml.

```csharp
public List<object?>? Keywords { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L41`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L41)

Keywords from Chart.yaml, used by chart repository search.

```csharp
public string? KubeVersion { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L53)

SemVer range of compatible Kubernetes versions from Chart.yaml (kubeVersion).

```csharp
public string? LockDigest { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L65`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L65)

Digest recorded in Chart.lock; identifies the locked dependency set.

```csharp
public List<HelmChartLockEntry> LockEntries { get; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L62`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L62)

Resolved dependency versions from Chart.lock, parallel to HelmSharp.Chart.HelmChart.Dependencies.

```csharp
public string? LockGenerated { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L68`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L68)

Timestamp recorded in Chart.lock when the lock file was generated.

```csharp
public List<object?>? Maintainers { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L44)

Maintainer entries from Chart.yaml. Entries are kept as raw YAML values.

```csharp
public string Name { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L20)

Chart name from Chart.yaml. Falls back to the chart path's file name when absent.

```csharp
public List<object?>? Sources { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L38)

Source repository URLs from Chart.yaml. Entries are kept as raw YAML values.

```csharp
public Dictionary<string, HelmChart> Subcharts { get; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L88`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L88)

Loaded subcharts keyed by chart name, or by dependency alias when Chart.yaml declares one. Sourced from directory subcharts under charts/ and from packaged dependency archives.

```csharp
public Dictionary<string, string> Templates { get; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L76`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L76)

Template file contents keyed by chart-relative path (for example templates/deploy.yaml).

```csharp
public string? Type { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L47)

Chart type from Chart.yaml; application or library.

```csharp
public string ValuesYaml { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L73`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L73)

Raw contents of values.yaml at the chart root. Empty when the chart ships no values file.

```csharp
public string Version { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L23`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L23)

SemVer chart version from Chart.yaml (not the application version).

## `HelmChartArchiveLimits`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Chart` |
| Kind | `class` |
| Source | [`src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L19) |

```csharp
public sealed class HelmChartArchiveLimits
```

Resource budgets enforced while reading chart archives (packaged .tgz charts and embedded dependency archives), covering decompression amplification (CWE-400/CWE-409). Extracted-byte and ratio budgets meter every decompressed byte the tar reader consumes (headers, padding, and payloads alike), and the entry-count budget covers every tar entry including directory and other structural entries, so archives with misleading size metadata or header-only floods cannot bypass enforcement.

**Remarks:** The HelmSharp.Chart.HelmChartArchiveLimits.Default profile fits real-world public charts (for example the ingress-nginx and cert-manager fixtures) while bounding untrusted input. Callers that load operator-supplied archives larger than the defaults can construct an instance with raised budgets; use that explicit options API only for trusted chart sources. All byte budgets are cumulative across a chart tree: nested packaged dependency archives share one extracted-byte and entry-count budget and are depth-limited.

### Properties

```csharp
public static HelmChartArchiveLimits Default { get; }
```

Source: [`src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L22)

Gets the conservative default budgets used when callers do not pass options.

```csharp
public long MaxCompressedBytes { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L28)

Gets or sets the maximum compressed archive size in bytes (the .tgz input). Default: 100 MiB.

```csharp
public double MaxCompressionRatio { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L53)

Gets or sets the maximum decompression amplification for one archive stream, expressed as decompressed-bytes ÷ compressed-bytes. Default: 200.

```csharp
public int MaxDependencyDepth { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L59`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L59)

Gets or sets the maximum nesting depth of packaged dependency archives (charts/*.tgz). Directory subcharts do not consume depth. Default: 10.

```csharp
public long MaxEntryBytes { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L40)

Gets or sets the maximum extracted size in bytes of a single archive entry. Default: 10 MiB.

```csharp
public int MaxEntryCount { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L47)

Gets or sets the maximum number of tar entries across the whole chart tree, counting every entry kind (regular files, directories, and other structural entries). Default: 10,000.

```csharp
public long MaxTotalExtractedBytes { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L35`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L35)

Gets or sets the maximum total decompressed bytes across the whole chart tree, including tar headers, padding, and nested packaged dependency archives. Default: 200 MiB.

### Methods

```csharp
public static HelmChartArchiveLimits ForTrustedCharts(long? maxCompressedBytes = null, long? maxTotalExtractedBytes = null, long? maxEntryBytes = null, int? maxEntryCount = null, double? maxCompressionRatio = null, int? maxDependencyDepth = null)
```

Source: [`src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L73`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartArchiveLimits.cs#L73)

Creates limits with every budget raised for trusted, operator-supplied chart archives that intentionally exceed the default profile (for example very large umbrella charts). Prefer keeping HelmSharp.Chart.HelmChartArchiveLimits.Default for untrusted input.

**Parameters:**

- `maxCompressedBytes`: Compressed archive cap in bytes, or null for no cap.
- `maxTotalExtractedBytes`: Total extracted-byte cap, or null for no cap.
- `maxEntryBytes`: Per-entry extracted-byte cap, or null for no cap.
- `maxEntryCount`: Tar entry count cap (all entry kinds), or null for no cap.
- `maxCompressionRatio`: Per-archive amplification ratio cap, or null for no cap.
- `maxDependencyDepth`: Packaged dependency depth cap, or null for no cap.

**Returns:** A limits instance with the requested raised budgets.

## `HelmChartDependency`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Chart` |
| Kind | `class` |
| Source | [`src/HelmSharp.Chart/HelmChartDependency.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartDependency.cs#L7) |

```csharp
public sealed class HelmChartDependency
```

A dependency declared in Chart.yaml, including the enablement rules Helm applies to decide whether the subchart is rendered.

### Properties

```csharp
public string? Alias { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartDependency.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartDependency.cs#L37)

Alternate name the dependency is exposed under in .Values, .Subcharts, and template paths. When null, HelmSharp.Chart.HelmChartDependency.Name is used.

```csharp
public string? Condition { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartDependency.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartDependency.cs#L16)

Dotted values path (for example subchart.enabled) that toggles the dependency.

```csharp
public bool Enabled { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmChartDependency.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartDependency.cs#L26)

Declared enablement from Chart.yaml's enabled field. Defaults to true; only an explicit false disables the dependency (Helm treats other spellings as enabled).

```csharp
public List<object?>? ImportValues { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmChartDependency.cs#L31`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartDependency.cs#L31)

Values the dependency exports into the parent scope (Chart.yaml import-values).

```csharp
public string Name { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartDependency.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartDependency.cs#L10)

Dependency chart name as it appears under the parent's charts/ directory.

```csharp
public string? Repository { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartDependency.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartDependency.cs#L14)

Repository URL, configured repo alias (@name), or file:// path.

```csharp
public List<string>? Tags { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmChartDependency.cs#L21`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartDependency.cs#L21)

Values keys under tags that enable the dependency. Any truthy tag enables it; explicit falsy tags disable it when no condition rule matches.

```csharp
public string? Version { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartDependency.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartDependency.cs#L12)

Required chart version, expressed as a SemVer constraint (for example ^1.2.0).

## `HelmChartLoader`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Chart` |
| Kind | `class` |
| Source | [`src/HelmSharp.Chart/HelmChartLoader.cs#L94`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L94) |

```csharp
public static class HelmChartLoader
```

Loads Helm charts from unpacked directories or packaged archives into HelmSharp.Chart.HelmChart models.

### Methods

```csharp
public static Task<HelmChart> LoadAsync(string chartPath, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L106`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L106)

Loads a chart from a directory or a .tgz/.tar.gz archive using HelmSharp.Chart.HelmChartArchiveLimits.Default.

**Parameters:**

- `chartPath`: Chart directory path, or path to a packaged chart archive.
- `cancellationToken`: Cancels file reads and recursive subchart loading.

**Returns:** The fully loaded chart, including subcharts and CRDs.

**Exceptions:**

- `System.InvalidOperationException`: Thrown when Chart.yaml is missing from the chart.
- `System.IO.InvalidDataException`: Thrown when an archive entry lies outside the chart root or a dependency archive is corrupt.
- `HelmSharp.Chart.ChartArchiveLimitExceededException`: Thrown when a decompression resource limit is exceeded.

```csharp
public static Task<HelmChart> LoadAsync(string chartPath, HelmChartArchiveLimits? archiveLimits, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Chart/HelmChartLoader.cs#L122`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLoader.cs#L122)

Loads a chart from a directory or a .tgz/.tar.gz archive with explicit decompression budgets. Null applies HelmSharp.Chart.HelmChartArchiveLimits.Default. Use HelmSharp.Chart.HelmChartArchiveLimits.ForTrustedCharts(System.Nullable{System.Int64},System.Nullable{System.Int64},System.Nullable{System.Int64},System.Nullable{System.Int32},System.Nullable{System.Double},System.Nullable{System.Int32}) or a custom instance for trusted archives that exceed the default profile.

**Parameters:**

- `chartPath`: Chart directory path, or path to a packaged chart archive.
- `archiveLimits`: Resource budgets enforced while reading chart archives; null applies the defaults.
- `cancellationToken`: Cancels file reads and recursive subchart loading.

**Returns:** The fully loaded chart, including subcharts and CRDs.

**Exceptions:**

- `System.InvalidOperationException`: Thrown when Chart.yaml is missing from the chart.
- `System.IO.InvalidDataException`: Thrown when an archive entry lies outside the chart root or a dependency archive is corrupt.
- `HelmSharp.Chart.ChartArchiveLimitExceededException`: Thrown when a decompression resource limit is exceeded.

## `HelmChartLockEntry`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Chart` |
| Kind | `class` |
| Source | [`src/HelmSharp.Chart/HelmChartLockEntry.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLockEntry.cs#L7) |

```csharp
public sealed class HelmChartLockEntry
```

One dependency pin from Chart.lock: the exact resolved version Helm recorded for a Chart.yaml dependency.

### Properties

```csharp
public string? Digest { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLockEntry.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLockEntry.cs#L16)

Content digest recorded for the locked artifact, used to detect drift.

```csharp
public string Name { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLockEntry.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLockEntry.cs#L10)

Dependency chart name.

```csharp
public string? Repository { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLockEntry.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLockEntry.cs#L14)

Repository URL or alias the dependency was locked against.

```csharp
public string Version { get; init; }
```

Source: [`src/HelmSharp.Chart/HelmChartLockEntry.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmChartLockEntry.cs#L12)

Exact resolved chart version, not a constraint range.

## `HelmValues`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Chart` |
| Kind | `class` |
| Source | [`src/HelmSharp.Chart/HelmValues.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValues.cs#L10) |

```csharp
public static class HelmValues
```

Builds the effective values tree for a chart using Helm's coalesce algorithm: chart defaults, dependency defaults, user overrides, import-values, and global propagation.

### Methods

```csharp
public static Task<Dictionary<string, object?>> BuildAsync(HelmChart chart, HelmValuesOptions options, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Chart/HelmValues.cs#L70`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValues.cs#L70)

Builds values from a snapshot of the supplied options. Starting with chart defaults, apply ValuesFile, ValuesFiles in order, ValuesContent, SetFileValues, SetStringValues, SetValues and finally SetJsonValues. Later sources win at the same path.

**Parameters:**

- `chart`: Root chart to coalesce.
- `options`: Pass empty options for chart defaults. Each call snapshots the inputs before reading files.
- `cancellationToken`: Cancels values file reads. An in-memory build does not poll this token.

**Returns:** A fresh mutable values map suitable for rendering.

**Exceptions:**

- `System.ArgumentNullException`: The chart or options are null.
- `System.ArgumentException`: An override key is invalid, its value is null, or a file path is invalid.
- `System.IO.IOException`: A values file is missing or cannot be read.
- `System.UnauthorizedAccessException`: Access to a values file was denied.
- `YamlDotNet.Core.YamlException`: A YAML source could not be parsed. The error identifies the source without quoting its contents.
- `System.OperationCanceledException`: A values file read was cancelled.

```csharp
public static Task<Dictionary<string, object?>> BuildAsync(HelmChart chart, IEnumerable<string>? valuesFiles, string? valuesContent, Dictionary<string, string>? setValues, Dictionary<string, string>? setFileValues, Dictionary<string, string>? setStringValues, Dictionary<string, string>? setJsonValues, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Chart/HelmValues.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValues.cs#L25)

Builds merged values following Helm's precedence order (lowest to highest): chart defaults → subchart defaults → values files (in order) → values content → --set-file → --set-string → --set → --set-json.

**Parameters:**

- `chart`: Root chart whose values.yaml supplies the defaults.
- `valuesFiles`: Values files applied in order (equivalent to repeated -f/--values).
- `valuesContent`: Inline YAML applied after all values files.
- `setValues`: Key/value overrides with YAML scalar coercion (--set), highest precedence after --set-json.
- `setFileValues`: Raw file content overrides (--set-file); lowest precedence among set flags.
- `setStringValues`: String-forced overrides (--set-string); no type coercion.
- `setJsonValues`: JSON-parsed overrides (--set-json); highest precedence.
- `cancellationToken`: Cancels values file reads.

**Returns:** The coalesced values map, including per-dependency subtrees and merged global.

```csharp
public static Task<Dictionary<string, object?>> BuildAsync(HelmChart chart, string? valuesFile, string? valuesContent, Dictionary<string, string>? setValues, Dictionary<string, string>? setFileValues, Dictionary<string, string>? setStringValues, Dictionary<string, string>? setJsonValues, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Chart/HelmValues.cs#L428`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValues.cs#L428)

Builds merged values. Convenience overload that accepts a single values file. Equivalent to calling HelmSharp.Chart.HelmValues.BuildAsync(HelmSharp.Chart.HelmChart,System.Collections.Generic.IEnumerable{System.String},System.String,System.Collections.Generic.Dictionary{System.String,System.String},System.Collections.Generic.Dictionary{System.String,System.String},System.Collections.Generic.Dictionary{System.String,System.String},System.Collections.Generic.Dictionary{System.String,System.String},System.Threading.CancellationToken) with a single-element enumerable when valuesFile is non-null.

```csharp
public static Dictionary<string, object?> BuildSubchartValues(HelmChart subchart, Dictionary<string, object?> parentValues, string subchartName)
```

Source: [`src/HelmSharp.Chart/HelmValues.cs#L453`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValues.cs#L453)

Builds scoped values for a subchart. Extracts the subchart's portion from parent values and merges with the subchart's own defaults.

**Parameters:**

- `subchart`: Subchart whose values.yaml supplies the defaults.
- `parentValues`: Parent chart's coalesced values.
- `subchartName`: Key under which the subchart is scoped in parent values (dependency name or alias).

```csharp
public static string ToYaml(Dictionary<string, object?> values)
```

Source: [`src/HelmSharp.Chart/HelmValues.cs#L482`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValues.cs#L482)

Serializes a values map to YAML using Helm-compatible key ordering and quoting.

## `HelmValuesOptions`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Chart` |
| Kind | `class` |
| Source | [`src/HelmSharp.Chart/HelmValuesOptions.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValuesOptions.cs#L10) |

```csharp
public sealed class HelmValuesOptions
```

Mutable inputs for building chart values. Each call snapshots the collections, not the file contents. Reuse between calls is supported; do not mutate the inputs while they are being copied. Override keys use dotted names and optional list indices, for example servers[0].port.

### Properties

```csharp
public Dictionary<string, string>? SetFileValues { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmValuesOptions.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValuesOptions.cs#L22)

Raw contents for --set-file. Read the file first; passing a file name stores the name itself. Whitespace is preserved.

```csharp
public Dictionary<string, string>? SetJsonValues { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmValuesOptions.cs#L31`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValuesOptions.cs#L31)

Highest-precedence --set-json overrides. Objects and arrays become structured values; malformed JSON remains text.

```csharp
public Dictionary<string, string>? SetStringValues { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmValuesOptions.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValuesOptions.cs#L25)

Literal --set-string overrides, applied after SetFileValues. Use for tags such as 001 that must keep leading zeroes.

```csharp
public Dictionary<string, string>? SetValues { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmValuesOptions.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValuesOptions.cs#L28)

YAML-coerced --set overrides, applied after SetStringValues. For example, 2 becomes an integer.

```csharp
public string? ValuesContent { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmValuesOptions.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValuesOptions.cs#L19)

Inline YAML applied after the files. Maps merge recursively; scalars and lists replace earlier values.

```csharp
public string? ValuesFile { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmValuesOptions.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValuesOptions.cs#L13)

First YAML path, read at build time. Blank paths are ignored.

```csharp
public List<string>? ValuesFiles { get; set; }
```

Source: [`src/HelmSharp.Chart/HelmValuesOptions.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmValuesOptions.cs#L16)

Additional YAML paths in order, later files winning. Exact repeats of ValuesFile are skipped; other duplicates are read again.

## `HelmYaml`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Chart` |
| Kind | `class` |
| Source | [`src/HelmSharp.Chart/HelmYaml.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmYaml.cs#L14) |

```csharp
public static class HelmYaml
```

YAML parse/serialize helpers tuned for Helm parity: go-yaml v3 scalar typing, merge keys, deterministic key ordering, and Go-style null marshaling.

### Methods

```csharp
public static object? DeserializeAny(string yaml)
```

Source: [`src/HelmSharp.Chart/HelmYaml.cs#L54`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmYaml.cs#L54)

Deserializes any YAML value (scalar, list, or mapping) into its native .NET type. Returns null for YAML null / ~, string for quoted scalars, bool/long/double for typed scalars. Used by --set value coercion to match Helm's YAML-based parsing.

```csharp
public static Dictionary<string, object?> DeserializeDictionary(string? yaml)
```

Source: [`src/HelmSharp.Chart/HelmYaml.cs#L24`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmYaml.cs#L24)

Deserializes a YAML mapping into a case-insensitive dictionary. Returns an empty map for null, empty, or non-mapping documents.

```csharp
public static Dictionary<string, object?> DeserializeDictionary(string? yaml, StringComparer keyComparer)
```

Source: [`src/HelmSharp.Chart/HelmYaml.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmYaml.cs#L34)

Deserializes a YAML mapping using the supplied key comparer for every mapping level.

**Parameters:**

- `yaml`: YAML document to parse.
- `keyComparer`: Comparer used to identify mapping keys.

**Returns:** An empty map for null, empty, or non-mapping documents.

**Exceptions:**

- `System.ArgumentNullException`: keyComparer is null.

```csharp
public static string? GetString(IDictionary<string, object?> values, string key)
```

Source: [`src/HelmSharp.Chart/HelmYaml.cs#L284`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmYaml.cs#L284)

Reads a mapping entry as a string; returns null when the key is absent.

```csharp
public static object? Normalize(object? value)
```

Source: [`src/HelmSharp.Chart/HelmYaml.cs#L292`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmYaml.cs#L292)

Converts parser-shaped graphs (object-keyed dictionaries, nested lists) into the string-keyed dictionary / list shapes the rest of the library consumes.

```csharp
public static string Serialize(object? value)
```

Source: [`src/HelmSharp.Chart/HelmYaml.cs#L206`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Chart/HelmYaml.cs#L206)

Serializes a value to YAML matching Helm/Go output shape: map keys sorted alphabetically, ambiguous strings quoted, and null emitted as null.
