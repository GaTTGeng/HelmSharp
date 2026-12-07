# HelmSharp.Release Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net8.0`, `net9.0`, `net10.0`

## `HelmReleaseHookRecord`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Release` |
| Kind | `record class` |
| Source | [`src/HelmSharp.Release/HelmReleaseRecord.cs#L93`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L93) |

```csharp
public sealed record HelmReleaseHookRecord
```

A hook resource and its most recent execution state within a release revision.

### Properties

```csharp
public IReadOnlyList<string> DeletePolicies { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L123`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L123)

Policies controlling when the hook resource is deleted (for example before-hook-creation).

```csharp
public IReadOnlyList<string> Events { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L108`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L108)

Hook events that trigger execution (for example pre-install, post-upgrade).

```csharp
public string Kind { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L99`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L99)

Resource kind of the hook (for example Job).

```csharp
public DateTimeOffset? LastRunCompletedAt { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L114`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L114)

When the last hook execution completed, if it finished.

```csharp
public string? LastRunPhase { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L117`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L117)

Phase of the last hook run (for example Succeeded or Failed).

```csharp
public DateTimeOffset? LastRunStartedAt { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L111`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L111)

When the last hook execution started, if it has run.

```csharp
public string Manifest { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L105`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L105)

Rendered hook manifest.

```csharp
public string Name { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L96`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L96)

Hook resource name.

```csharp
public IReadOnlyList<string> OutputLogPolicies { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L126`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L126)

Policies controlling whether hook logs are retained.

```csharp
public string Path { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L102`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L102)

Chart-relative template path that produced the hook.

```csharp
public int Weight { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L120`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L120)

Execution ordering weight; lower weights run first within an event.

## `HelmReleaseRecord`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Release` |
| Kind | `record class` |
| Source | [`src/HelmSharp.Release/HelmReleaseRecord.cs#L6`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L6) |

```csharp
public sealed record HelmReleaseRecord
```

One stored release revision, matching the fields of a Helm v3 release object.

### Properties

```csharp
public string? AppVersion { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L27)

Application version recorded in the chart snapshot, when present.

```csharp
public string? AppliedManifest { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L57`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L57)

Manifest documents known to have been applied before a failed revision was recorded. Null for Helm records and older records without this HelmSharp extension.

```csharp
public string? ChartApiVersion { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L30`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L30)

Chart metadata API version (v1 or v2) from the chart snapshot.

```csharp
public string? ChartDescription { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L33`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L33)

Chart description from the chart snapshot.

```csharp
public string? ChartKubeVersion { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L39`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L39)

Compatible Kubernetes version range from the chart snapshot.

```csharp
public string ChartName { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L21`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L21)

Chart name from the release's Chart.yaml snapshot.

```csharp
public string? ChartType { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L36)

Chart type (application or library) from the chart snapshot.

```csharp
public string ChartValuesYaml { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L42`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L42)

Chart default values (values.yaml) captured in the chart snapshot.

```csharp
public string ChartVersion { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L24`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L24)

SemVer chart version from the release's Chart.yaml snapshot.

```csharp
public string ComputedValuesYaml { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L66`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L66)

Fully computed values retained by HelmSharp for --all queries.

```csharp
public DateTimeOffset? DeletedAt { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L75`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L75)

Timestamp of uninstall, when the revision has been deleted; null for live revisions.

```csharp
public string? DeletedManifest { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L60`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L60)

Manifest identities successfully deleted while recovering this failed revision.

```csharp
public string? Description { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L78`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L78)

Operator description recorded on the revision (for example the rollback reason).

```csharp
public DateTimeOffset? FirstDeployedAt { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L69`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L69)

Timestamp of the first deployment of this release name.

```csharp
public IReadOnlyList<HelmReleaseHookRecord> Hooks { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L84`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L84)

Hook resources tracked for this revision, with their last run results.

```csharp
public Dictionary<string, string>? Labels { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L87`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L87)

Custom labels stored on the release Secret, merged with HelmSharp's system labels.

```csharp
public string Manifest { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L51`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L51)

Rendered multi-document manifest applied for this revision.

```csharp
public string Name { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L9`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L9)

Release name; stable across revisions.

