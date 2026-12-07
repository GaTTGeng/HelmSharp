# HelmSharp.Storage 公共 API 索引

> 自动生成的公共 API 索引。本页由 `docs/scripts/generate-api-reference.ps1`（`tools/HelmSharp.ApiIndex`）基于 Roslyn 语义分析生成。本页是公共 API 索引，并非完整的 API 参考文档；人工整理的使用建议在对应包页面中维护。

此页按命名空间和类型列出公开可调用类型、完整 C# 签名、源码位置以及源码中已编写的 XML 文档。

目标框架：`net8.0`、`net9.0`、`net10.0`

## `IHelmReleasePurgeStore`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Storage` |
| 类型类别 | `interface` |
| 源文件 | [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L53) |

```csharp
public interface IHelmReleasePurgeStore : IHelmReleaseStore
```

Extends HelmSharp.Storage.IHelmReleaseStore with hard deletion of every record for a release (equivalent to helm uninstall --purge).

### 方法

```csharp
public Task PurgeAsync(string name, string namespaceName, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Storage/IHelmReleaseStore.cs#L56`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L56)

Deletes all stored revisions for the release.

## `IHelmReleaseStore`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Storage` |
| 类型类别 | `interface` |
| 源文件 | [`src/HelmSharp.Storage/IHelmReleaseStore.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L17) |

```csharp
public interface IHelmReleaseStore
```

Persists release records for the Helm release lifecycle (the storage half of Helm's Kubernetes Secret-backed release store).

### 方法

```csharp
public Task<HelmReleaseRecord?> GetLatestAsync(string name, string namespaceName, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Storage/IHelmReleaseStore.cs#L29`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L29)

The highest-revision record that is not uninstalled, or null when none exists.

```csharp
public Task<IReadOnlyList<HelmReleaseRecord>> HistoryAsync(string name, string namespaceName, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Storage/IHelmReleaseStore.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L27)

All stored revisions for one release, ordered by revision number.

```csharp
public Task<IReadOnlyList<HelmReleaseRecord>> ListAsync(string? namespaceName, bool allNamespaces, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Storage/IHelmReleaseStore.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L25)

Lists the latest record per release in a namespace, or across all namespaces when allNamespaces is true (ignoring namespaceName).

```csharp
public Task MarkStatusAsync(HelmReleaseRecord record, string status, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Storage/IHelmReleaseStore.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L36)

Updates and re-saves a record with a new lifecycle status (for example deployed or failed).

```csharp
public Task MarkUninstalledAsync(HelmReleaseRecord record, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Storage/IHelmReleaseStore.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L34)

Records an uninstall: supersedes the current record and appends a new uninstalled revision so history is preserved for later purge.

```csharp
public Task<int> NextRevisionAsync(string name, string namespaceName, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Storage/IHelmReleaseStore.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L38)

Allocates the next revision number for a release (previous maximum plus one).

```csharp
public Task SaveAsync(HelmReleaseRecord record, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Storage/IHelmReleaseStore.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Storage/IHelmReleaseStore.cs#L20)

Stores a release record, creating or replacing its Secret entry.
