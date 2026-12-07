# HelmSharp.Kube 公共 API 索引

> 自动生成的公共 API 索引。本页由 `docs/scripts/generate-api-reference.ps1`（`tools/HelmSharp.ApiIndex`）基于 Roslyn 语义分析生成。本页是公共 API 索引，并非完整的 API 参考文档；人工整理的使用建议在对应包页面中维护。

此页按命名空间和类型列出公开可调用类型、完整 C# 签名、源码位置以及源码中已编写的 XML 文档。

目标框架：`net8.0`、`net9.0`、`net10.0`

## `KubernetesManifestApplier`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Kube` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L16) |

```csharp
public sealed class KubernetesManifestApplier
```

Applies and deletes Kubernetes resources described by multi-document YAML manifests. Built-in kinds go through the typed client; other kinds (CRs) use API discovery and the custom-objects endpoints.

### 构造函数

```csharp
public KubernetesManifestApplier(Kubernetes client, string fieldManager)
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L38)

**参数：**

- `client`：Kubernetes client used for all API operations.
- `fieldManager`：Field manager name recorded on create/replace calls (server-side apply bookkeeping).

### 方法

```csharp
public IAsyncEnumerable<string> ApplyAsync(string manifest, string defaultNamespace, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L88`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L88)

Applies every resource document in manifest order (create or replace, matching Helm's install/upgrade apply behavior). Yields each applied resource's display name.

**参数：**

- `manifest`：Multi-document YAML manifest.
- `defaultNamespace`：Namespace used when a document omits metadata.namespace.
- `cancellationToken`：Cancels API calls.

**异常：**

- `HelmSharp.Kube.KubernetesResourceOperationException`：Thrown when an apply fails; wraps the resource identity and the underlying error.

```csharp
public IAsyncEnumerable<string> DeleteAsync(string manifest, string defaultNamespace, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L175`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L175)

Deletes resources in reverse manifest order using background dependent-resource propagation. Resources already absent are treated as successfully deleted.

```csharp
public IAsyncEnumerable<string> DeleteAsync(string manifest, string defaultNamespace, string? propagationPolicy, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L194`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L194)

Deletes resources in reverse manifest order with the requested dependent-resource propagation policy. Supported values are Background, Foreground, and Orphan. A missing value uses Background. Resources already absent are treated as successfully deleted; discovery and other Kubernetes API failures include the affected resource identity.

```csharp
public static Task EnsureNamespaceAsync(Kubernetes client, string name, CancellationToken cancellationToken)
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L60`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L60)

Creates the namespace if it does not already exist (read-then-create). An existing namespace is left untouched; a concurrent create race is not specially handled.

```csharp
public static IEnumerable<string> SplitDocumentsPublic(string manifest)
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2235`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2235)

Splits a multi-document YAML manifest on --- separators. Blank and comment-only documents are dropped.

## `KubernetesResourceWaiter`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Kube` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L14) |

```csharp
public sealed class KubernetesResourceWaiter
```

Waits for Kubernetes resources to reach a ready state, matching Helm's --wait behavior. Supports Deployments, StatefulSets, DaemonSets, Jobs, Pods, PVCs, Services, CRDs, and more.

### 构造函数

```csharp
public KubernetesResourceWaiter(Kubernetes client, int timeoutSeconds = 300)
```

源文件：[`src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L25)

**参数：**

- `client`：Kubernetes client used for readiness reads.
- `timeoutSeconds`：Maximum wait duration. Must be greater than zero.

**异常：**

- `System.ArgumentOutOfRangeException`：Thrown when the timeout is zero or negative.

### 方法

```csharp
public IAsyncEnumerable<string> WaitForDeletedAsync(string manifest, string defaultNamespace, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L206`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L206)

Waits for all resources targeted by the manifest applier to disappear after deletion.

**参数：**

- `manifest`：Multi-document YAML manifest of the deleted release.
- `defaultNamespace`：Namespace used when a document omits metadata.namespace.
- `cancellationToken`：Cancels polling.

**返回值：**Progress lines as resources disappear.

**异常：**

- `System.TimeoutException`：Thrown when resources still exist at the deadline.

```csharp
public IAsyncEnumerable<string> WaitForReadyAsync(string manifest, string defaultNamespace, bool waitForJobs = false, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L56`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L56)

Waits for all resources in the manifest to become ready.

**参数：**

- `manifest`：Multi-document YAML manifest whose waitable kinds are polled.
- `defaultNamespace`：Namespace used when a document omits metadata.namespace.
- `waitForJobs`：When true, Jobs must reach Complete; otherwise Jobs are treated as ready immediately.
- `cancellationToken`：Cancels polling.

**返回值：**Progress lines as resources become ready.

**异常：**

- `System.TimeoutException`：Thrown when resources are still pending at the deadline; the message lists each resource's last observed status.
- `System.InvalidOperationException`：Thrown when any resource reaches a terminal failed state.

## `ManifestIdentity`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Kube` |
| 类型类别 | `record class` |
| 源文件 | [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269) |

```csharp
public sealed record ManifestIdentity
```

Identity of a Kubernetes resource extracted from a manifest document.

**参数：**

- `ApiVersion`：Declared apiVersion, for example apps/v1.
- `Kind`：Declared kind, for example Deployment.
- `Name`：Resource name from metadata.name.
- `Namespace`：Effective namespace: metadata.namespace, else the caller's default. Empty for cluster-scoped kinds.

### 构造函数

```csharp
public ManifestIdentity(string ApiVersion, string Kind, string Name, string Namespace)
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269)

Identity of a Kubernetes resource extracted from a manifest document.

**参数：**

- `ApiVersion`：Declared apiVersion, for example apps/v1.
- `Kind`：Declared kind, for example Deployment.
- `Name`：Resource name from metadata.name.
- `Namespace`：Effective namespace: metadata.namespace, else the caller's default. Empty for cluster-scoped kinds.

### 属性

```csharp
public string ApiVersion { get; init; }
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269)

Declared apiVersion, for example apps/v1.

```csharp
public string DisplayName { get; }
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2272`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2272)

Display form used in progress messages: Kind/Name or Kind/Namespace/Name.

```csharp
public string Kind { get; init; }
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269)

Declared kind, for example Deployment.

```csharp
public string Name { get; init; }
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269)

Resource name from metadata.name.

```csharp
public string Namespace { get; init; }
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269)

Effective namespace: metadata.namespace, else the caller's default. Empty for cluster-scoped kinds.

### 方法

```csharp
public static ManifestIdentity? Parse(string yaml, string defaultNamespace)
```

源文件：[`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2280`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2280)

Parses a manifest document into an identity. Returns null for documents that lack apiVersion, kind, or metadata.name (for example empty or comment docs).
