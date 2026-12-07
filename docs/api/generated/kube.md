# HelmSharp.Kube Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net8.0`, `net9.0`, `net10.0`

## `KubernetesManifestApplier`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Kube` |
| Kind | `class` |
| Source | [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L16) |

```csharp
public sealed class KubernetesManifestApplier
```

Applies and deletes Kubernetes resources described by multi-document YAML manifests. Built-in kinds go through the typed client; other kinds (CRs) use API discovery and the custom-objects endpoints.

### Constructors

```csharp
public KubernetesManifestApplier(Kubernetes client, string fieldManager)
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L38)

**Parameters:**

- `client`: Kubernetes client used for all API operations.
- `fieldManager`: Field manager name recorded on create/replace calls (server-side apply bookkeeping).

### Methods

```csharp
public IAsyncEnumerable<string> ApplyAsync(string manifest, string defaultNamespace, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L88`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L88)

Applies every resource document in manifest order (create or replace, matching Helm's install/upgrade apply behavior). Yields each applied resource's display name.

**Parameters:**

- `manifest`: Multi-document YAML manifest.
- `defaultNamespace`: Namespace used when a document omits metadata.namespace.
- `cancellationToken`: Cancels API calls.

**Exceptions:**

- `HelmSharp.Kube.KubernetesResourceOperationException`: Thrown when an apply fails; wraps the resource identity and the underlying error.

```csharp
public IAsyncEnumerable<string> DeleteAsync(string manifest, string defaultNamespace, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L175`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L175)

Deletes resources in reverse manifest order using background dependent-resource propagation. Resources already absent are treated as successfully deleted.

```csharp
public IAsyncEnumerable<string> DeleteAsync(string manifest, string defaultNamespace, string? propagationPolicy, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L194`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L194)

Deletes resources in reverse manifest order with the requested dependent-resource propagation policy. Supported values are Background, Foreground, and Orphan. A missing value uses Background. Resources already absent are treated as successfully deleted; discovery and other Kubernetes API failures include the affected resource identity.

```csharp
public static Task EnsureNamespaceAsync(Kubernetes client, string name, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L60`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L60)

Creates the namespace if it does not already exist (read-then-create). An existing namespace is left untouched; a concurrent create race is not specially handled.

```csharp
public static IEnumerable<string> SplitDocumentsPublic(string manifest)
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2235`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2235)

Splits a multi-document YAML manifest on --- separators. Blank and comment-only documents are dropped.

## `KubernetesResourceWaiter`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Kube` |
| Kind | `class` |
| Source | [`src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L14) |

```csharp
public sealed class KubernetesResourceWaiter
```

Waits for Kubernetes resources to reach a ready state, matching Helm's --wait behavior. Supports Deployments, StatefulSets, DaemonSets, Jobs, Pods, PVCs, Services, CRDs, and more.

### Constructors

```csharp
public KubernetesResourceWaiter(Kubernetes client, int timeoutSeconds = 300)
```

Source: [`src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L25)

**Parameters:**

- `client`: Kubernetes client used for readiness reads.
- `timeoutSeconds`: Maximum wait duration. Must be greater than zero.

**Exceptions:**

- `System.ArgumentOutOfRangeException`: Thrown when the timeout is zero or negative.

### Methods

```csharp
public IAsyncEnumerable<string> WaitForDeletedAsync(string manifest, string defaultNamespace, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L206`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L206)

Waits for all resources targeted by the manifest applier to disappear after deletion.

**Parameters:**

- `manifest`: Multi-document YAML manifest of the deleted release.
- `defaultNamespace`: Namespace used when a document omits metadata.namespace.
- `cancellationToken`: Cancels polling.

**Returns:** Progress lines as resources disappear.

**Exceptions:**

- `System.TimeoutException`: Thrown when resources still exist at the deadline.

```csharp
public IAsyncEnumerable<string> WaitForReadyAsync(string manifest, string defaultNamespace, bool waitForJobs = false, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L56`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesResourceWaiter.cs#L56)

Waits for all resources in the manifest to become ready.

**Parameters:**

- `manifest`: Multi-document YAML manifest whose waitable kinds are polled.
- `defaultNamespace`: Namespace used when a document omits metadata.namespace.
- `waitForJobs`: When true, Jobs must reach Complete; otherwise Jobs are treated as ready immediately.
- `cancellationToken`: Cancels polling.

**Returns:** Progress lines as resources become ready.

**Exceptions:**

- `System.TimeoutException`: Thrown when resources are still pending at the deadline; the message lists each resource's last observed status.
- `System.InvalidOperationException`: Thrown when any resource reaches a terminal failed state.

## `ManifestIdentity`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Kube` |
| Kind | `record class` |
| Source | [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269) |

```csharp
public sealed record ManifestIdentity
```

Identity of a Kubernetes resource extracted from a manifest document.

**Parameters:**

- `ApiVersion`: Declared apiVersion, for example apps/v1.
- `Kind`: Declared kind, for example Deployment.
- `Name`: Resource name from metadata.name.
- `Namespace`: Effective namespace: metadata.namespace, else the caller's default. Empty for cluster-scoped kinds.

### Constructors

```csharp
public ManifestIdentity(string ApiVersion, string Kind, string Name, string Namespace)
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269)

Identity of a Kubernetes resource extracted from a manifest document.

**Parameters:**

- `ApiVersion`: Declared apiVersion, for example apps/v1.
- `Kind`: Declared kind, for example Deployment.
- `Name`: Resource name from metadata.name.
- `Namespace`: Effective namespace: metadata.namespace, else the caller's default. Empty for cluster-scoped kinds.

### Properties

```csharp
public string ApiVersion { get; init; }
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269)

Declared apiVersion, for example apps/v1.

```csharp
public string DisplayName { get; }
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2272`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2272)

Display form used in progress messages: Kind/Name or Kind/Namespace/Name.

```csharp
public string Kind { get; init; }
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269)

Declared kind, for example Deployment.

```csharp
public string Name { get; init; }
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269)

Resource name from metadata.name.

```csharp
public string Namespace { get; init; }
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2269)

Effective namespace: metadata.namespace, else the caller's default. Empty for cluster-scoped kinds.

### Methods

```csharp
public static ManifestIdentity? Parse(string yaml, string defaultNamespace)
```

Source: [`src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2280`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Kube/KubernetesManifestApplier.cs#L2280)

Parses a manifest document into an identity. Returns null for documents that lack apiVersion, kind, or metadata.name (for example empty or comment docs).