```csharp
public string Namespace { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L12)

Namespace the release is installed into.

```csharp
public string? Notes { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L81`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L81)

NOTES.txt rendered with this revision, when the chart provides notes.

```csharp
public string? RawChartJson { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L48`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L48)

Preserved full chart snapshot JSON as Helm embeds it under release.chart. Null when the record was built without a chart snapshot.

```csharp
public int Revision { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L15`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L15)

Revision number; starts at 1 and increases on every install/upgrade/rollback.

```csharp
public string Status { get; set; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L18)

Release lifecycle status, for example deployed, pending-install, superseded, or uninstalled.

```csharp
public DateTimeOffset UpdatedAt { get; set; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L72`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L72)

Timestamp of the operation that produced this revision.

```csharp
public string ValuesYaml { get; init; }
```

Source: [`src/HelmSharp.Release/HelmReleaseRecord.cs#L63`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseRecord.cs#L63)

User-supplied values (config) for this revision, as YAML.

## `HelmReleaseStore`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Release` |
| Kind | `class` |
| Source | [`src/HelmSharp.Release/HelmReleaseStore.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L14) |

```csharp
public sealed class HelmReleaseStore
```

Stores release revisions as Kubernetes Secrets in Helm v3 layout: type helm.sh/release.v1, name sh.helm.release.v1.&lt;name&gt;.v&lt;revision&gt;, payload Base64(gzip(JSON)) under the release data key.

### Constructors

```csharp
public HelmReleaseStore(Kubernetes client)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L19)

**Parameters:**

- `client`: Kubernetes client used for Secret reads and writes.

### Methods

```csharp
public Task DeleteAsync(HelmReleaseRecord record, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L229`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L229)

Deletes one stored release revision.

```csharp
public Task<HelmReleaseRecord?> GetLatestAsync(string name, string ns, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L181`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L181)

Returns the highest-revision active release, or null when the release has no deployed revision (never installed, or uninstalled).

```csharp
public Task<List<HelmReleaseRecord>> HistoryAsync(string name, string ns, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L162`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L162)

Returns every stored revision of a release ordered by revision number, including superseded and uninstalled revisions.

```csharp
public Task<List<HelmReleaseRecord>> ListAsync(string? ns, bool allNamespaces, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L137`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L137)

Lists the latest active revision per release in a namespace (or all namespaces). Only revisions with status deployed count as active.

**Parameters:**

- `ns`: Namespace to search; ignored when allNamespaces is true.
- `allNamespaces`: Search every namespace via the owner=helm label selector.
- `cancellationToken`: Cancels Secret list calls.

```csharp
public Task MarkStatusAsync(HelmReleaseRecord record, string status, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L239`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L239)

Updates a revision's status and timestamp and persists it.

```csharp
public Task MarkUninstalledAsync(HelmReleaseRecord record, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L197`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L197)

Records an uninstall following Helm's revision model: the current revision is marked superseded and a new revision with status uninstalled (carrying the deletion timestamp) is appended as the tombstone.

```csharp
public Task<int> NextRevisionAsync(string name, string ns, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L27)

Returns the next revision number for a release (max stored revision + 1, or 1 when empty).

```csharp
public Task PurgeAsync(string name, string ns, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L221`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L221)

Deletes all Helm release Secret records for the supplied release.

```csharp
public Task SaveAsync(HelmReleaseRecord record, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L36)

Writes a release revision, replacing its existing Secret when present and creating it otherwise.

```csharp
public Task<bool> TryCreateAsync(HelmReleaseRecord record, CancellationToken cancellationToken, string? operationId = null)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L59`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L59)

Creates a release revision only when it does not already exist.

**Returns:** true when the revision was created; otherwise, false when it already exists.

```csharp
public Task<bool> TryMarkPendingRollbackFailedAsync(HelmReleaseRecord record, string operationId, string description, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Release/HelmReleaseStore.cs#L83`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStore.cs#L83)

Marks a pending rollback reservation as failed only when it belongs to the supplied operation.

**Returns:** true when the owned pending reservation was marked failed; otherwise, false.

## `HelmReleaseStoreException`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Release` |
| Kind | `class` |
| Source | [`src/HelmSharp.Release/HelmReleaseStoreException.cs#L8`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStoreException.cs#L8) |

```csharp
public sealed class HelmReleaseStoreException : Exception
```

Thrown when a release record stored in a Kubernetes Secret cannot be decoded. The message includes the Secret identity and payload format to make corrupt release state diagnosable.

### Constructors

```csharp
public HelmReleaseStoreException(string secretName, string namespaceName, string format, string message, Exception? innerException = null)
```

Source: [`src/HelmSharp.Release/HelmReleaseStoreException.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStoreException.cs#L16)

Creates the exception for an unreadable release payload.

**Parameters:**

- `secretName`: Name of the Secret holding the payload.
- `namespaceName`: Namespace of the Secret.
- `format`: Payload format that failed to decode (for example Helm v3 release).
- `message`: Decoder error describing what was unreadable.
- `innerException`: The decoding failure, when available.

### Properties

```csharp
public string Format { get; }
```

Source: [`src/HelmSharp.Release/HelmReleaseStoreException.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStoreException.cs#L34)

Payload format that failed to decode.

```csharp
public string NamespaceName { get; }
```

Source: [`src/HelmSharp.Release/HelmReleaseStoreException.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStoreException.cs#L32)

Namespace of the Secret.

```csharp
public string SecretName { get; }
```

Source: [`src/HelmSharp.Release/HelmReleaseStoreException.cs#L30`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Release/HelmReleaseStoreException.cs#L30)

Name of the Secret holding the unreadable payload.
