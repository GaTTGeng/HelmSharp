# HelmSharp.Storage Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net8.0`, `net9.0`, `net10.0`

## `IHelmReleasePurgeStore`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Storage` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L53) |

```csharp
public interface IHelmReleasePurgeStore : IHelmReleaseStore
```

Extends HelmSharp.Storage.IHelmReleaseStore with hard deletion of every record for a release (equivalent to helm uninstall --purge).

### Methods

```csharp
public Task PurgeAsync(string name, string namespaceName, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L56`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L56)

Deletes all stored revisions for the release.

## `IHelmReleaseStore`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Storage` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L17) |

```csharp
public interface IHelmReleaseStore
```

Persists release records for the Helm release lifecycle (the storage half of Helm's Kubernetes Secret-backed release store).

### Methods

```csharp
public Task<HelmReleaseRecord?> GetLatestAsync(string name, string namespaceName, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L29`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L29)

The highest-revision record that is not uninstalled, or null when none exists.

```csharp
public Task<IReadOnlyList<HelmReleaseRecord>> HistoryAsync(string name, string namespaceName, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L27)

All stored revisions for one release, ordered by revision number.

```csharp
public Task<IReadOnlyList<HelmReleaseRecord>> ListAsync(string? namespaceName, bool allNamespaces, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L25)

Lists the latest record per release in a namespace, or across all namespaces when allNamespaces is true (ignoring namespaceName).

```csharp
public Task MarkStatusAsync(HelmReleaseRecord record, string status, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L36)

Updates and re-saves a record with a new lifecycle status (for example deployed or failed).

```csharp
public Task MarkUninstalledAsync(HelmReleaseRecord record, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L34)

Records an uninstall: supersedes the current record and appends a new uninstalled revision so history is preserved for later purge.

```csharp
public Task<int> NextRevisionAsync(string name, string namespaceName, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L38)

Allocates the next revision number for a release (previous maximum plus one).

```csharp
public Task SaveAsync(HelmReleaseRecord record, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L20)

Stores a release record, creating or replacing its Secret entry.
