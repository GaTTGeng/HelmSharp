# HelmSharp.Action Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net10.0`

## `CommandResult`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/CommandResult.cs#L8`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/CommandResult.cs#L8) |

```csharp
public class CommandResult
```

Captures the outcome of a Helm operation as a CLI-style result: exit code plus captured standard output and error streams.

### Properties

```csharp
public int ExitCode { get; set; }
```

Source: [`src/HelmSharp.Action/CommandResult.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/CommandResult.cs#L11)

Process exit code; zero indicates success.

```csharp
public string StandardError { get; set; }
```

Source: [`src/HelmSharp.Action/CommandResult.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/CommandResult.cs#L17)

Text written to standard error by the operation.

```csharp
public string StandardOutput { get; set; }
```

Source: [`src/HelmSharp.Action/CommandResult.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/CommandResult.cs#L14)

Text written to standard output by the operation.

```csharp
public bool Succeeded { get; }
```

Source: [`src/HelmSharp.Action/CommandResult.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/CommandResult.cs#L20)

True when HelmSharp.Action.CommandResult.ExitCode is zero.

## `HelmChartAdapters`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmChartAdapters.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmChartAdapters.cs#L14) |

```csharp
public static class HelmChartAdapters
```

Explicitly binds individual chart capabilities to a legacy HelmSharp.Action.IHelmClient. These factories do not discover support. Use one only when the provider is known to implement every operation in that contract. For unknown clients, test the interface directly.

**Remarks:** Adapters borrow the client and forward each call to the matching overload without inspecting inputs, retrying or changing the returned task.

### Methods

```csharp
public static IHelmChartCreator ForCreation(IHelmClient client)
```

Source: [`src/HelmSharp.Action/HelmChartAdapters.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmChartAdapters.cs#L27)

Adapts a known implementation of every HelmSharp.Action.IHelmChartCreator operation.

**Parameters:**

- `client`: The existing client. The caller retains ownership.

**Returns:** A view exposing only this capability.

**Exceptions:**

- `System.ArgumentNullException`: client is null.

```csharp
public static IHelmDependencyClient ForDependencies(IHelmClient client)
```

Source: [`src/HelmSharp.Action/HelmChartAdapters.cs#L48`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmChartAdapters.cs#L48)

Adapts a known implementation of every HelmSharp.Action.IHelmDependencyClient operation.

**Parameters:**

- `client`: The existing client. The caller retains ownership.

**Returns:** A view exposing only this capability.

**Exceptions:**

- `System.ArgumentNullException`: client is null.

```csharp
public static IHelmChartDistributionClient ForDistribution(IHelmClient client)
```

Source: [`src/HelmSharp.Action/HelmChartAdapters.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmChartAdapters.cs#L34)

Adapts a known implementation of every HelmSharp.Action.IHelmChartDistributionClient operation.

**Parameters:**

- `client`: The existing client. The caller retains ownership.

**Returns:** A view exposing only this capability.

**Exceptions:**

- `System.ArgumentNullException`: client is null.

```csharp
public static IHelmChartClient ForInspection(IHelmClient client)
```

Source: [`src/HelmSharp.Action/HelmChartAdapters.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmChartAdapters.cs#L20)

Adapts a known implementation of every HelmSharp.Action.IHelmChartClient operation.

**Parameters:**

- `client`: The existing client. The caller retains ownership.

**Returns:** A view exposing only this capability.

**Exceptions:**

- `System.ArgumentNullException`: client is null.

```csharp
public static IHelmChartPublisher ForPublication(IHelmClient client)
```

Source: [`src/HelmSharp.Action/HelmChartAdapters.cs#L41`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmChartAdapters.cs#L41)

Adapts a known implementation of every HelmSharp.Action.IHelmChartPublisher operation.

**Parameters:**

- `client`: The existing client. The caller retains ownership.

**Returns:** A view exposing only this capability.

**Exceptions:**

- `System.ArgumentNullException`: client is null.

## `HelmChartContents`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L169`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L169) |

```csharp
public sealed class HelmChartContents
```

Chart contents taken from a single load, with no CLI headings or placeholders.

### Properties

```csharp
public ImmutableArray<string> Crds { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L187`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L187)

Individual CRD YAML documents in loader order.

```csharp
public HelmChartMetadata Metadata { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L181`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L181)

Loaded chart metadata.

```csharp
public string? Notes { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L189`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L189)

Notes rendered with the show-all identity, or null when absent or empty.

```csharp
public ImmutableSortedDictionary<string, string> Templates { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L185`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L185)

Original template text keyed by chart-relative path, in ordinal order.

```csharp
public string ValuesYaml { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L183`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L183)

Original default values.

## `HelmChartCrds`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L68`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L68) |

```csharp
public sealed class HelmChartCrds
```

Custom resource definitions in chart loader order.

### Constructors

```csharp
public HelmChartCrds(ImmutableArray<string> documents)
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L68`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L68)

Custom resource definitions in chart loader order.

### Properties

```csharp
public ImmutableArray<string> Documents { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L71`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L71)

Individual serialized YAML documents, empty when there are no CRDs.

## `HelmChartDefaults`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L54`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L54) |

```csharp
public sealed class HelmChartDefaults
```

Unmodified chart defaults, without release values or overrides.

### Constructors

```csharp
public HelmChartDefaults(string valuesYaml)
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L54`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L54)

Unmodified chart defaults, without release values or overrides.

### Properties

```csharp
public string ValuesYaml { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L57`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L57)

Original values.yaml content, empty when absent.

## `HelmChartDependencyInfo`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L86`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L86) |

```csharp
public sealed class HelmChartDependencyInfo
```

Declared dependency metadata, not a resolved or downloaded dependency.

### Properties

```csharp
public string? Alias { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L109`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L109)

Optional alternate name.

```csharp
public string? Condition { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L105`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L105)

Values path controlling enablement.

```csharp
public bool Enabled { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L107`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L107)

Declared enablement, before evaluating values.

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L99`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L99)

Dependency name.

```csharp
public string? Repository { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L103`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L103)

Declared repository reference. Authorize this field before exposing it.

```csharp
public string? Version { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L101`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L101)

Declared version constraint.

## `HelmChartDownload`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDistributionResults.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L17) |

```csharp
public sealed class HelmChartDownload
```

The selected download, not a request or a transcript.

### Constructors

```csharp
public HelmChartDownload(string path, string? resolvedReference)
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L17)

The selected download, not a request or a transcript.

### Properties

```csharp
public string Path { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L20)

Local file or extracted directory. Local inputs pass through unchanged.

```csharp
public string? ResolvedReference { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L22)

OCI selector or indexed name:version. Null for local inputs and direct archive URLs.

## `HelmChartMaintainer`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L75`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L75) |

```csharp
public sealed class HelmChartMaintainer
```

A chart maintainer as declared in Chart.yaml.

### Constructors

```csharp
public HelmChartMaintainer(string? name, string? email, string? url)
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L75`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L75)

A chart maintainer as declared in Chart.yaml.

### Properties

```csharp
public string? Email { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L80`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L80)

Optional contact address.

```csharp
public string? Name { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L78`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L78)

Maintainer name.

```csharp
public string? Url { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L82`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L82)

Optional profile URL.

## `HelmChartManifest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L47) |

```csharp
public sealed class HelmChartManifest
```

Chart YAML rendered under the show identity, not a stored release.

### Constructors

```csharp
public HelmChartManifest(string manifest)
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L47)

Chart YAML rendered under the show identity, not a stored release.

### Properties

```csharp
public string Manifest { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L50`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L50)

Rendered manifest YAML.

## `HelmChartMetadata`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L113`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L113) |

```csharp
public sealed class HelmChartMetadata
```

Immutable metadata from the loaded chart. This is domain content, not safe diagnostic text.

### Properties

```csharp
public string ApiVersion { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L137`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L137)

Chart metadata API version.

```csharp
public string? AppVersion { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L143`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L143)

Informational application version.

```csharp
public ImmutableArray<HelmChartDependencyInfo> Dependencies { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L163`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L163)

Declared dependencies in order.

```csharp
public bool Deprecated { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L149`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L149)

Whether the chart declares itself deprecated.

```csharp
public string? Description { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L145`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L145)

Chart description.

```csharp
public string? Home { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L151`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L151)

Optional home page.

```csharp
public string? Icon { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L153`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L153)

Optional icon reference.

```csharp
public ImmutableArray<string> Keywords { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L159`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L159)

Declared keyword strings in order.

```csharp
public string? KubeVersion { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L155`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L155)

Declared Kubernetes version constraint.

```csharp
public ImmutableArray<HelmChartMaintainer> Maintainers { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L161`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L161)

Maintainer entries in declaration order.

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L139`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L139)

Chart name.

```csharp
public ImmutableArray<string> Sources { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L157`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L157)

Declared source strings in order.

```csharp
public ImmutableArray<string> TemplatePaths { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L165`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L165)

Chart-relative template paths in ordinal order.

```csharp
public string Type { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L147`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L147)

Chart type, defaulting to application.

```csharp
public string Version { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L141`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L141)

Chart version.

## `HelmChartPackage`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDistributionResults.cs#L6`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L6) |

```csharp
public sealed class HelmChartPackage
```

The archive written by a package operation, including any version override.

### Constructors

```csharp
public HelmChartPackage(string archivePath, string name, string version)
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L6`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L6)

The archive written by a package operation, including any version override.

### Properties

```csharp
public string ArchivePath { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L9`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L9)

Actual output path, relative if a relative destination was used.

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L11)

Chart name from the packaged metadata.

```csharp
public string Version { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L13)

Effective chart version in the archive.

## `HelmChartReadme`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L61`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L61) |

```csharp
public sealed class HelmChartReadme
```

Chart documentation without a command placeholder.

### Constructors

```csharp
public HelmChartReadme(string? content)
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L61`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L61)

Chart documentation without a command placeholder.

### Properties

```csharp
public string? Content { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L64`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L64)

Original text, or null when no README is available.

## `HelmClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmClient.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L19) |

```csharp
public class HelmClient : IHelmChartClient, IHelmChartCreator, IHelmChartDistributionClient, IHelmChartPublisher, IHelmClient, IHelmDependencyClient, IHelmHubSearch, IHelmMetadataClient, IHelmRegistryClient, IHelmReleaseClient, IHelmReleaseDiff, IHelmReleaseReader, IHelmRenderer, IHelmRepositoryClient, IHelmRevisionStatusReader, IHelmRevisionValuesReader, IHelmRollbackRequestClient
```

Managed Helm-compatible client. It renders charts and applies Kubernetes resources without invoking helm. Release state is stored as Kubernetes secrets via HelmSharp.Release.HelmReleaseStore, mirroring Helm's secret driver.

### Constructors

```csharp
public HelmClient(IHelmOptionsProvider optionsProvider)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L56`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L56)

Creates a client using default Kubernetes and chart-repository factories.

**Parameters:**

- `optionsProvider`: Provides per-operation HelmSharp.Action.HelmExecutionOptions (timeouts, namespace, kubeconfig).

### Methods

```csharp
public Task<CommandResult> CreateAsync(string chartName, string? destination = null, string? starter = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L636`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L636)

Scaffolds a new chart from the default starter (or the given starter path), like helm create.

```csharp
public Task<CommandResult> DependencyBuildAsync(HelmDependencyBuildRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L811`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L811)

Rebuilds charts/ from the locked versions in Chart.lock, verifying the lock digest against Chart.yaml first. Fails when Chart.lock is missing or out of sync — run dependency update first. Exact locked versions are used (no constraint re-resolution), and archive digests can be verified with VerifyDigests.

```csharp
public Task<CommandResult> DependencyBuildAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L799`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L799)

Rebuilds dependency archives from Chart.lock (like helm dependency build).

```csharp
public Task<CommandResult> DependencyListAsync(HelmDependencyListRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L827`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L827)

Lists dependencies as a tab-separated NAME/VERSION/REPOSITORY/STATUS table. Emits a warning instead of a table when the chart has no dependencies.

```csharp
public Task<CommandResult> DependencyListAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L817`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L817)

Lists Chart.yaml dependencies and their status (like helm dependency list).

```csharp
public Task<CommandResult> DependencyUpdateAsync(HelmDependencyUpdateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L656`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L656)

Resolves each Chart.yaml dependency into charts/ and rewrites Chart.lock. Archives are staged first and only moved into place after every dependency resolves, so a partial failure never leaves a half-updated charts directory. Locally vendored dependencies (empty repository) are validated in place and preserved.

```csharp
public Task<CommandResult> DependencyUpdateAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L644`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L644)

Resolves Chart.yaml dependencies and rewrites Chart.lock (like helm dependency update).

```csharp
public Task<CommandResult> DiffAsync(string releaseName, HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L555`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L555)

Prints the current deployed manifest and the manifest the given request would produce, without applying changes. This is a side-by-side manifest listing, not a unified diff.

```csharp
public Task<CommandResult> EnvAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L795`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L795)

Prints the Helm-style environment variables HelmSharp honors (like helm env). Values come from the process environment with Helm-compatible defaults.

```csharp
public static string GenerateReleaseName(string chartName, string? nameTemplate = null)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L121`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L121)

Generates a release name from a name template (e.g., "%RELEASE-NAME%-mychart"), equivalent to helm install --name-template. Only the %RELEASE-NAME% placeholder is expanded. When no template is given, produces {chart-stem}-{unix-seconds} with the stem truncated to 20 characters.

```csharp
public Task<CommandResult> GetAllAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L528`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L528)

Returns release metadata, manifest, and user values in one output (like helm get all).

```csharp
public Task<CommandResult> GetHooksAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L518`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L518)

Lists hook resources stored on a release revision (like helm get hooks), including events, weight, delete policies, and last-run metadata.

```csharp
public Task<CommandResult> GetManifestAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L496`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L496)

Gets the stored manifest for a release revision (like helm get manifest). A revision of zero selects the latest stored revision.

```csharp
public Task<CommandResult> GetNotesAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L507`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L507)

Gets the rendered NOTES.txt stored on a release revision (like helm get notes). A revision of zero selects the latest stored revision; empty notes yield a placeholder message.

```csharp
public Task<CommandResult> GetValuesAsync(string releaseName, string? @namespace = null, bool allValues = false, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L476`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L476)

Gets values stored for the latest release revision (like helm get values). With allValues, returns computed values (chart defaults merged with user overrides) instead of user-supplied values only.

```csharp
public Task<CommandResult> GetValuesRevisionAsync(string releaseName, int revision, string? @namespace = null, bool allValues = false, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L484`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L484)

Gets values stored for a release revision. A revision of zero selects the latest stored revision.

```csharp
public Task<CommandResult> HistoryAsync(string releaseName, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L465`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L465)

Lists stored revision history for a release as JSON (like helm history).

```csharp
public Task<CommandResult> LintAsync(string chartPath, string? valuesContent = null, Dictionary<string, string>? setValues = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L566`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L566)

Checks a chart for structural problems (like helm lint): required Chart.yaml fields, template renderability, and unclosed template expressions. Renders under the fixed identity "lint-test" in namespace "default". Errors fail the command; warnings do not.

```csharp
public Task<CommandResult> ListReleasesAsync(string? @namespace = null, bool allNamespaces = false, string? selector = null, int? limit = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L108`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L108)

Lists stored release records, like helm list. Only exact key=value comma-separated label selectors are supported.

**Parameters:**

- `namespace`: Namespace to list. Ignored when allNamespaces is true.
- `allNamespaces`: List releases across all namespaces.
- `selector`: Label selector, e.g. app=web,tier=frontend. Set and set-not operators are rejected.
- `limit`: Maximum number of releases to return; null or zero returns all.
- `cancellationToken`: Token used to cancel the operation.

**Returns:** JSON array of release records ordered as stored.

```csharp
public Task<CommandResult> PackageAsync(HelmPackageRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L627`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L627)

```csharp
public Task<CommandResult> PackageAsync(string chartPath, string? destination = null, string? version = null, string? appVersion = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L618`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L618)

Packages a chart directory into a versioned .tgz archive (like helm package). version and appVersion override Chart.yaml values.

```csharp
public Task<CommandResult> PullAsync(HelmPullRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L609`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L609)

```csharp
public Task<CommandResult> PullAsync(string chartRef, string? version = null, string? destination = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L601`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L601)

Downloads a chart archive from a repository URL or OCI reference to destination (current directory when null), like helm pull.

```csharp
public Task<CommandResult> PushAsync(string chartRef, string remote, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L665`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L665)

Pushes a packaged .tgz chart archive (or packages a chart directory into a temporary archive and pushes it) to an OCI registry destination (oci://host[:port][/namespace]), like helm push.

```csharp
public Task<CommandResult> RegistryLoginAsync(string host, string username, string password, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L709`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L709)

Stores registry credentials for a normalized host (like helm registry login) in the configured HelmSharp.Registry.IRegistryCredentialStore (defaulting to HelmSharp.Registry.SecureRegistryCredentialStore) and atomically updates secret-free registry metadata without writing plaintext passwords or base64 auth.

```csharp
public Task<CommandResult> RegistryLogoutAsync(string host, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L721`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L721)

Removes stored registry credentials for a normalized host (like helm registry logout) from both the configured HelmSharp.Registry.IRegistryCredentialStore and the registry metadata file while preserving unrelated registries and metadata. Succeeds even when no credentials are stored.

```csharp
public Task<CommandResult> RepoAddAsync(string name, string url, string? username = null, string? password = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L675`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L675)

Adds or updates a named chart repository (like helm repo add). Credentials are optional and stored with the repository configuration.

```csharp
public Task<CommandResult> RepoIndexAsync(HelmRepoIndexRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L760`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L760)

```csharp
public Task<CommandResult> RepoIndexAsync(string dirPath, string? url = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L742`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L742)

Generates a repository index for dirPath (like helm repo index).

```csharp
public Task<CommandResult> RepoIndexAsync(string dirPath, string? url, CancellationToken cancellationToken, string? mergeIndexPath)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L752`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L752)

Generates a repository index and optionally merges an existing index at mergeIndexPath.

```csharp
public Task<CommandResult> RepoListAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L690`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L690)

Lists configured chart repositories as JSON (like helm repo list).

```csharp
public Task<CommandResult> RepoRemoveAsync(string name, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L684`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L684)

Removes a named chart repository (like helm repo remove).

```csharp
public Task<CommandResult> RepoUpdateAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L769`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L769)

Refreshes cached indexes for every configured repository (like helm repo update). Per-repository failures are reported but do not fail the command.

```csharp
public Task<CommandResult> RollbackAsync(HelmRollbackRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L431`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L431)

```csharp
public Task<CommandResult> RollbackAsync(string releaseName, int revision, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L423`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L423)

Rolls a release back to revision without waiting for readiness. A revision of zero selects the previous non-uninstalled revision.

```csharp
public Task<HelmOperationResult<HelmRollback>> RollbackResultAsync(HelmRollbackRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L440`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L440)

Rolls back once and reports the selected source and new deployed revision.

**Parameters:**

- `request`: The same request used by the command API.
- `cancellationToken`: Caller cancellation throws, even after writes.

**Returns:** Failure evidence is not a successful release or a guarantee that resources were restored.

```csharp
public Task<CommandResult> SearchHubAsync(string keyword, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L777`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L777)

Searches Artifact Hub for charts (like helm search hub), returning up to 20 matching packages as raw JSON.

```csharp
public Task<CommandResult> SearchRepoAsync(string keyword, string? repoUrl = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L698`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L698)

Searches chart repositories for a keyword (like helm search repo), optionally limited to a single repository URL. Results are returned as JSON.

```csharp
public Task<CommandResult> ShowAllAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L786`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L786)

Prints Chart.yaml metadata, values.yaml, all templates, CRDs, and rendered NOTES.txt in one combined listing (like helm show all).

```csharp
public Task<CommandResult> ShowChartAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L586`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L586)

Prints Chart.yaml metadata as JSON (like helm show chart).

```csharp
public Task<CommandResult> ShowCrdsAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L736`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L736)

Prints the chart's crds/ resources as YAML documents (like helm show crds).

```csharp
public Task<CommandResult> ShowManifestAsync(string chartPath, string? version = null, string? valuesContent = null, Dictionary<string, string>? setValues = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L577`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L577)

Renders a chart's manifest (like helm show manifest) under the fixed identity "show". The chart reference may be a local path or a remote/OCI reference to pull.

```csharp
public Task<CommandResult> ShowReadmeAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L730`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L730)

Returns the chart's README.md (searched in templates first, then the chart root). Missing README is not an error; a placeholder message is returned.

```csharp
public Task<CommandResult> ShowValuesAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L592`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L592)

Prints the chart's default values.yaml (like helm show values).

```csharp
public Task<CommandResult> StatusAsync(string releaseName, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L405`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L405)

Gets the durable status of the latest stored revision of a release.

```csharp
public Task<CommandResult> StatusRevisionAsync(string releaseName, int revision, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L412`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L412)

Gets the durable status for a release revision. A revision of zero selects the latest stored revision.

```csharp
public Task<CommandResult> TemplateAsync(HelmTemplateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L450`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L450)

Renders chart templates without applying anything (equivalent to helm template). With OutputDir, writes one YAML file per manifest document ({kind}-{name}.yaml when unique); conflicting names are disambiguated. UseReleaseName nests under a release-named subdirectory.

```csharp
public Task<CommandResult> TemplateWithNotesAsync(HelmTemplateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L459`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L459)

Renders templates and appends rendered NOTES.txt to the command output. Unlike HelmSharp.Action.HelmClient.TemplateAsync(HelmSharp.Action.HelmTemplateRequest,System.Threading.CancellationToken), the chart path is loaded directly without remote resolution.

```csharp
public Task<CommandResult> TestAsync(string releaseName, string? @namespace = null, int? timeoutSeconds = null, bool showLogs = false, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L543`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L543)

Runs test hooks for a release (like helm test). Hooks run in weight order, then name/kind/path for determinism. A single failing hook fails the command; the remaining hooks still run unless the operation timeout expires. Caller cancellation propagates, while timeout is reported as a failed hook. showLogs is accepted for Helm CLI compatibility but hook logs are not yet streamed.

**Returns:** Success when every test hook passed; failure output otherwise.

```csharp
public Task<CommandResult> UninstallAsync(HelmUninstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L186`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L186)

Uninstalls a release (equivalent to helm uninstall): runs pre-delete hooks, deletes resources from failed revisions and the latest manifest (respecting helm.sh/resource-policy: keep), optionally waits for deletion, runs post-delete hooks, then purges history unless KeepHistory is set. A second uninstall of an already uninstalled release purges the remaining history.

```csharp
public Task<CommandResult> UninstallAsync(string releaseName, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L164`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L164)

Convenience overload that uninstalls with default options (no hooks disabled, no wait).

```csharp
public Task<HelmOperationResult<HelmRemoval>> UninstallResultAsync(HelmUninstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L195`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L195)

Uninstalls once and reports acknowledged deletes, keep policy and history disposition.

**Parameters:**

- `request`: The same request used by the command API.
- `cancellationToken`: Caller cancellation throws, even after writes.

**Returns:** Failure evidence is not a successful release or a guarantee that resources were restored.

```csharp
public Task<CommandResult> UpgradeInstallAsync(HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L130`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L130)

Installs or upgrades a release (equivalent to helm install / helm upgrade). Output is buffered from HelmSharp.Action.HelmClient.UpgradeInstallStreamAsync(HelmSharp.Action.HelmUpgradeInstallRequest,System.Threading.CancellationToken).

**Exceptions:**

- `System.ArgumentException`: The request fails validation (missing names, conflicting flags).
- `System.NotSupportedException`: The request uses an option the managed lifecycle does not implement.

```csharp
public Task<HelmOperationResult<HelmDeployment>> UpgradeInstallResultAsync(HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L142`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L142)

Installs, upgrades or previews a trusted release once. Returns its identity on success and separate evidence of confirmed writes and recovery, without command output.

**Parameters:**

- `request`: The same request used by the command API.
- `cancellationToken`: Caller cancellation throws, even if writes have already occurred.

**Returns:** Inspect mutation certainty and persisted revision before considering a retry.

```csharp
public IAsyncEnumerable<string> UpgradeInstallStreamAsync(HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L153`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L153)

Streams progress lines for an install/upgrade: chart load, CRD install, pre-hooks, apply, post-hooks, readiness wait, and release persistence. Failure recovery lines (atomic restore / cleanup-on-fail) are streamed before the original error is thrown. Applies the whole operation under a single timeout that also covers hooks and waiting.

```csharp
public Task<CommandResult> VersionAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmClient.cs#L95`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmClient.cs#L95)

Reports the HelmSharp product version (no cluster access).

## `HelmClusterMutation`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Action/HelmOperationEvidence.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L7) |

```csharp
public enum HelmClusterMutation
```

What is known about Kubernetes writes made by this invocation, including release storage.

### Enum members

```csharp
Failed = 3
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L16)

A write was definitively rejected and no earlier write took effect.

```csharp
None = 1
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L12)

No cluster write was dispatched.

```csharp
Partial = 4
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L18)

The operation failed after confirmed writes and the relevant effects are known.

```csharp
Succeeded = 2
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L14)

Requested cluster changes and required persistence are confirmed.

```csharp
Unknown = 0
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L10)

A material write has an unresolved outcome. This takes precedence over partial success.

## `HelmDeletionPropagation`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Action/HelmUninstallRequest.cs#L56`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L56) |

```csharp
public enum HelmDeletionPropagation
```

Kubernetes owner-reference propagation preference for release deletion.

### Enum members

```csharp
Background = 0
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L59`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L59)

Delete the owner immediately and let Kubernetes remove dependents asynchronously.

```csharp
Foreground = 1
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L62`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L62)

Keep the owner until Kubernetes has removed blocking dependents.

```csharp
Orphan = 2
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L66`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L66)

Delete the owner while leaving dependents orphaned.

## `HelmDependencyArchive`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDistributionResults.cs#L63`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L63) |

```csharp
public sealed class HelmDependencyArchive
```

A final archive path and its observed disposition, never a temporary staging path.

### Constructors

```csharp
public HelmDependencyArchive(string path, HelmDependencyArchiveChange change)
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L63`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L63)

A final archive path and its observed disposition, never a temporary staging path.

### Properties

```csharp
public HelmDependencyArchiveChange Change { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L68`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L68)

Whether the file was written, retained or deleted.

```csharp
public string Path { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L66`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L66)

Final path under charts/.

## `HelmDependencyArchiveChange`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Action/HelmDistributionResults.cs#L52`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L52) |

```csharp
public enum HelmDependencyArchiveChange
```

Observed effect on a dependency archive in charts/.

### Enum members

```csharp
Deleted = 2
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L59`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L59)

An obsolete archive was removed.

```csharp
Unchanged = 1
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L57`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L57)

The existing file already matched the staged archive.

```csharp
Written = 0
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L55`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L55)

A staged archive was installed.

## `HelmDependencyBuild`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDistributionResults.cs#L72`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L72) |

```csharp
public sealed class HelmDependencyBuild
```

The result of rebuilding from a validated lock. A build never rewrites the lock.

### Properties

```csharp
public ImmutableArray<HelmDependencyArchive> Archives { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L84`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L84)

Completed archive operations in commit order.

```csharp
public bool Committed { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L88`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L88)

True after the install phase completed. False for the no-dependencies shortcut.

```csharp
public ImmutableArray<HelmDependencyResolution> Dependencies { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L82`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L82)

Dependencies in lock order.

```csharp
public string? LockDigest { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L86`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L86)

Verified lock digest, or null when no dependencies were declared.

## `HelmDependencyBuildRequest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDependencyRequests.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L25) |

```csharp
public sealed class HelmDependencyBuildRequest
```

Describes options for a dependency build operation.

### Properties

```csharp
public string ChartPath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmDependencyRequests.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L28)

Gets or sets the path to the chart directory.

```csharp
public string? RepositoryCachePath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmDependencyRequests.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L34)

Gets or sets an isolated repository cache directory. The configured default is used when null.

```csharp
public string? RepositoryConfigPath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmDependencyRequests.cs#L31`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L31)

Gets or sets an isolated repository configuration path. The configured default is used when null.

```csharp
public bool VerifyDigests { get; set; }
```

Source: [`src/HelmSharp.Action/HelmDependencyRequests.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L37)

Gets or sets whether lock-digest validation is requested for downloaded dependencies. The default is true.

## `HelmDependencyListRequest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDependencyRequests.cs#L43`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L43) |

```csharp
public sealed class HelmDependencyListRequest
```

Describes options for a dependency list operation.

### Properties

```csharp
public string ChartPath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmDependencyRequests.cs#L46`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L46)

Gets or sets the path to the chart directory.

```csharp
public bool IncludeDiagnostics { get; set; }
```

Source: [`src/HelmSharp.Action/HelmDependencyRequests.cs#L49`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L49)

Gets or sets whether dependency status diagnostics are requested. The default is true.

## `HelmDependencyResolution`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDistributionResults.cs#L39`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L39) |

```csharp
public sealed class HelmDependencyResolution
```

A resolved dependency, keeping the observed version distinct from any vendored constraint.

### Constructors

```csharp
public HelmDependencyResolution(string name, string version, string lockedVersion, string? repository)
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L39`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L39)

A resolved dependency, keeping the observed version distinct from any vendored constraint.

### Properties

```csharp
public string LockedVersion { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L46`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L46)

Version or constraint recorded in Chart.lock.

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L42`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L42)

Dependency name.

```csharp
public string? Repository { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L48`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L48)

Repository identity without URL credentials, query or fragment. Null for a vendored chart.

```csharp
public string Version { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L44)

Version observed while validating the local or staged chart.

## `HelmDependencyStatus`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDistributionResults.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L26) |

```csharp
public sealed class HelmDependencyStatus
```

One declared dependency and the status observed by the chart inspector.

### Constructors

```csharp
public HelmDependencyStatus(string name, string? version, string? repository, string status)
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L26)

One declared dependency and the status observed by the chart inspector.

### Properties

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L29`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L29)

Dependency name from Chart.yaml.

```csharp
public string? Repository { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L33`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L33)

Repository identity, without URL credentials, query or fragment. Null for a vendored chart.

```csharp
public string Status { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L35`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L35)

Observed status: ok, unpacked, missing, wrong version, misnamed, corrupt or too many matches.

```csharp
public string? Version { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L31`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L31)

Declared version constraint, if any.

## `HelmDependencyUpdate`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDistributionResults.cs#L92`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L92) |

```csharp
public sealed class HelmDependencyUpdate
```

The resolved dependencies and archive and lock effects of a completed update.

### Properties

```csharp
public ImmutableArray<HelmDependencyArchive> Archives { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L105`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L105)

Completed archive operations in commit order.

```csharp
public ImmutableArray<HelmDependencyResolution> Dependencies { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L103`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L103)

Dependencies in declaration order.

```csharp
public string? LockDigest { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L107`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L107)

Computed lock digest, or null when no dependencies were declared.

```csharp
public bool LockWritten { get; }
```

Source: [`src/HelmSharp.Action/HelmDistributionResults.cs#L109`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionResults.cs#L109)

True only if the lock file was replaced.

## `HelmDependencyUpdateRequest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDependencyRequests.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L7) |

```csharp
public sealed class HelmDependencyUpdateRequest
```

Describes options for a dependency update operation.

### Properties

```csharp
public string ChartPath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmDependencyRequests.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L10)

Gets or sets the path to the chart directory.

```csharp
public string? RepositoryCachePath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmDependencyRequests.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L16)

Gets or sets an isolated repository cache directory. The configured default is used when null.

```csharp
public string? RepositoryConfigPath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmDependencyRequests.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L13)

Gets or sets an isolated repository configuration path. The configured default is used when null.

```csharp
public bool SkipRepositoryRefresh { get; set; }
```

Source: [`src/HelmSharp.Action/HelmDependencyRequests.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDependencyRequests.cs#L19)

Gets or sets whether skipping repository index refresh is requested. The default is false.

## `HelmDeployment`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDeployment.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDeployment.cs#L4) |

```csharp
public sealed class HelmDeployment
```

Identity of a completed deployment or preview. No manifests, values or progress text.

### Properties

```csharp
public bool IsDryRun { get; }
```

Source: [`src/HelmSharp.Action/HelmDeployment.cs#L24`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDeployment.cs#L24)

A preview does not read history or write a release.

```csharp
public bool IsUpgrade { get; }
```

Source: [`src/HelmSharp.Action/HelmDeployment.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDeployment.cs#L22)

True when rendering as an upgrade rather than a fresh install.

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmDeployment.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDeployment.cs#L16)

Release name used for rendering.

```csharp
public string Namespace { get; }
```

Source: [`src/HelmSharp.Action/HelmDeployment.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDeployment.cs#L18)

Effective release namespace.

```csharp
public int Revision { get; }
```

Source: [`src/HelmSharp.Action/HelmDeployment.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDeployment.cs#L20)

Deployed revision, or the requested preview revision for a dry run.

## `HelmDiagnostic`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDiagnostic.cs#L21`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L21) |

```csharp
public sealed class HelmDiagnostic
```

A diagnostic built from known operation identifiers and a fixed message catalog. Never carries exception text, server responses, values, credentials or free-form context.

### Constructors

```csharp
public HelmDiagnostic(string operation, string code, HelmOperationPhase phase = HelmOperationPhase.Unknown, int? revision = null, int? httpStatus = null, string? field = null)
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L30`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L30)

Constructs a diagnostic from a stable code and validated context. Unknown identifiers are rejected.

**Parameters:**

- `operation`: Exact method name from HelmSharp.Action.IHelmClient, including the Async suffix.
- `code`: A catalog code such as dependency.none or storage.save.
- `phase`: The phase where this occurred, if known.
- `revision`: Resolved positive revision, not a revision selection sentinel.
- `httpStatus`: HTTP status between 100 and 599, excluding the response body.
- `field`: A known request field name only, never its value.

### Properties

```csharp
public string Category { get; }
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L105`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L105)

Broad error or notification category.

```csharp
public string Code { get; }
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L99`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L99)

Stable, case-sensitive code. Branch on this rather than the message.

```csharp
public string? Field { get; }
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L120`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L120)

Allowlisted request field identifier, if known.

```csharp
public int? HttpStatus { get; }
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L117`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L117)

HTTP status without response data, if known.

```csharp
public string Message { get; }
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L108`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L108)

Safe display text supplied by the catalog, never copied from an exception.

```csharp
public string Operation { get; }
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L96`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L96)

Known operation name, not a command line.

```csharp
public HelmOperationPhase Phase { get; }
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L111`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L111)

Phase of the operation, when known.

```csharp
public int? Revision { get; }
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L114`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L114)

Resolved positive revision, if known.

```csharp
public HelmDiagnosticSeverity Severity { get; }
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L102`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L102)

Severity assigned by the catalog.

## `HelmDiagnosticSeverity`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Action/HelmDiagnostic.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L7) |

```csharp
public enum HelmDiagnosticSeverity
```

How a diagnostic affects the operation result.

### Enum members

```csharp
Error = 2
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L14)

A failure; the operation cannot return a success value.

```csharp
Info = 0
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L10)

Information that does not affect success.

```csharp
Warning = 1
```

Source: [`src/HelmSharp.Action/HelmDiagnostic.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDiagnostic.cs#L12)

A non-fatal finding.

## `HelmDistributionOperations`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmDistributionOperations.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L11) |

```csharp
public sealed class HelmDistributionOperations
```

Typed chart distribution and dependency operations. None writes to Kubernetes. Authorize paths, chart inputs and destinations before use. Files and registry changes are not transactional. Caller cancellation throws; a missing receipt does not guarantee that a write did not happen.

### Constructors

```csharp
public HelmDistributionOperations(IHelmOptionsProvider optionsProvider)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L18)

Uses the same repository and OCI defaults as the command client.

### Methods

```csharp
public Task<HelmOperationResult<HelmDependencyBuild>> DependencyBuildResultAsync(HelmDependencyBuildRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L153`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L153)

Returns the validated lock digest, observed versions and committed archive outcomes.

```csharp
public Task<HelmOperationResult<HelmDependencyBuild>> DependencyBuildResultAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L148`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L148)

Rebuilds dependencies from Chart.lock without rewriting the lock.

```csharp
public Task<HelmOperationResult<IReadOnlyList<HelmDependencyStatus>>> DependencyListResultAsync(HelmDependencyListRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L111`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L111)

Reports missing or inconsistent entries as statuses, not failed list operations.

```csharp
public Task<HelmOperationResult<IReadOnlyList<HelmDependencyStatus>>> DependencyListResultAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L106`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L106)

Returns observed dependency statuses in declaration order.

```csharp
public Task<HelmOperationResult<HelmDependencyUpdate>> DependencyUpdateResultAsync(HelmDependencyUpdateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L134`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L134)

Returns resolved versions and the observed archive and lock outcomes.

```csharp
public Task<HelmOperationResult<HelmDependencyUpdate>> DependencyUpdateResultAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L129`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L129)

Resolves dependencies, installs staged archives and writes a changed lock.

```csharp
public Task<HelmOperationResult<HelmChartPackage>> PackageResultAsync(HelmPackageRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L45`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L45)

Optionally updates dependencies first. SkipSchemaValidation is unsupported.

```csharp
public Task<HelmOperationResult<HelmChartPackage>> PackageResultAsync(string chartPath, string? destination = null, string? version = null, string? appVersion = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L36)

Packages a local chart and returns the effective name, version and archive path.

```csharp
public Task<HelmOperationResult<HelmChartDownload>> PullResultAsync(HelmPullRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L72`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L72)

Returns the extracted directory when requested, otherwise the archive or unchanged local path.

```csharp
public Task<HelmOperationResult<HelmChartDownload>> PullResultAsync(string chartRef, string? version = null, string? destination = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L64`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L64)

Returns the local path and the chart selector when resolved by the transport.

```csharp
public Task<HelmOperationResult<OciChartPushResult>> PushResultAsync(string chartRef, string remote, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmDistributionOperations.cs#L88`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmDistributionOperations.cs#L88)

Returns the OCI client's publication receipt only after manifest acknowledgement.

## `HelmExecutionOptions`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmExecutionOptions.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L10) |

```csharp
public class HelmExecutionOptions
```

Application-owned default options supplied to HelmSharp.Action.HelmClient through HelmSharp.Action.IHelmOptionsProvider.

### Properties

```csharp
public List<string>? ApiVersions { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L65`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L65)

Additional Kubernetes API versions exposed through template capabilities.

```csharp
public HelmChartArchiveLimits? ArchiveLimits { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L71`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L71)

Decompression budgets enforced while loading chart archives. Null applies HelmSharp.Chart.HelmChartArchiveLimits.Default; raise them only for trusted chart sources.

```csharp
public string? DefaultNamespace { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L25)

Default target Kubernetes namespace used when a request omits an explicit namespace.

```csharp
public string FieldManager { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L43`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L43)

Field manager name sent on dynamically discovered create/replace paths (such as custom resources). Common typed resources do not send this value, and it does not enable server-side apply.

```csharp
public string? KubeConfigContent { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L16)

Optional raw kubeconfig YAML content used instead of HelmSharp.Action.HelmExecutionOptions.KubeConfigPath.

```csharp
public string? KubeConfigPath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L13)

Optional path to a kubeconfig file used for Kubernetes API access.

```csharp
public string? KubeVersion { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L60`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L60)

Kubernetes cluster version for kubeVersion compatibility checks. If null, the check is skipped.

```csharp
public string? KubernetesContext { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L22)

Reserved kubeconfig context name. Currently ignored: HelmSharp.Action.HelmClient loads kubeconfig using its active current-context without applying a context override.

```csharp
public int MaxHistory { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L48`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L48)

Maximum number of revisions to keep per release (0 = unlimited).

```csharp
public OciRegistryTransportOptions? OciRegistryTransportOptions { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L91`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L91)

Optional OCI registry transport options (TLS, custom CA, client certificates, proxy, plain HTTP, redirects, and timeouts) used for oci:// chart pulls and pushes.

```csharp
public string? RegistryConfigPath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L85`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L85)

Optional path to the registry metadata config file updated atomically by HelmSharp.Action.HelmClient.RegistryLoginAsync(System.String,System.String,System.String,System.Threading.CancellationToken) and HelmSharp.Action.HelmClient.RegistryLogoutAsync(System.String,System.Threading.CancellationToken). Defaults to ~/.helmsharp/registry/config.json when omitted.

```csharp
public IRegistryCredentialStore? RegistryCredentialStore { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L78`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L78)

Optional writable credential store used by HelmSharp.Action.HelmClient.RegistryLoginAsync(System.String,System.String,System.String,System.Threading.CancellationToken) and HelmSharp.Action.HelmClient.RegistryLogoutAsync(System.String,System.Threading.CancellationToken). Defaults to HelmSharp.Registry.SecureRegistryCredentialStore when omitted.

```csharp
public bool ServerSideApply { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L54`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L54)

Requests server-side apply for resource updates. Server-side apply is not currently supported; lifecycle operations reject this option before creating or mutating Kubernetes resources.

```csharp
public int TimeoutSeconds { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L37)

Default operation timeout in seconds covering apply, hooks, readiness waiting, and deletion waiting. Defaults to 300 seconds and must be greater than zero when used by lifecycle waits.

```csharp
public string? WorkingDirectory { get; set; }
```

Source: [`src/HelmSharp.Action/HelmExecutionOptions.cs#L31`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmExecutionOptions.cs#L31)

Reserved working directory option. Currently ignored: relative chart and values paths resolve against the current process working directory.

## `HelmHookDeletePolicy`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Action/HelmHookExecutor.cs#L29`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L29) |

```csharp
public enum HelmHookDeletePolicy
```

Hook delete policy.

### Enum members

```csharp
BeforeHookCreation = 0
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L32)

Delete an earlier instance before creating the hook. This is the default policy.

```csharp
HookFailed = 2
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L38)

Attempt bounded cleanup after hook failure or operation cancellation.

```csharp
HookSucceeded = 1
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L35`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L35)

Delete the hook after its execution succeeds.

## `HelmHookEvent`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Action/HelmHookExecutor.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L13) |

```csharp
public enum HelmHookEvent
```

Supported Helm hook events.

### Enum members

```csharp
PostDelete = 5
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L20)

```csharp
PostInstall = 1
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L16)

```csharp
PostRollback = 7
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L22)

```csharp
PostUpgrade = 3
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L18)

```csharp
PreDelete = 4
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L19)

```csharp
PreInstall = 0
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L15`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L15)

```csharp
PreRollback = 6
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L21`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L21)

```csharp
PreUpgrade = 2
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L17)

```csharp
Test = 8
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L23`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L23)

## `HelmHubMatch`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRepositoryResults.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L37) |

```csharp
public sealed class HelmHubMatch
```

One Artifact Hub package identity, without a response body, links or descriptions.

### Properties

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmRepositoryResults.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L47)

Package name.

```csharp
public string? Repository { get; }
```

Source: [`src/HelmSharp.Action/HelmRepositoryResults.cs#L51`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L51)

Publishing repository name when supplied.

```csharp
public string Version { get; }
```

Source: [`src/HelmSharp.Action/HelmRepositoryResults.cs#L49`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L49)

Package version.

## `HelmLintReport`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L32) |

```csharp
public sealed class HelmLintReport
```

Summary of a successful lint pass. Findings are on the operation result.

### Constructors

```csharp
public HelmLintReport(string name, string version, int templateCount, int warningCount)
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L32)

Summary of a successful lint pass. Findings are on the operation result.

### Properties

```csharp
public int CheckCount { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L41`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L41)

Name, version, template presence and render checks plus one syntax check per template.

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L35`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L35)

Chart name.

```csharp
public int TemplateCount { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L39`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L39)

Number of template files checked.

```csharp
public string Version { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L37)

Chart version.

```csharp
public int WarningCount { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L43`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L43)

Number of non-fatal findings.

## `HelmManifestComparison`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L23`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L23) |

```csharp
public sealed class HelmManifestComparison
```

The two inputs of a manifest comparison, not a unified diff.

### Constructors

```csharp
public HelmManifestComparison(string? currentManifest, string proposedManifest)
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L23`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L23)

The two inputs of a manifest comparison, not a unified diff.

### Properties

```csharp
public string? CurrentManifest { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L26)

The latest deployed revision's manifest, or null if no revision is deployed.

```csharp
public string ProposedManifest { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L28)

Rendered YAML using the revision after the highest stored revision.

## `HelmOperationEvidence`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmOperationEvidence.cs#L105`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L105) |

```csharp
public sealed class HelmOperationEvidence
```

Structured facts retained even if a later step fails. No arbitrary text is captured.

### Constructors

```csharp
public HelmOperationEvidence(int? attemptedRevision = null, int? persistedRevision = null, HelmRecoveryState recovery = HelmRecoveryState.Unknown, IReadOnlyList<HelmOperationStep>? steps = null)
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L108`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L108)

Copies observations in order. Omit unconfirmed revisions rather than substituting zero.

### Properties

```csharp
public int? AttemptedRevision { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L128`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L128)

Positive revision intended by the operation, if known.

```csharp
public int? PersistedRevision { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L131`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L131)

Positive revision confirmed written by this operation, if any.

```csharp
public HelmRecoveryState Recovery { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L134`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L134)

Compensation outcome. Do not infer this from a request flag.

```csharp
public IReadOnlyList<HelmOperationStep> Steps { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L137`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L137)

Read-only step observations in execution order.

## `HelmOperationPhase`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Action/HelmOperationEvidence.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L37) |

```csharp
public enum HelmOperationPhase
```

Safe context for a diagnostic or an observed step, never user-supplied text.

### Enum members

```csharp
Apply = 4
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L48`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L48)

Apply resources.

```csharp
Cleanup = 9
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L58`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L58)

Remove or clean up resources.

```csharp
Hook = 5
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L50`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L50)

Run a lifecycle hook.

```csharp
Load = 2
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L44)

Read or resolve inputs.

```csharp
Recover = 10
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L60`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L60)

Attempt compensation.

```csharp
Render = 3
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L46`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L46)

Render chart content.

```csharp
Save = 8
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L56`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L56)

Persist a record.

```csharp
Test = 6
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L52`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L52)

Execute a release test.

```csharp
Unknown = 0
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L40)

The phase is unspecified.

```csharp
Validate = 1
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L42`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L42)

Validate inputs or preconditions.

```csharp
Wait = 7
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L54`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L54)

Wait for readiness or deletion.

## `HelmOperationResult<T>`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmOperationResult.cs#L8`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationResult.cs#L8) |

```csharp
public sealed class HelmOperationResult<T> where T : class
```

A completed operation. This is not a command transcript or a persisted release record. Caller cancellation propagates as System.OperationCanceledException instead of producing a result.

**Type parameters:**

- `T`: An immutable reference payload, such as a domain snapshot or read-only collection.

### Constructors

```csharp
public HelmOperationResult(bool succeeded, T? value, IReadOnlyList<HelmDiagnostic> diagnostics, HelmClusterMutation clusterMutation, HelmOperationEvidence? evidence = null)
```

Source: [`src/HelmSharp.Action/HelmOperationResult.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationResult.cs#L17)

Captures the outcome, copying the diagnostics in order. The payload itself is not cloned.

**Parameters:**

- `succeeded`: Whether the requested work completed successfully.
- `value`: Required on success, absent on failure. An empty collection is a valid value.
- `diagnostics`: Never null. Failure requires an error; success allows only information and warnings.
- `clusterMutation`: What is known about Kubernetes writes, not local or registry effects.
- `evidence`: Optional confirmed facts, including facts retained after a failure.

**Exceptions:**

- `System.ArgumentException`: The supplied facts do not describe a consistent terminal result.

### Properties

```csharp
public HelmClusterMutation ClusterMutation { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationResult.cs#L58`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationResult.cs#L58)

Certainty of this invocation's Kubernetes writes, independent of non-cluster effects.

```csharp
public IReadOnlyList<HelmDiagnostic> Diagnostics { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationResult.cs#L55`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationResult.cs#L55)

Ordered, read-only diagnostics, separate from the domain payload.

```csharp
public HelmOperationEvidence? Evidence { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationResult.cs#L61`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationResult.cs#L61)

Confirmed facts, not a substitute for the success payload.

```csharp
public bool Succeeded { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationResult.cs#L49`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationResult.cs#L49)

True for successful completion, including success with warnings.

```csharp
public T? Value { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationResult.cs#L52`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationResult.cs#L52)

The domain payload on success. It may contain sensitive content; authorize it before serialization.

## `HelmOperationStep`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmOperationEvidence.cs#L80`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L80) |

```csharp
public sealed class HelmOperationStep
```

One observation, using an optional item ordinal instead of names, manifests or raw logs.

### Constructors

```csharp
public HelmOperationStep(HelmOperationPhase phase, HelmStepOutcome outcome, int? itemIndex = null)
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L83`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L83)

Captures a phase, its outcome and optionally a zero-based index within the phase.

### Properties

```csharp
public int? ItemIndex { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L101`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L101)

Zero-based item index, or null for a phase-level observation.

```csharp
public HelmStepOutcome Outcome { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L98`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L98)

What happened to this step, not the overall operation.

```csharp
public HelmOperationPhase Phase { get; }
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L95`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L95)

Phase in which the observation occurred.

## `HelmPackageRequest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmPackageRequest.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPackageRequest.cs#L7) |

```csharp
public sealed class HelmPackageRequest
```

Describes a chart package operation.

### Properties

```csharp
public string? AppVersion { get; set; }
```

Source: [`src/HelmSharp.Action/HelmPackageRequest.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPackageRequest.cs#L27)

Gets or sets the appVersion written to the packaged chart metadata. The source value is used by default.

```csharp
public string ChartPath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmPackageRequest.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPackageRequest.cs#L12)

Gets or sets the path to the chart directory to package.

```csharp
public bool DependencyUpdate { get; set; }
```

Source: [`src/HelmSharp.Action/HelmPackageRequest.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPackageRequest.cs#L32)

Gets or sets whether dependency update before packaging is requested. The default is false.

```csharp
public string? Destination { get; set; }
```

Source: [`src/HelmSharp.Action/HelmPackageRequest.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPackageRequest.cs#L17)

Gets or sets the output directory. The current directory is used when this value is null.

```csharp
public bool SkipSchemaValidation { get; set; }
```

Source: [`src/HelmSharp.Action/HelmPackageRequest.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPackageRequest.cs#L37)

Gets or sets whether skipping values schema validation is requested. The default is false.

```csharp
public string? Version { get; set; }
```

Source: [`src/HelmSharp.Action/HelmPackageRequest.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPackageRequest.cs#L22)

Gets or sets the version written to the packaged chart metadata. The source chart version is used by default.

## `HelmPassedTest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseTestOperations.cs#L220`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseTestOperations.cs#L220) |

```csharp
public sealed class HelmPassedTest
```

One completed hook, without its manifest, progress messages or pod logs.

### Properties

```csharp
public DateTimeOffset? CompletedAt { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseTestOperations.cs#L237`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseTestOperations.cs#L237)

Completion of this execution.

```csharp
public string Kind { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseTestOperations.cs#L233`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseTestOperations.cs#L233)

Resource kind stored with the hook.

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseTestOperations.cs#L231`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseTestOperations.cs#L231)

Resource name stored with the hook.

```csharp
public DateTimeOffset? StartedAt { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseTestOperations.cs#L235`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseTestOperations.cs#L235)

Start of this execution.

## `HelmPluginInfo`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmPluginManager.cs#L444`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L444) |

```csharp
public class HelmPluginInfo
```

Metadata describing an installed plugin.

### Properties

```csharp
public string Description { get; set; }
```

Source: [`src/HelmSharp.Action/HelmPluginManager.cs#L453`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L453)

Description from plugin.json; empty when absent.

```csharp
public string Name { get; set; }
```

Source: [`src/HelmSharp.Action/HelmPluginManager.cs#L447`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L447)

Plugin directory name; the identifier used with run/uninstall.

```csharp
public string Path { get; set; }
```

Source: [`src/HelmSharp.Action/HelmPluginManager.cs#L456`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L456)

Full path of the plugin directory.

```csharp
public string Version { get; set; }
```

Source: [`src/HelmSharp.Action/HelmPluginManager.cs#L450`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L450)

Version from plugin.json; "unknown" when absent or unreadable.

## `HelmPluginInstallOptions`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmPluginInstallOptions.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginInstallOptions.cs#L7) |

```csharp
public sealed class HelmPluginInstallOptions
```

Chooses trusted plugin sources for a HelmSharp.Action.HelmPluginManager. An optional digest pins downloaded bytes. It does not authenticate a publisher or sandbox execution.

### Properties

```csharp
public bool AllowInsecureHttp { get; init; }
```

Source: [`src/HelmSharp.Action/HelmPluginInstallOptions.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginInstallOptions.cs#L26)

Permit an initial HTTP URL on a trusted network. HTTP provides no confidentiality or integrity. Defaults to false. Redirects from HTTPS to HTTP are always rejected.

```csharp
public bool AllowLocalDirectories { get; init; }
```

Source: [`src/HelmSharp.Action/HelmPluginInstallOptions.cs#L54`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginInstallOptions.cs#L54)

Permit trusted local directory paths. Defaults to false for explicit options. The original constructor permits local paths. A configured digest or content verifier always disables local sources because a directory is not a single download.

```csharp
public IReadOnlyCollection<string>? AllowedHosts { get; init; }
```

Source: [`src/HelmSharp.Action/HelmPluginInstallOptions.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginInstallOptions.cs#L14)

Exact, case-insensitive host names compared to System.Uri.IdnHost at every hop. Use ASCII names without ports or wildcards. The manager snapshots this collection. Null allows all hosts; an empty collection denies all remote installs.

```csharp
public string? ExpectedSha256 { get; init; }
```

Source: [`src/HelmSharp.Action/HelmPluginInstallOptions.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginInstallOptions.cs#L34)

Expected SHA-256 of the final download before extraction or text conversion. Use 64 hexadecimal digits with an optional sha256: prefix. A configured pin always applies, even if HelmSharp.Action.HelmPluginInstallOptions.RequireSha256 is false. Obtain this value independently from a trusted source and use one manager per pinned artifact.

```csharp
public HttpMessageHandler? HttpMessageHandler { get; init; }
```

Source: [`src/HelmSharp.Action/HelmPluginInstallOptions.cs#L61`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginInstallOptions.cs#L61)

Optional trusted, caller-owned, single-hop HTTP transport. It must preserve TLS validation and must not follow redirects, rewrite destinations, or supply credentials or cookies. Custom handlers are responsible for honoring this contract.

```csharp
public Func<Uri, bool>? IsRemoteSourceAllowed { get; init; }
```

Source: [`src/HelmSharp.Action/HelmPluginInstallOptions.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginInstallOptions.cs#L20)

Optional additional check of the initial absolute URI and each resolved redirect. Return false to deny a port, path or other source. Cannot override the built-in checks.

```csharp
public bool RequireSha256 { get; init; }
```

Source: [`src/HelmSharp.Action/HelmPluginInstallOptions.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginInstallOptions.cs#L40)

Require a non-null HelmSharp.Action.HelmPluginInstallOptions.ExpectedSha256 when constructing the manager. Defaults to false for compatibility. A custom verifier cannot replace a required pin.

```csharp
public Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask<bool>>? VerifyContentAsync { get; init; }
```

Source: [`src/HelmSharp.Action/HelmPluginInstallOptions.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginInstallOptions.cs#L47)

Optional additional check (for example, a host-provided signature check) on a private copy of the response bytes, after any configured digest passes. Return true to accept. Rejection, cancellation or an exception stops installation before writing any files.

## `HelmPluginManager`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmPluginManager.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L18) |

```csharp
public class HelmPluginManager
```

Manages Helm plugins — install, list, uninstall, and run. Plugins are stored in ~/.helmsharp/plugins/.

**Remarks:** Security boundary: plugin names are strictly validated (portable ASCII, no path separators, no Windows device names) and every resolved path must stay inside the configured plugin directory. Plugin directories and entry scripts that are symlinks/reparse points are rejected so a link planted under the plugins root cannot redirect reads or execution outside it. Install only trusted content. Plugins run with the caller's OS privileges, not in a sandbox. A digest only checks the downloaded bytes against the supplied pin. Never expose installation or execution directly to untrusted tenants.

### Constructors

```csharp
public HelmPluginManager(string? pluginsDir = null)
```

Source: [`src/HelmSharp.Action/HelmPluginManager.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L27)

Creates a manager rooted at pluginsDir, defaulting to ~/.helmsharp/plugins. Accepts trusted local directories and HTTPS sources.

```csharp
public HelmPluginManager(string? pluginsDir, HelmPluginInstallOptions installOptions)
```

Source: [`src/HelmSharp.Action/HelmPluginManager.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L36)

Creates a manager with an explicit source policy for every installation.

**Parameters:**

- `pluginsDir`: Trusted plugin directory, created if missing. Null selects the default.
- `installOptions`: Installation policy. Local directories require explicit opt-in.

**Exceptions:**

- `System.ArgumentException`: A configured SHA-256 is invalid or a required pin is missing.

### Methods

```csharp
public Task<string> InstallAsync(string name, string source, CancellationToken ct = default)
```

Source: [`src/HelmSharp.Action/HelmPluginManager.cs#L79`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L79)

Installs a trusted plugin from a permitted directory or URL. Remote downloads require HTTPS by default. The source policy is checked before each request, including up to five redirects. Never include credentials in a plugin URL.

**Remarks:** Optional integrity checks apply to the final response bytes before creating the plugin directory. ZIP (.zip) and gzip-compressed tar (.tgz, .tar.gz) downloads must match the source extension. Only ordinary files and directories are extracted, without restoring permissions or running scripts. Verified scripts are stored byte for byte. A digest does not establish publisher identity. The payload and metadata are staged under the trusted plugins root, then published by a same-directory rename. Cancellation before publication leaves the final name available unless another install wins. Existing installations are not replaced.

**Parameters:**

- `name`: Portable ASCII name using letters, digits, dots, underscores and hyphens, starting and ending with a letter or digit.
- `source`: An existing trusted directory path or an absolute URL without credentials.
- `ct`: Cancels the installation.

**Returns:** The full path of the installed plugin directory.

**Exceptions:**

- `System.ArgumentException`: name is not a portable plugin name.
- `System.InvalidOperationException`: The source is not permitted or the target already exists.
- `System.IO.InvalidDataException`: The download is incomplete or fails content verification.

```csharp
public List<HelmPluginInfo> List()
```

Source: [`src/HelmSharp.Action/HelmPluginManager.cs#L198`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L198)

Lists installed plugins with metadata from plugin.json. Symlinked plugin directories are skipped so a planted link cannot surface as a trusted plugin entry.

```csharp
public Task<CommandResult> RunAsync(string name, string[] args, CancellationToken ct = default)
```

Source: [`src/HelmSharp.Action/HelmPluginManager.cs#L267`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L267)

Runs a plugin command. Plugin names must use only ASCII letters, digits, dots, underscores, and hyphens, and must begin and end with a letter or digit. The entry script is resolved from well-known names (plugin.sh, run, ...); symlinked candidates are ignored. stdout and stderr are captured and returned with the process exit code.

**Remarks:** Executes trusted code with the caller's OS privileges. No sandbox or publisher check is provided. Never expose this operation directly to untrusted tenants. Use an external sandbox for isolation.

**Exceptions:**

- `System.ArgumentException`: name is not a portable plugin name.

```csharp
public void Uninstall(string name)
```

Source: [`src/HelmSharp.Action/HelmPluginManager.cs#L246`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmPluginManager.cs#L246)

Uninstalls a plugin by deleting its directory tree. Plugin names must use only ASCII letters, digits, dots, underscores, and hyphens, and must begin and end with a letter or digit.

**Exceptions:**

- `System.ArgumentException`: name is not a portable plugin name.
- `System.InvalidOperationException`: The plugin is not installed, or its directory is a symlink.

## `HelmProductVersion`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRepositoryResults.cs#L55`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L55) |

```csharp
public sealed class HelmProductVersion
```

The HelmSharp product version, not a Helm CLI or chart version.

### Properties

```csharp
public string Version { get; }
```

Source: [`src/HelmSharp.Action/HelmRepositoryResults.cs#L60`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L60)

Three-part HelmSharp assembly version.

## `HelmProvenance`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmProvenance.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenance.cs#L47) |

```csharp
public static class HelmProvenance
```

Chart provenance: generates and verifies Helm-compatible .prov files.

**Remarks:** Integrity vs authenticity. A .prov file clearsigns chart metadata and the archive SHA-256 with an OpenPGP key. HelmSharp.Action.HelmProvenance.VerifyAsync(System.String,System.Collections.Generic.IEnumerable{HelmSharp.Action.HelmProvenanceTrustedKey},System.String,System.Threading.CancellationToken) checks the cryptographic signature against caller-supplied trusted keys, so a valid result means the chart was signed by a key you trust and has not been altered — that is authenticity. The digest-only helpers (HelmSharp.Action.HelmProvenance.CheckDigestAsync(System.String,System.String,System.Threading.CancellationToken), HelmSharp.Action.HelmProvenance.ExtractSha256(System.String,System.String)) compare a plaintext hash and provide integrity only: anyone who can replace the chart can also rewrite the hash. Never treat digest-only agreement as proof of origin.

Trust model. Verification fails closed unless the OpenPGP signature is valid, the signer matches one of the supplied trusted keys, and the signed SHA-256 equals the archive digest. There is no implicit keyring and no TOFU: callers pass trusted keys explicitly.

File format. Generated files match Helm's provenance layout (clearsigned chart metadata YAML, a files: digest map, and a real OpenPGP signature) so they interoperate with helm verify and helm package --sign. The file is UTF-8 without a BOM; cleartext lines starting with - are dash-escaped in the armor while the signature covers the unescaped text, and the signature block may carry the RFC 4880 CRC-24 armor checksum. Verification treats the checksum as advisory and accepts it when missing, malformed, or mismatched.

Legacy files. Earlier HelmSharp builds wrote a pseudo-signature whose PGP SIGNATURE block carried a base64 SHA-512 digest instead of an OpenPGP signature. Those files fail authenticity verification (the block is not a valid signature) and must be re-signed with HelmSharp.Action.HelmProvenance.SignAsync(System.String,HelmSharp.Action.HelmProvenanceSigningKey,System.Threading.CancellationToken). They remain readable through the digest-only helpers.

### Methods

```csharp
public static Task<bool> CheckDigestAsync(string chartTgzPath, string? provPath = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmProvenance.cs#L521`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenance.cs#L521)

Compares the chart archive SHA-256 against the digest recorded in a .prov file. This is a non-authenticating integrity check only: the digest is plaintext and forgeable by anyone who can replace the chart. It does not verify any signature and must not be presented as proof of origin — use HelmSharp.Action.HelmProvenance.VerifyAsync(System.String,System.Collections.Generic.IEnumerable{HelmSharp.Action.HelmProvenanceTrustedKey},System.String,System.Threading.CancellationToken) for authenticity.

**Parameters:**

- `chartTgzPath`: Chart archive to check.
- `provPath`: Provenance file path; defaults to {archive}.prov.
- `cancellationToken`: Cancellation token.

**Returns:** True when the recorded digest matches the archive bytes.

**Exceptions:**

- `HelmSharp.Chart.ChartArchiveLimitExceededException`: The chart archive exceeds the default compressed-size limit.

```csharp
public static Dictionary<string, string> ExtractMetadata(string provContent)
```

Source: [`src/HelmSharp.Action/HelmProvenance.cs#L592`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenance.cs#L592)

Extracts chart metadata key/value pairs from a .prov file body: the chart metadata YAML fields plus the archive digest from the files: section. Armor headers and the signature block are excluded. Keys are compared case-insensitively. Non-authenticating: values are plaintext and forgeable alongside the chart.

**Parameters:**

- `provContent`: Full text of a provenance file.

**Returns:** Metadata pairs from the signed-message body.

```csharp
public static string? ExtractSha256(string provContent, string? archiveName = null)
```

Source: [`src/HelmSharp.Action/HelmProvenance.cs#L569`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenance.cs#L569)

Extracts the chart archive SHA-256 from a .prov file body: the digest in the files: section (selected by archive filename), or the legacy top-level sha256: key. Chart metadata scalars that merely look like digests (for example an annotation value sha256:&lt;64 hex&gt;) are never returned, because only the files: map binds an archive name to its digest. Non-authenticating: the value is plaintext and not protected against tampering.

**Parameters:**

- `provContent`: Full text of a provenance file.
- `archiveName`: Archive filename (for example mychart-1.0.0.tgz) selecting the entry in a multi-file files: map. When null, a single-entry map is used and multi-entry maps are treated as ambiguous rather than guessing the wrong digest.

**Returns:** Lowercase hex digest, or null when no digest is present for the archive.

```csharp
public static Task<string> SignAsync(string chartTgzPath, HelmProvenanceSigningKey signingKey, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmProvenance.cs#L79`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenance.cs#L79)

Signs a chart archive with a real OpenPGP signature and writes the provenance file next to the archive as {archive}.prov, matching Helm's clearsigned layout.

**Parameters:**

- `chartTgzPath`: Chart archive to sign.
- `signingKey`: Private-key material used for signing.
- `cancellationToken`: Cancellation token.

**Returns:** Path of the generated .prov file.

**Exceptions:**

- `System.IO.FileNotFoundException`: The chart archive does not exist.
- `System.IO.InvalidDataException`: The archive has no readable Chart.yaml.
- `HelmSharp.Chart.ChartArchiveLimitExceededException`: The chart archive exceeds the default compressed-size limit.
- `Org.BouncyCastle.Bcpg.OpenPgp.PgpException`: The signing key cannot be unlocked or signing fails.
- `System.NotSupportedException`: The signing key is not version 4, which the current signature generator cannot encode.

```csharp
public static Task<HelmProvenanceVerificationResult> VerifyAsync(string chartTgzPath, IEnumerable<HelmProvenanceTrustedKey?> trustedKeys, string? provPath = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmProvenance.cs#L126`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenance.cs#L126)

Verifies a chart archive against its provenance file with full authenticity checks: OpenPGP signature validity, trusted-signer identity, and signed chart digest. Fails closed on tampered chart bytes, tampered signed metadata, malformed armor, unknown or untrusted keys, and invalid signatures.

**Parameters:**

- `chartTgzPath`: Chart archive to verify.
- `trustedKeys`: OpenPGP public keys authorized to sign provenance for this chart. Must not be empty; null entries are ignored.
- `provPath`: Provenance file path; defaults to {archive}.prov.
- `cancellationToken`: Cancellation token.

**Returns:** Verification result describing each check and the signer identity.

**Exceptions:**

- `System.IO.FileNotFoundException`: The chart archive does not exist.
- `System.ArgumentException`: trustedKeys is null or empty.
- `HelmSharp.Chart.ChartArchiveLimitExceededException`: The chart archive exceeds the default compressed-size limit.

## `HelmProvenanceSigningKey`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmProvenanceSigningKey.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceSigningKey.cs#L11) |

```csharp
public sealed class HelmProvenanceSigningKey : IDisposable
```

OpenPGP private-key material used to produce authenticating .prov signatures. Holds key bytes and an optional passphrase in memory only; never logs or persists secrets.

### Methods

```csharp
public void Dispose()
```

Source: [`src/HelmSharp.Action/HelmProvenanceSigningKey.cs#L219`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceSigningKey.cs#L219)

Zeroes the owned secret-key and passphrase copies.

```csharp
public static HelmProvenanceSigningKey FromSecretKeyData(byte[] secretKeyData, char[]? passphrase = null)
```

Source: [`src/HelmSharp.Action/HelmProvenanceSigningKey.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceSigningKey.cs#L34)

Wraps binary or ASCII-armored OpenPGP secret-key material (a single secret key, secret key ring, or GPG secring export).

**Parameters:**

- `secretKeyData`: Encoded secret key bytes; copied immediately.
- `passphrase`: Optional passphrase protecting the secret key. The caller retains ownership of the buffer; this type copies it and clears its copy on dispose.

**Returns:** Signing key wrapper.

**Exceptions:**

- `System.ArgumentNullException`: secretKeyData is null.
- `System.ArgumentException`: secretKeyData is empty.
- `Org.BouncyCastle.Bcpg.OpenPgp.PgpException`: The data does not contain a usable secret key.
- `System.NotSupportedException`: The selected signing key is not version 4, which the current signature generator cannot encode.

```csharp
public static HelmProvenanceSigningKey FromSecretKeyFile(string path, char[]? passphrase = null)
```

Source: [`src/HelmSharp.Action/HelmProvenanceSigningKey.cs#L52`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceSigningKey.cs#L52)

Loads binary or ASCII-armored OpenPGP secret-key material from a file.

**Parameters:**

- `path`: Path to a secret key or keyring file.
- `passphrase`: Optional passphrase protecting the secret key.

**Returns:** Signing key wrapper.

**Exceptions:**

- `System.IO.FileNotFoundException`: The file does not exist.

## `HelmProvenanceTrustedKey`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L20) |

```csharp
public sealed class HelmProvenanceTrustedKey
```

A trusted OpenPGP public key used to authenticate .prov signatures. Verification fails closed unless the signer matches one of the supplied trusted keys.

**Remarks:** Only keys that OpenPGP policy authorizes to sign become trusted keys: revoked keys, expired keys, and encryption-only or otherwise non-signing material are rejected at import, and HelmSharp.Action.HelmProvenance.VerifyAsync(System.String,System.Collections.Generic.IEnumerable{HelmSharp.Action.HelmProvenanceTrustedKey},System.String,System.Threading.CancellationToken) refuses signatures from any key that is not a valid signing key even when the signature mathematics check out.

### Properties

```csharp
public string Fingerprint { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L47)

Hex-encoded OpenPGP key fingerprint (32 characters for V2/V3 keys or 40 for V4 keys).

```csharp
public string KeyId { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L50`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L50)

Hex-encoded 64-bit OpenPGP key ID.

```csharp
public string? UserId { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L53)

Primary user ID on the key, when present.

### Methods

```csharp
public static IReadOnlyList<HelmProvenanceTrustedKey> FromKeyringData(byte[] keyringData)
```

Source: [`src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L143`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L143)

Loads every usable OpenPGP signing key from keyring bytes (binary or ASCII-armored). Revoked, expired, and non-signing keys are skipped so they can never act as trusted signers.

**Parameters:**

- `keyringData`: Encoded keyring bytes.

**Returns:** One wrapper per usable signing key found.

**Exceptions:**

- `System.ArgumentException`: The data contains no usable signing key.

```csharp
public static IReadOnlyList<HelmProvenanceTrustedKey> FromKeyringFile(string path)
```

Source: [`src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L127`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L127)

Loads every usable OpenPGP signing key from a keyring file (binary or ASCII-armored). Secret keyrings are also accepted; only their public halves are retained. Revoked, expired, and non-signing keys (for example encryption-only subkeys) are skipped so they can never act as trusted signers.

**Parameters:**

- `path`: Path to a keyring file.

**Returns:** One wrapper per usable signing key found.

**Exceptions:**

- `System.IO.FileNotFoundException`: The file does not exist.
- `System.ArgumentException`: The file contains no usable signing key.

```csharp
public static HelmProvenanceTrustedKey FromPublicKeyData(byte[] publicKeyData)
```

Source: [`src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L86`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L86)

Wraps binary or ASCII-armored OpenPGP public-key material (a single public key or a public keyring).

**Parameters:**

- `publicKeyData`: Encoded public key bytes.

**Returns:** Trusted key wrapper.

**Exceptions:**

- `System.ArgumentNullException`: publicKeyData is null.
- `System.ArgumentException`: publicKeyData is empty or contains no usable signing key.

```csharp
public static HelmProvenanceTrustedKey FromPublicKeyFile(string path)
```

Source: [`src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L105`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceTrustedKey.cs#L105)

Loads binary or ASCII-armored OpenPGP public-key material from a file. When the file is a keyring containing several keys, the first usable signing key is returned; use HelmSharp.Action.HelmProvenanceTrustedKey.FromKeyringFile(System.String) to load every key.

**Parameters:**

- `path`: Path to a public key or keyring file.

**Returns:** Trusted key wrapper.

**Exceptions:**

- `System.IO.FileNotFoundException`: The file does not exist.
- `System.ArgumentException`: The file contains no usable signing key.

## `HelmProvenanceVerificationResult`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L9`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L9) |

```csharp
public sealed class HelmProvenanceVerificationResult
```

Outcome of an authenticating .prov verification: OpenPGP signature validity, signer identity, trusted-signer match, and chart-digest agreement. Authenticity requires the signature and digest checks to pass, the signer to be trusted, and no additional signature-policy failure (such as expiration).

### Properties

```csharp
public string? ActualSha256 { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L61`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L61)

SHA-256 computed over the chart archive bytes.

```csharp
public bool DigestMatches { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L43`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L43)

True when the chart archive SHA-256 matches the signed files: digest.

```csharp
public string? ExpectedSha256 { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L58`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L58)

SHA-256 recorded in the signed files: section.

```csharp
public string? FailureReason { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L64`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L64)

Human-readable reason for a failed check or signature policy, or null when HelmSharp.Action.HelmProvenanceVerificationResult.IsValid.

```csharp
public bool IsValid { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L46`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L46)

True when all authenticity checks pass and no additional policy failure was reported.

```csharp
public bool SignatureValid { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L37)

True when the OpenPGP signature over the signed provenance body is cryptographically valid. This alone does not establish authenticity — the signer must also be trusted.

```csharp
public string? SignerFingerprint { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L49`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L49)

Hex fingerprint of the key that produced the signature, when it could be determined.

```csharp
public string? SignerKeyId { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L52`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L52)

Hex key ID of the signing key, when present.

```csharp
public bool SignerTrusted { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L40)

True when the signing key matches one of the caller-supplied trusted keys.

```csharp
public string? SignerUserId { get; }
```

Source: [`src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L55`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmProvenanceVerificationResult.cs#L55)

Primary user ID of the signing key, when present.

## `HelmRecoveryState`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Action/HelmOperationEvidence.cs#L23`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L23) |

```csharp
public enum HelmRecoveryState
```

Result of compensation, separate from the original operation.

### Enum members

```csharp
Failed = 3
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L32)

Recovery failed.

```csharp
NotAttempted = 1
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L28)

No recovery was attempted.

```csharp
Succeeded = 2
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L30`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L30)

Recovery was confirmed; the original failure still stands.

```csharp
Unknown = 0
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L26)

Recovery could not be confirmed.

## `HelmReleaseHooks`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L143`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L143) |

```csharp
public sealed class HelmReleaseHooks : HelmReleaseIdentity
```

Hook snapshots from one revision, including hooks decoded from legacy manifests.

### Properties

```csharp
public IReadOnlyList<HelmStoredHook> Hooks { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L152`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L152)

Hooks in stored order, or an empty list.

## `HelmReleaseIdentity`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L6`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L6) |

```csharp
public abstract class HelmReleaseIdentity
```

The stored identity of a release revision, not a request's latest-revision sentinel.

### Properties

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L16)

Stored release name.

```csharp
public string Namespace { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L18)

Namespace of this release.

```csharp
public int Revision { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L20)

Selected revision number.

## `HelmReleaseInspection`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseInspection.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseInspection.cs#L17) |

```csharp
public sealed class HelmReleaseInspection
```

Reads stored release data through the built-in read-only session. Each call opens one reader with the current provider options and returns a snapshot, never command text.

**Remarks:** Authorize access to the selected release and payload before returning it to a caller. These reads never write to the cluster. Caller cancellation throws rather than returning a result.

### Constructors

```csharp
public HelmReleaseInspection(IHelmOptionsProvider optionsProvider)
```

Source: [`src/HelmSharp.Action/HelmReleaseInspection.cs#L24`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseInspection.cs#L24)

Uses the built-in client's Kubernetes configuration and release store.

**Parameters:**

- `optionsProvider`: Application-owned options resolved separately for each read.

### Methods

```csharp
public Task<HelmOperationResult<HelmReleaseSnapshot>> GetAllResultAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmReleaseInspection.cs#L123`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseInspection.cs#L123)

Reads metadata, manifest and user values together. Zero selects the latest stored revision.

```csharp
public Task<HelmOperationResult<HelmReleaseHooks>> GetHooksResultAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmReleaseInspection.cs#L116`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseInspection.cs#L116)

Inspects hooks without running them. Zero selects the latest stored revision.

```csharp
public Task<HelmOperationResult<HelmStoredManifest>> GetManifestResultAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmReleaseInspection.cs#L102`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseInspection.cs#L102)

Reads the original manifest at a revision, or the latest stored revision for zero.

```csharp
public Task<HelmOperationResult<HelmStoredNotes>> GetNotesResultAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmReleaseInspection.cs#L109`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseInspection.cs#L109)

Reads optional notes at a revision, or the latest stored revision for zero.

```csharp
public Task<HelmOperationResult<HelmReleaseValues>> GetValuesResultAsync(string releaseName, string? @namespace = null, bool allValues = false, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmReleaseInspection.cs#L85`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseInspection.cs#L85)

Reads user or computed values. Reconstruction for older records returns a warning.

**Parameters:**

- `releaseName`: Release to inspect.
- `namespace`: Namespace to read, or null for the configured default.
- `allValues`: Include chart defaults instead of returning user values alone.
- `revision`: Stored revision, or zero for the highest stored revision.
- `cancellationToken`: Cancels the read.

```csharp
public Task<HelmOperationResult<IReadOnlyList<HelmRevisionSummary>>> HistoryResultAsync(string releaseName, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmReleaseInspection.cs#L66`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseInspection.cs#L66)

Returns ordered history including failed, superseded and uninstalled revisions.

```csharp
public Task<HelmOperationResult<IReadOnlyList<HelmReleaseSummary>>> ListReleasesResultAsync(string? @namespace = null, bool allNamespaces = false, string? selector = null, int? limit = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmReleaseInspection.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseInspection.cs#L44)

Lists deployed releases in store order. No matches is a successful empty list.

**Parameters:**

- `namespace`: Namespace to read, or null for the configured default.
- `allNamespaces`: Explicitly request an all-namespace read instead.
- `selector`: Comma-separated exact key=value terms.
- `limit`: A positive limit applies after filtering. Otherwise all matches are returned.
- `cancellationToken`: Cancels the read.

```csharp
public Task<HelmOperationResult<HelmReleaseStatus>> StatusResultAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmReleaseInspection.cs#L73`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseInspection.cs#L73)

Reads status and optional notes. Zero selects the highest stored revision, regardless of status.

## `HelmReleaseSnapshot`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L156`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L156) |

```csharp
public sealed class HelmReleaseSnapshot : HelmReleaseSummary
```

The metadata, manifest and user values of one stored revision, read together.

### Properties

```csharp
public string Manifest { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L165`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L165)

Original manifest text, which may contain sensitive resource data.

```csharp
public string ValuesYaml { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L167`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L167)

User-supplied values, not the computed snapshot.

## `HelmReleaseStatus`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L66`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L66) |

```csharp
public sealed class HelmReleaseStatus : HelmRevisionSummary
```

Status and optional notes from one stored revision.

### Properties

```csharp
public string? Notes { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L72`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L72)

Rendered notes, or null if absent or blank.

## `HelmReleaseSummary`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L24`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L24) |

```csharp
public class HelmReleaseSummary : HelmReleaseIdentity
```

Release metadata without chart contents, manifests, values, labels or notes.

### Properties

```csharp
public string? AppVersion { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L42`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L42)

Application version when specified by the chart.

```csharp
public string ChartName { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L38)

Chart name from the stored snapshot.

```csharp
public string ChartVersion { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L40)

Chart version, separate from the chart name.

```csharp
public string Status { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L36)

Stored lifecycle status, not the success of the read.

```csharp
public DateTimeOffset UpdatedAt { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L44)

Timestamp of this revision.

## `HelmReleaseTestOperations`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseTestOperations.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseTestOperations.cs#L11) |

```csharp
public sealed class HelmReleaseTestOperations
```

Runs stored release tests through the built-in Kubernetes client, not a command transcript.

**Remarks:** Only run trusted hooks. Tests can create and delete resources and update release storage.

### Constructors

```csharp
public HelmReleaseTestOperations(IHelmOptionsProvider optionsProvider)
```

Source: [`src/HelmSharp.Action/HelmReleaseTestOperations.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseTestOperations.cs#L18)

Uses application-owned options resolved separately for each test run.

### Methods

```csharp
public Task<HelmOperationResult<HelmTestRun>> TestResultAsync(string releaseName, string? @namespace = null, int? timeoutSeconds = null, bool showLogs = false, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmReleaseTestOperations.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseTestOperations.cs#L37)

Runs the latest deployed revision's test hooks once, in weight/name/kind/path order.

**Parameters:**

- `releaseName`: Release to test.
- `namespace`: Target namespace or null for the configured default.
- `timeoutSeconds`: Positive deadline in seconds, or null for the configured timeout.
- `showLogs`: Reports a warning instead of collecting pod logs. Execution evidence is always structured.
- `cancellationToken`: Caller cancellation throws after hook metadata finalization.

**Returns:** Read the indexed test steps and separate save step in Evidence even on failure.

## `HelmReleaseValues`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L76`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L76) |

```csharp
public sealed class HelmReleaseValues : HelmReleaseIdentity
```

Release values in YAML form. Authorize access before returning this payload.

### Properties

```csharp
public bool Computed { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L87`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L87)

True for computed values, including reconstructed values from older records.

```csharp
public string Yaml { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L85`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L85)

User-supplied values or computed values including chart defaults.

## `HelmRemoval`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmLifecycleResults.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L20) |

```csharp
public sealed class HelmRemoval
```

Completed uninstall or history-only purge. Counts cover manifest entries, not hook resources.

### Properties

```csharp
public int AlreadyAbsentCount { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L51`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L51)

Idempotent deletes that found the resource absent.

```csharp
public int DeletedCount { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L49`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L49)

Acknowledged resource deletes. Without a wait this does not confirm disappearance.

```csharp
public bool HistoryOnly { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L43`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L43)

True when only previously retained history was purged.

```csharp
public bool HistoryRetained { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L45`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L45)

Whether uninstall saved a tombstone rather than purging history.

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L37)

Release name.

```csharp
public string Namespace { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L39`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L39)

Effective namespace.

```csharp
public int PurgedRevisionCount { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L55`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L55)

History deletion acknowledgements, independent of resource deletes.

```csharp
public int RetainedCount { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L53)

Entries skipped by the keep policy, not a count of verified live resources.

```csharp
public int Revision { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L41`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L41)

Selected active revision, or the prior tombstone for a history-only purge.

```csharp
public int? TombstoneRevision { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L47)

New tombstone revision whose save was acknowledged, if any.

## `HelmRender`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L7) |

```csharp
public sealed class HelmRender
```

The post-rendered YAML, without progress or a file export confirmation.

### Constructors

```csharp
public HelmRender(string manifest)
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L7)

The post-rendered YAML, without progress or a file export confirmation.

### Properties

```csharp
public string Manifest { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L10)

Rendered YAML. Treat the content as sensitive.

## `HelmRenderOperations`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderOperations.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L11) |

```csharp
public sealed class HelmRenderOperations
```

Typed rendering and chart inspection. Only diff reads cluster history. No operation writes to the cluster. Diagnostics use fixed catalog text. Authorize the payload separately: it can contain sensitive chart or release data. Caller cancellation throws System.OperationCanceledException; unexpected faults propagate.

### Constructors

```csharp
public HelmRenderOperations(IHelmOptionsProvider optionsProvider)
```

Source: [`src/HelmSharp.Action/HelmRenderOperations.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L19)

Uses the supplied options provider on demand, not a snapshot of its settings.

### Methods

```csharp
public Task<HelmOperationResult<HelmManifestComparison>> DiffResultAsync(string releaseName, HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRenderOperations.cs#L62`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L62)

Reads history for the explicit release name and renders the proposal without applying it.

```csharp
public Task<HelmOperationResult<HelmLintReport>> LintResultAsync(string chartPath, string? valuesContent = null, Dictionary<string, string>? setValues = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRenderOperations.cs#L72`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L72)

Returns counts on success and ordered findings as diagnostics. Warnings alone do not fail lint.

```csharp
public Task<HelmOperationResult<HelmChartContents>> ShowAllResultAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRenderOperations.cs#L122`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L122)

Loads the chart once and returns its contents and rendered notes without CLI formatting.

```csharp
public Task<HelmOperationResult<HelmChartMetadata>> ShowChartResultAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRenderOperations.cs#L94`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L94)

Returns loaded chart metadata and ordered template paths without rendering.

```csharp
public Task<HelmOperationResult<HelmChartCrds>> ShowCrdsResultAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRenderOperations.cs#L116`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L116)

Returns ordered CRD documents. A chart with no CRDs returns an empty collection.

```csharp
public Task<HelmOperationResult<HelmChartManifest>> ShowManifestResultAsync(string chartPath, string? version = null, string? valuesContent = null, Dictionary<string, string>? setValues = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRenderOperations.cs#L83`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L83)

Renders a chart or resolved chart reference under the show identity.

```csharp
public Task<HelmOperationResult<HelmChartReadme>> ShowReadmeResultAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRenderOperations.cs#L106`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L106)

Returns the README if present. Missing content is not a failure.

```csharp
public Task<HelmOperationResult<HelmChartDefaults>> ShowValuesResultAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRenderOperations.cs#L100`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L100)

Returns the chart's original values.yaml text, not computed release values.

```csharp
public Task<HelmOperationResult<HelmRender>> TemplateResultAsync(HelmTemplateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRenderOperations.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L36)

Returns the post-rendered manifest. Use the command API for directory export.

```csharp
public Task<HelmOperationResult<HelmRenderWithNotes>> TemplateWithNotesResultAsync(HelmTemplateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRenderOperations.cs#L49`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderOperations.cs#L49)

Loads a chart path and returns manifest and optional notes separately. Does not export files.

## `HelmRenderWithNotes`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRenderResults.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L14) |

```csharp
public sealed class HelmRenderWithNotes
```

A single render with the NOTES template evaluated separately.

### Constructors

```csharp
public HelmRenderWithNotes(string manifest, string? notes)
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L14)

A single render with the NOTES template evaluated separately.

### Properties

```csharp
public string Manifest { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L17)

The post-rendered YAML before any NOTES separator.

```csharp
public string? Notes { get; }
```

Source: [`src/HelmSharp.Action/HelmRenderResults.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRenderResults.cs#L19)

Rendered NOTES text, or null when absent or empty.

## `HelmRepositoryMatch`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRepositoryResults.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L19) |

```csharp
public sealed class HelmRepositoryMatch
```

A cached search match. The repository and chart names are separate fields.

### Properties

```csharp
public string Chart { get; }
```

Source: [`src/HelmSharp.Action/HelmRepositoryResults.cs#L31`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L31)

Chart key from the index.

```csharp
public string Repository { get; }
```

Source: [`src/HelmSharp.Action/HelmRepositoryResults.cs#L29`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L29)

Configured repository name.

```csharp
public string Version { get; }
```

Source: [`src/HelmSharp.Action/HelmRepositoryResults.cs#L33`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L33)

Latest stable chart version selected from this index.

## `HelmRepositoryQueries`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRepositoryQueries.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryQueries.cs#L12) |

```csharp
public sealed class HelmRepositoryQueries
```

Read-only repository, package and version queries. Only Artifact Hub search contacts a service. Authorize callers before returning identities. Caller cancellation throws; no operation writes to Kubernetes.

### Constructors

```csharp
public HelmRepositoryQueries(string? repositoryConfigPath = null, string? cacheDirectory = null)
```

Source: [`src/HelmSharp.Action/HelmRepositoryQueries.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryQueries.cs#L18)

Uses the specified locations or Helm's configured defaults. Missing directories are not created.

### Methods

```csharp
public Task<HelmOperationResult<IReadOnlyList<HelmRepositorySummary>>> RepoListResultAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRepositoryQueries.cs#L33`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryQueries.cs#L33)

Returns configured names and HTTP(S) origins. No URL paths or repository settings are returned.

```csharp
public Task<HelmOperationResult<IReadOnlyList<HelmHubMatch>>> SearchHubResultAsync(string keyword, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRepositoryQueries.cs#L105`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryQueries.cs#L105)

Searches Artifact Hub once, returning at most twenty package identities in response order.

```csharp
public Task<HelmOperationResult<IReadOnlyList<HelmRepositoryMatch>>> SearchRepoResultAsync(string keyword, string? repoUrl = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRepositoryQueries.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryQueries.cs#L44)

Searches local indexes by name or description. Direct URLs require the cache-writing command API.

```csharp
public Task<HelmOperationResult<HelmProductVersion>> VersionResultAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/HelmRepositoryQueries.cs#L143`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryQueries.cs#L143)

Returns the product version without reading environment settings or executing the CLI.

## `HelmRepositorySummary`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRepositoryResults.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L4) |

```csharp
public sealed class HelmRepositorySummary
```

A configured repository, without configuration or transport settings.

### Properties

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmRepositoryResults.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L13)

Configured short name.

```csharp
public string? Origin { get; }
```

Source: [`src/HelmSharp.Action/HelmRepositoryResults.cs#L15`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRepositoryResults.cs#L15)

HTTP(S) scheme, host and non-default port only. Null if unavailable. Not a fetch URL.

## `HelmRevisionSummary`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L48`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L48) |

```csharp
public class HelmRevisionSummary : HelmReleaseSummary
```

A stored history entry, including failed or uninstalled revisions.

### Properties

```csharp
public DateTimeOffset? DeletedAt { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L60`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L60)

Uninstall time, when recorded.

```csharp
public string? Description { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L62`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L62)

Stored operation description. This may contain sensitive text.

```csharp
public DateTimeOffset? FirstDeployedAt { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L58`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L58)

First deployment time, when recorded.

## `HelmRollback`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmLifecycleResults.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L4) |

```csharp
public sealed class HelmRollback
```

A completed rollback. The chosen source and the newly deployed revision are distinct.

### Properties

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L10)

Release name.

```csharp
public string Namespace { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L12)

Effective namespace.

```csharp
public int Revision { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L16)

New revision whose deployed record was acknowledged.

```csharp
public int TargetRevision { get; }
```

Source: [`src/HelmSharp.Action/HelmLifecycleResults.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmLifecycleResults.cs#L14)

Resolved source revision, including for a request for the previous revision.

## `HelmRollbackRequest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmRollbackRequest.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L7) |

```csharp
public sealed class HelmRollbackRequest
```

Options for rolling a release back to a stored revision.

### Properties

```csharp
public string? Description { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L39`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L39)

Optional description stored on the new rollback revision.

```csharp
public bool DisableHooks { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L36)

Skip pre-rollback and post-rollback hooks.

```csharp
public string? KubeConfigContent { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L51`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L51)

Optional raw kubeconfig content used instead of HelmSharp.Action.HelmRollbackRequest.KubeConfigPath.

```csharp
public string? KubeConfigPath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L48`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L48)

Optional path to a kubeconfig file for this rollback call.

```csharp
public Dictionary<string, string>? Labels { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L42`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L42)

Labels applied to the new rollback revision, overriding labels from the target revision.

```csharp
public int? MaxHistory { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L45`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L45)

Maximum number of stored revisions to retain. Zero means no limit.

```csharp
public string? Namespace { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L18)

Target Kubernetes namespace; defaults to the configured default namespace.

```csharp
public string ReleaseName { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L10)

Release to roll back.

```csharp
public int Revision { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L15`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L15)

Target revision. A value of zero selects the previous non-uninstalled revision.

```csharp
public int? TimeoutSeconds { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L33`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L33)

Operation timeout in seconds. Must be greater than zero when specified; when omitted, the configured Helm timeout is used.

```csharp
public bool Wait { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L24`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L24)

Wait using HelmSharp's standard readiness polling before recording a deployed revision. The legacy Helm status-watcher strategy is not implemented or exposed.

```csharp
public bool WaitForJobs { get; set; }
```

Source: [`src/HelmSharp.Action/HelmRollbackRequest.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmRollbackRequest.cs#L27)

When waiting, also wait for Jobs to complete.

## `HelmServiceAdapters`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmServiceAdapters.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmServiceAdapters.cs#L14) |

```csharp
public static class HelmServiceAdapters
```

Explicitly binds repository, registry, metadata or Hub search capabilities to a legacy HelmSharp.Action.IHelmClient. These factories do not discover support. Use one only when the provider is known to implement every operation in that contract. For unknown clients, test the interface directly.

**Remarks:** Adapters borrow the client and forward each call to the matching overload without inspecting inputs, retrying or changing the returned task.

### Methods

```csharp
public static IHelmHubSearch ForHubSearch(IHelmClient client)
```

Source: [`src/HelmSharp.Action/HelmServiceAdapters.cs#L41`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmServiceAdapters.cs#L41)

Adapts a known implementation of every HelmSharp.Action.IHelmHubSearch operation.

**Parameters:**

- `client`: The existing client. The caller retains ownership.

**Returns:** A view exposing only this capability.

**Exceptions:**

- `System.ArgumentNullException`: client is null.

```csharp
public static IHelmMetadataClient ForMetadata(IHelmClient client)
```

Source: [`src/HelmSharp.Action/HelmServiceAdapters.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmServiceAdapters.cs#L34)

Adapts a known implementation of every HelmSharp.Action.IHelmMetadataClient operation.

**Parameters:**

- `client`: The existing client. The caller retains ownership.

**Returns:** A view exposing only this capability.

**Exceptions:**

- `System.ArgumentNullException`: client is null.

```csharp
public static IHelmRegistryClient ForRegistry(IHelmClient client)
```

Source: [`src/HelmSharp.Action/HelmServiceAdapters.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmServiceAdapters.cs#L27)

Adapts a known implementation of every HelmSharp.Action.IHelmRegistryClient operation.

**Parameters:**

- `client`: The existing client. The caller retains ownership.

**Returns:** A view exposing only this capability.

**Exceptions:**

- `System.ArgumentNullException`: client is null.

```csharp
public static IHelmRepositoryClient ForRepositories(IHelmClient client)
```

Source: [`src/HelmSharp.Action/HelmServiceAdapters.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmServiceAdapters.cs#L20)

Adapts a known implementation of every HelmSharp.Action.IHelmRepositoryClient operation.

**Parameters:**

- `client`: The existing client. The caller retains ownership.

**Returns:** A view exposing only this capability.

**Exceptions:**

- `System.ArgumentNullException`: client is null.

## `HelmServiceCollectionExtensions`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmServiceCollectionExtensions.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmServiceCollectionExtensions.cs#L7) |

```csharp
public static class HelmServiceCollectionExtensions
```

Registers the built-in Helm client and its focused capabilities.

### Methods

```csharp
public static IServiceCollection AddHelmClientCapabilities(this IServiceCollection services)
```

Source: [`src/HelmSharp.Action/HelmServiceCollectionExtensions.cs#L24`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmServiceCollectionExtensions.cs#L24)

Shares one scoped HelmSharp.Action.HelmClient across HelmSharp.Action.IHelmClient and the built-in capability interfaces. Existing capability registrations take precedence.

**Remarks:** Register an HelmSharp.Action.IHelmOptionsProvider for the built-in client. Register any existing client first. A single unkeyed scoped registration of the concrete implementation as either HelmClient or IHelmClient is reused. With a custom implementation, factory, instance, other lifetime or multiple client registrations, this method leaves the collection unchanged. In those cases bind only the capabilities the provider is known to support. Keyed clients are independent.

**Parameters:**

- `services`: The application's service collection.

**Returns:** The same collection, for chaining registrations.

**Exceptions:**

- `System.ArgumentNullException`: services is null.

## `HelmStepOutcome`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Action/HelmOperationEvidence.cs#L65`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L65) |

```csharp
public enum HelmStepOutcome
```

Observation for a single step. Caller cancellation is not a step outcome.

### Enum members

```csharp
Failed = 3
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L74`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L74)

The step failed.

```csharp
NotRun = 1
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L70`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L70)

The step was not reached.

```csharp
Succeeded = 2
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L72`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L72)

The step completed successfully.

```csharp
TimedOut = 4
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L76`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L76)

An operation-owned deadline expired.

```csharp
Unknown = 0
```

Source: [`src/HelmSharp.Action/HelmOperationEvidence.cs#L68`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmOperationEvidence.cs#L68)

The step's effect could not be confirmed.

## `HelmStoredHook`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L110`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L110) |

```csharp
public sealed class HelmStoredHook
```

Hook metadata and manifest, without executing the hook or fetching logs.

### Properties

```csharp
public IReadOnlyList<HelmHookDeletePolicy> DeletePolicies { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L133`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L133)

Recognized deletion policies in stored order.

```csharp
public IReadOnlyList<HelmHookEvent> Events { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L129`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L129)

Recognized hook events in stored order.

```csharp
public DateTimeOffset? LastRunCompletedAt { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L139`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L139)

Last recorded completion time, if available.

```csharp
public string? LastRunPhase { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L135`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L135)

Last recorded run phase, if available.

```csharp
public DateTimeOffset? LastRunStartedAt { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L137`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L137)

Last recorded start time, if available.

```csharp
public string Manifest { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L127`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L127)

Hook manifest, which may contain sensitive resource data.

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L125`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L125)

Resource name.

```csharp
public int Weight { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L131`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L131)

Hook execution weight.

## `HelmStoredManifest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L91`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L91) |

```csharp
public sealed class HelmStoredManifest : HelmReleaseIdentity
```

The stored manifest without re-rendering or hook extraction.

### Properties

```csharp
public string Manifest { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L96`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L96)

Original manifest text. May include sensitive resource data.

## `HelmStoredNotes`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L100`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L100) |

```csharp
public sealed class HelmStoredNotes : HelmReleaseIdentity
```

The notes for one release revision.

### Properties

```csharp
public string? Notes { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseSnapshots.cs#L106`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseSnapshots.cs#L106)

Rendered notes, or null instead of the command's placeholder.

## `HelmTemplateRequest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmTemplateRequest.cs#L8`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L8) |

```csharp
public class HelmTemplateRequest
```

Options for rendering a chart's templates without applying them.

### Properties

```csharp
public List<string>? ApiVersions { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L85`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L85)

API versions to use for Capabilities.

```csharp
public string Chart { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L17)

Chart reference: local path, archive path, or repo/chart name.

```csharp
public bool IncludeCRDs { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L64`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L64)

If true, include CRDs in the output.

```csharp
public bool IsUpgrade { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L90`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L90)

If true, render with .Release.IsUpgrade = true.

```csharp
public string? KubeVersion { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L79`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L79)

Kubernetes version to use for Capabilities.

```csharp
public string? Namespace { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L20)

Namespace exposed to templates as .Release.Namespace.

```csharp
public string? OutputDir { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L74`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L74)

Output directory for rendered templates (for helm template --output-dir).

```csharp
public IPostRenderer? PostRenderer { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L11)

Transforms rendered templates and hooks before they are used, matching Helm 4's combined post-rendering strategy.

```csharp
public string ReleaseName { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L14)

Release name used while rendering.

```csharp
public Dictionary<string, string>? SetFileValues { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L40)

Equivalent to helm --set-file: key is a values path, value is the file content.

```csharp
public Dictionary<string, string>? SetJsonValues { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L50`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L50)

Equivalent to helm --set-json: sets JSON values from command line.

```csharp
public Dictionary<string, string>? SetStringValues { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L45`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L45)

Equivalent to helm --set-string: forces string values (no type coercion).

```csharp
public Dictionary<string, string>? SetValues { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L35`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L35)

Equivalent to helm --set: key is a values path, value is a scalar expression.

```csharp
public bool ShowNotes { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L58`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L58)

Append nonempty chart notes to TemplateAsync command output (including the directory confirmation), not to exported YAML or typed manifests.

```csharp
public bool UseReleaseName { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L69`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L69)

If true, use release name as output directory prefix.

```csharp
public string? ValuesContent { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L53)

Raw values YAML content passed directly (equivalent to helm -f from stdin content).

```csharp
public string? ValuesFile { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L26)

Path to a single values file (equivalent to helm -f). For multiple values files, use HelmSharp.Action.HelmTemplateRequest.ValuesFiles instead.

```csharp
public List<string>? ValuesFiles { get; set; }
```

Source: [`src/HelmSharp.Action/HelmTemplateRequest.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmTemplateRequest.cs#L32)

Paths to multiple values files (equivalent to helm -f file1 -f file2). Applied in order; later files override earlier ones.

## `HelmTestRun`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmReleaseTestOperations.cs#L210`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseTestOperations.cs#L210) |

```csharp
public sealed class HelmTestRun : HelmReleaseIdentity
```

Successful release test run. Names are authorized domain data, not diagnostics.

### Properties

```csharp
public IReadOnlyList<HelmPassedTest> Tests { get; }
```

Source: [`src/HelmSharp.Action/HelmReleaseTestOperations.cs#L216`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmReleaseTestOperations.cs#L216)

Passed hooks in execution order. Empty when the deployed revision has no tests.

## `HelmUninstallRequest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmUninstallRequest.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L4) |

```csharp
public class HelmUninstallRequest
```

### Properties

```csharp
public HelmDeletionPropagation DeletionPropagation { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L45`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L45)

Gets or sets how Kubernetes handles dependents of every release resource deleted by uninstall. Defaults to HelmSharp.Action.HelmDeletionPropagation.Background. Hook cleanup uses background propagation.

```csharp
public bool DisableHooks { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L21`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L21)

Gets or sets whether Helm hooks are skipped during uninstall.

```csharp
public bool KeepHistory { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L16)

Gets or sets whether the release history is retained. Defaults to false, matching Helm's purge-by-default uninstall behavior.

```csharp
public string? KubeConfigContent { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L51`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L51)

Gets or sets optional raw kubeconfig content used instead of HelmSharp.Action.HelmUninstallRequest.KubeConfigPath.

```csharp
public string? KubeConfigPath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L48`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L48)

Gets or sets an optional path to a kubeconfig file for this uninstall call.

```csharp
public string? Namespace { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L10)

Gets or sets the namespace containing the release.

```csharp
public string ReleaseName { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L7)

Gets or sets the name of the release to uninstall.

```csharp
public int? TimeoutSeconds { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L39`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L39)

Gets or sets the optional operation timeout in seconds. Must be greater than zero when specified with HelmSharp.Action.HelmUninstallRequest.Wait. When omitted (null), uninstall skips the operation-wide timeout token while hooks and HelmSharp.Action.HelmUninstallRequest.Wait fall back to HelmSharp.Action.HelmExecutionOptions.TimeoutSeconds. Non-positive values also skip the operation-wide token and fall back for hooks, but reach HelmSharp.Kube.KubernetesResourceWaiter when HelmSharp.Action.HelmUninstallRequest.Wait is true and throw System.ArgumentOutOfRangeException after deletion (before release-history persistence).

```csharp
public bool Wait { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUninstallRequest.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUninstallRequest.cs#L27)

Gets or sets whether the operation polls via HelmSharp.Kube.KubernetesResourceWaiter.WaitForDeletedAsync(System.String,System.String,System.Threading.CancellationToken) until every deleted release resource is observed absent (or the timeout expires).

## `HelmUpgradeInstallRequest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L7) |

```csharp
public class HelmUpgradeInstallRequest
```

Options for installing a release or upgrading an existing one.

### Properties

```csharp
public bool Atomic { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L83`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L83)

If true, roll back or uninstall automatically when the operation fails.

```csharp
public string? CaFile { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L196`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L196)

CA bundle for HTTPS certificate verification.

```csharp
public string? CertFile { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L201`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L201)

Client SSL certificate file.

```csharp
public string Chart { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L16)

Chart reference: local path, archive path, or repo/chart name.

```csharp
public bool CleanupOnFail { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L86`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L86)

If true, delete newly created resources when the upgrade fails.

```csharp
public bool CreateNamespace { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L56`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L56)

Create the target namespace when it does not exist.

```csharp
public bool DependencyUpdate { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L266`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L266)

If true, update dependencies before installing.

```csharp
public string? Description { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L146`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L146)

Description for the release.

```csharp
public bool Devel { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L156`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L156)

If true, use development versions (alpha, beta, rc).

```csharp
public bool DisableHooks { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L116`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L116)

If true, disable hooks (pre-install, post-install, etc.).

```csharp
public bool DisableOpenApiValidation { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L251`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L251)

If true, disable OpenAPI validation.

```csharp
public bool DryRun { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L121`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L121)

If true, perform a dry run only (render but do not apply).

```csharp
public bool DryRunIsUpgrade { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L126`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L126)

If true, render a dry run with upgrade release state.

```csharp
public int DryRunRevision { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L131`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L131)

Release revision exposed while rendering a dry run.

```csharp
public bool EnableDns { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L261`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L261)

If true, enable DNS lookups when rendering templates.

```csharp
public bool Force { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L136`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L136)

If true, force resource replacement.

```csharp
public bool GenerateName { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L161`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L161)

If true, automatically generate the release name.

```csharp
public bool HideSecret { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L186`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L186)

If true, hide Kubernetes Secrets in dry-run output.

```csharp
public bool InsecureSkipTlsVerify { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L211`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L211)

If true, skip TLS certificate verification.

```csharp
public bool Install { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L141`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L141)

If true, install if the release does not exist.

```csharp
public string? KeyFile { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L206`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L206)

Client SSL key file.

```csharp
public string? Keyring { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L241`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L241)

Path to the keyring for provenance verification.

```csharp
public string? KubeConfigContent { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L95`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L95)

Raw kubeconfig content supplied inline instead of HelmSharp.Action.HelmUpgradeInstallRequest.KubeConfigPath.

```csharp
public string? KubeConfigPath { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L92`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L92)

Path to a kubeconfig file used for cluster access.

```csharp
public Dictionary<string, string>? Labels { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L151`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L151)

Labels to apply to the release metadata.

```csharp
public int? MaxHistory { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L80`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L80)

Limit the maximum number of revisions saved per release. 0 = no limit.

```csharp
public string? NameTemplate { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L166`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L166)

Template for generating release name (e.g., "%RELEASE-NAME%-mychart").

```csharp
public string? Namespace { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L19)

Target Kubernetes namespace; defaults to the configured default namespace.

```csharp
public bool PassCredentials { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L231`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L231)

If true, pass credentials to all domains.

```csharp
public string? Password { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L221`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L221)

Chart repository password.

```csharp
public bool PlainHttp { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L236`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L236)

If true, use plain HTTP for chart download.

```csharp
public IPostRenderer? PostRenderer { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L10)

Transforms rendered templates and hooks before they are used, matching Helm 4's combined post-rendering strategy.

```csharp
public string ReleaseName { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L13)

Release name to install or upgrade.

```csharp
public bool RenderSubchartNotes { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L181`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L181)

If true, render subchart notes along with the parent.

```csharp
public string? RepoUrl { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L226`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L226)

Chart repository URL.

```csharp
public bool ResetValues { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L105`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L105)

If true, reset values to chart defaults before applying.

```csharp
public bool ReuseValues { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L100`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L100)

If true, reuse the last release's values and merge with provided values.

```csharp
public bool RollbackOnFailure { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L176`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L176)

If true, rollback the upgrade to previous release on failure.

```csharp
public string? ServerSideApply { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L191`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L191)

Server-side apply mode: "true", "false", or "auto".

```csharp
public Dictionary<string, string>? SetFileValues { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L42`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L42)

Equivalent to helm --set-file: key is a values path, value is the file content.

```csharp
public Dictionary<string, string>? SetJsonValues { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L53)

Equivalent to helm --set-json: sets JSON values from command line. Key is the values path, value is a JSON string.

```csharp
public Dictionary<string, string>? SetStringValues { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L47)

Equivalent to helm --set-string: forces string values (no type coercion).

```csharp
public Dictionary<string, string>? SetValues { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L37)

Equivalent to helm --set: key is a values path, value is a scalar expression.

```csharp
public bool SkipCRDs { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L111`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L111)

If true, skip CRD installation.

```csharp
public bool SkipSchemaValidation { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L256`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L256)

If true, skip JSON schema validation.

```csharp
public bool TakeOwnership { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L171`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L171)

If true, ignore helm annotations and take ownership of existing resources.

```csharp
public int? TimeoutSeconds { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L75`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L75)

Maximum duration for apply, hooks, readiness polling, and cancellation. Must be greater than zero when specified; omitted uses HelmSharp.Action.HelmExecutionOptions.TimeoutSeconds.

```csharp
public string? Username { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L216`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L216)

Chart repository username.

```csharp
public string? ValuesContent { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L89`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L89)

Raw values YAML content passed directly (equivalent to helm -f from stdin content).

```csharp
public string? ValuesFile { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L28)

Path to a single values file (equivalent to helm -f). For multiple values files, use HelmSharp.Action.HelmUpgradeInstallRequest.ValuesFiles instead.

```csharp
public List<string>? ValuesFiles { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L34)

Paths to multiple values files (equivalent to helm -f file1 -f file2). Applied in order; later files override earlier ones.

```csharp
public bool Verify { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L246`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L246)

If true, verify the chart provenance before installing.

```csharp
public string? Version { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L22)

Chart version constraint; null accepts the resolvable version.

```csharp
public bool Wait { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L63`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L63)

Wait for HelmSharp's supported readiness predicates after apply. This is the standard polling strategy; Helm's legacy status-watcher strategy is not exposed because it is not implemented by HelmSharp.

```csharp
public bool WaitForJobs { get; set; }
```

Source: [`src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L69`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/HelmUpgradeInstallRequest.cs#L69)

If true and HelmSharp.Action.HelmUpgradeInstallRequest.Wait is true, wait for all Jobs to complete before marking the release successful. With HelmSharp.Action.HelmUpgradeInstallRequest.Atomic, waiting is also enabled for recovery.

## `IHelmChartClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmChartClient.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartClient.cs#L4) |

```csharp
public interface IHelmChartClient
```

Inspects chart metadata and contents and checks templates, without release operations.

### Methods

```csharp
public Task<CommandResult> LintAsync(string chartPath, string? valuesContent = null, Dictionary<string, string>? setValues = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartClient.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartClient.cs#L12)

Checks chart metadata and renders templates for lint diagnostics.

**Parameters:**

- `chartPath`: Path to the local chart.
- `valuesContent`: Optional inline YAML values.
- `setValues`: Optional value overrides keyed by path.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Warnings and errors. Warnings alone do not fail the command.

```csharp
public Task<CommandResult> ShowAllAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartClient.cs#L68`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartClient.cs#L68)

Inspects the chart in a single combined listing.

**Parameters:**

- `chartPath`: Path to the local chart.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Metadata, default values, templates, CRDs and rendered notes.

```csharp
public Task<CommandResult> ShowChartAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartClient.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartClient.cs#L36)

Reads chart metadata and template names.

**Parameters:**

- `chartPath`: Path to the local chart.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Chart metadata as JSON.

```csharp
public Task<CommandResult> ShowCrdsAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartClient.cs#L60`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartClient.cs#L60)

Lists custom resource definitions included in the chart.

**Parameters:**

- `chartPath`: Path to the local chart.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** YAML documents or a message indicating that no CRDs were found.

```csharp
public Task<CommandResult> ShowManifestAsync(string chartPath, string? version = null, string? valuesContent = null, Dictionary<string, string>? setValues = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartClient.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartClient.cs#L25)

Renders the chart under the fixed release name show without installing it.

**Parameters:**

- `chartPath`: Chart path or supported remote reference.
- `version`: Optional version for remote chart resolution.
- `valuesContent`: Optional inline YAML values.
- `setValues`: Optional value overrides keyed by path.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** The rendered manifest, not a stored release manifest.

```csharp
public Task<CommandResult> ShowReadmeAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartClient.cs#L52`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartClient.cs#L52)

Reads the README for the chart.

**Parameters:**

- `chartPath`: Path to the local chart.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** README content or a message indicating that no README was found.

```csharp
public Task<CommandResult> ShowValuesAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartClient.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartClient.cs#L44)

Reads the chart's default values without applying overrides.

**Parameters:**

- `chartPath`: Path to the local chart.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** The chart's values.yaml content.

## `IHelmChartCreator`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmChartClient.cs#L74`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartClient.cs#L74) |

```csharp
public interface IHelmChartCreator
```

Scaffolds new charts independently of inspection, distribution and publication.

### Methods

```csharp
public Task<CommandResult> CreateAsync(string chartName, string? destination = null, string? starter = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartClient.cs#L82`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartClient.cs#L82)

Creates a chart directory from the built-in scaffold or a supplied starter.

**Parameters:**

- `chartName`: Name of the new chart and directory.
- `destination`: Output directory, or null for the current directory.
- `starter`: Optional starter chart directory to copy.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Confirmation with the path to the created chart.

## `IHelmChartDistributionClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmChartDistributionClient.cs#L6`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartDistributionClient.cs#L6) |

```csharp
public interface IHelmChartDistributionClient
```

Packages and pulls charts. This contract does not imply publication support.

### Methods

```csharp
public Task<CommandResult> PackageAsync(HelmPackageRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartDistributionClient.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartDistributionClient.cs#L12)

Packages a chart with the requested options, including any requested dependency update.

**Parameters:**

- `request`: Chart directory, destination and packaging options.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** The archive path on success, or failure diagnostics.

```csharp
public Task<CommandResult> PackageAsync(string chartPath, string? destination = null, string? version = null, string? appVersion = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartDistributionClient.cs#L23`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartDistributionClient.cs#L23)

Packages a chart directory as a versioned .tgz archive.

**Parameters:**

- `chartPath`: Path to the local chart.
- `destination`: Output directory, or null for the current directory.
- `version`: Optional chart version override.
- `appVersion`: Optional application version override.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** The archive path on success, or failure diagnostics.

```csharp
public Task<CommandResult> PullAsync(HelmPullRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartDistributionClient.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartDistributionClient.cs#L34)

Pulls a chart with the requested source, verification and extraction options.

**Parameters:**

- `request`: Chart reference and pull options.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Confirmation with the resulting path.

```csharp
public Task<CommandResult> PullAsync(string chartRef, string? version = null, string? destination = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartDistributionClient.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartDistributionClient.cs#L44)

Downloads a chart archive without extracting it.

**Parameters:**

- `chartRef`: Chart reference to download.
- `version`: Optional version or version constraint to resolve.
- `destination`: Output directory, or null for the current directory.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Confirmation with the downloaded archive path.

## `IHelmChartPublisher`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmChartDistributionClient.cs#L52`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartDistributionClient.cs#L52) |

```csharp
public interface IHelmChartPublisher
```

Publishes charts to OCI registries. Discover this capability separately from packaging or credential management.

### Methods

```csharp
public Task<CommandResult> PushAsync(string chartRef, string remote, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmChartDistributionClient.cs#L59`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmChartDistributionClient.cs#L59)

Pushes an archive or packages and pushes a chart directory to an OCI destination.

**Parameters:**

- `chartRef`: Path to a local chart directory or packaged archive.
- `remote`: OCI destination, such as oci://registry.example.com/team.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** The published reference and digest on success, or failure diagnostics.

## `IHelmClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmClient.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L10) |

```csharp
public interface IHelmClient
```

Facade over Helm chart and release operations. The current implementation is a managed subset and does not require a helm executable on the host.

### Methods

```csharp
public Task<CommandResult> CreateAsync(string chartName, string? destination = null, string? starter = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L188`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L188)

```csharp
public Task<CommandResult> DependencyBuildAsync(HelmDependencyBuildRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L274`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L274)

Builds chart dependencies using an extensible request object.

```csharp
public Task<CommandResult> DependencyBuildAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L269`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L269)

```csharp
public Task<CommandResult> DependencyListAsync(HelmDependencyListRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L283`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L283)

Lists chart dependencies using an extensible request object.

```csharp
public Task<CommandResult> DependencyListAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L278`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L278)

```csharp
public Task<CommandResult> DependencyUpdateAsync(HelmDependencyUpdateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L199`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L199)

Updates chart dependencies using an extensible request object.

```csharp
public Task<CommandResult> DependencyUpdateAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L194`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L194)

```csharp
public Task<CommandResult> DiffAsync(string releaseName, HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L129`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L129)

```csharp
public Task<CommandResult> EnvAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L265`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L265)

```csharp
public Task<CommandResult> GetAllAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L106`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L106)

```csharp
public Task<CommandResult> GetHooksAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L100`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L100)

```csharp
public Task<CommandResult> GetManifestAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L88`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L88)

```csharp
public Task<CommandResult> GetNotesAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L94`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L94)

```csharp
public Task<CommandResult> GetValuesAsync(string releaseName, string? @namespace = null, bool allValues = false, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L71`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L71)

```csharp
public Task<CommandResult> GetValuesRevisionAsync(string releaseName, int revision, string? @namespace = null, bool allValues = false, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L78`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L78)

Gets values stored for a specific release revision. A revision of zero selects the latest stored revision.

```csharp
public Task<CommandResult> HistoryAsync(string releaseName, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L66`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L66)

```csharp
public Task<CommandResult> LintAsync(string chartPath, string? valuesContent = null, Dictionary<string, string>? setValues = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L135`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L135)

```csharp
public Task<CommandResult> ListReleasesAsync(string? @namespace = null, bool allNamespaces = false, string? selector = null, int? limit = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L15`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L15)

```csharp
public Task<CommandResult> PackageAsync(HelmPackageRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L184`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L184)

Packages a chart using an extensible request object.

```csharp
public Task<CommandResult> PackageAsync(string chartPath, string? destination = null, string? version = null, string? appVersion = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L176`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L176)

```csharp
public Task<CommandResult> PullAsync(HelmPullRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L172`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L172)

Pulls a chart using an extensible request object.

```csharp
public Task<CommandResult> PullAsync(string chartRef, string? version = null, string? destination = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L165`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L165)

Downloads a chart archive to the requested destination without extracting it.

```csharp
public Task<CommandResult> PushAsync(string chartRef, string remote, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L204`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L204)

Pushes a chart archive (.tgz) or chart directory to an OCI registry destination.

```csharp
public Task<CommandResult> RegistryLoginAsync(string host, string username, string password, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L230`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L230)

```csharp
public Task<CommandResult> RegistryLogoutAsync(string host, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L236`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L236)

```csharp
public Task<CommandResult> RepoAddAsync(string name, string url, string? username = null, string? password = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L210`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L210)

```csharp
public Task<CommandResult> RepoIndexAsync(HelmRepoIndexRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L247`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L247)

Generates a repository index using an extensible request object.

```csharp
public Task<CommandResult> RepoIndexAsync(string dirPath, string? url = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L241`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L241)

```csharp
public Task<CommandResult> RepoListAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L221`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L221)

```csharp
public Task<CommandResult> RepoRemoveAsync(string name, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L217`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L217)

```csharp
public Task<CommandResult> RepoUpdateAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L251`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L251)

```csharp
public Task<CommandResult> RollbackAsync(HelmRollbackRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L60`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L60)

Rolls a release back using lifecycle options.

```csharp
public Task<CommandResult> RollbackAsync(string releaseName, int revision, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L53)

```csharp
public Task<CommandResult> SearchHubAsync(string keyword, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L255`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L255)

```csharp
public Task<CommandResult> SearchRepoAsync(string keyword, string? repoUrl = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L224`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L224)

```csharp
public Task<CommandResult> ShowAllAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L260`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L260)

```csharp
public Task<CommandResult> ShowChartAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L148`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L148)

```csharp
public Task<CommandResult> ShowCrdsAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L160`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L160)

```csharp
public Task<CommandResult> ShowManifestAsync(string chartPath, string? version = null, string? valuesContent = null, Dictionary<string, string>? setValues = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L141`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L141)

```csharp
public Task<CommandResult> ShowReadmeAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L156`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L156)

```csharp
public Task<CommandResult> ShowValuesAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L152`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L152)

```csharp
public Task<CommandResult> StatusAsync(string releaseName, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L39`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L39)

```csharp
public Task<CommandResult> StatusRevisionAsync(string releaseName, int revision, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L45`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L45)

Gets the status stored for a specific release revision. A revision of zero selects the latest stored revision.

```csharp
public Task<CommandResult> TemplateAsync(HelmTemplateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L121`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L121)

```csharp
public Task<CommandResult> TemplateWithNotesAsync(HelmTemplateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L125`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L125)

```csharp
public Task<CommandResult> TestAsync(string releaseName, string? @namespace = null, int? timeoutSeconds = null, bool showLogs = false, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L113`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L113)

```csharp
public Task<CommandResult> UninstallAsync(HelmUninstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L35`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L35)

```csharp
public Task<CommandResult> UninstallAsync(string releaseName, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L30`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L30)

```csharp
public Task<CommandResult> UpgradeInstallAsync(HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L22)

```csharp
public IAsyncEnumerable<string> UpgradeInstallStreamAsync(HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L26)

```csharp
public Task<CommandResult> VersionAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmClient.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmClient.cs#L13)

## `IHelmDependencyClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmDependencyClient.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmDependencyClient.cs#L4) |

```csharp
public interface IHelmDependencyClient
```

Updates, rebuilds and inspects chart dependencies without requiring other chart capabilities.

### Methods

```csharp
public Task<CommandResult> DependencyBuildAsync(HelmDependencyBuildRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmDependencyClient.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmDependencyClient.cs#L10)

Rebuilds declared dependencies from Chart.lock using explicit options.

**Parameters:**

- `request`: Chart directory and dependency build options.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Build progress or diagnostics for a missing, stale or invalid lock or failed build.

```csharp
public Task<CommandResult> DependencyBuildAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmDependencyClient.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmDependencyClient.cs#L18)

Rebuilds declared dependencies from Chart.lock without resolving new versions.

**Parameters:**

- `chartPath`: Path to the local chart.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Build progress or failure diagnostics.

```csharp
public Task<CommandResult> DependencyListAsync(HelmDependencyListRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmDependencyClient.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmDependencyClient.cs#L26)

Lists the dependencies declared by the specified chart.

**Parameters:**

- `request`: Chart directory and dependency listing options.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** A dependency status table or a warning when no dependencies are declared.

```csharp
public Task<CommandResult> DependencyListAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmDependencyClient.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmDependencyClient.cs#L34)

Reads dependency status without installing dependencies.

**Parameters:**

- `chartPath`: Path to the local chart.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** A dependency status table or a warning when no dependencies are declared.

```csharp
public Task<CommandResult> DependencyUpdateAsync(HelmDependencyUpdateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmDependencyClient.cs#L42`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmDependencyClient.cs#L42)

Resolves declared dependencies with the supplied repository settings and updates Chart.lock.

**Parameters:**

- `request`: Chart directory and dependency update options.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Update progress or failure diagnostics.

```csharp
public Task<CommandResult> DependencyUpdateAsync(string chartPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmDependencyClient.cs#L50`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmDependencyClient.cs#L50)

Resolves declared dependencies and updates Chart.lock.

**Parameters:**

- `chartPath`: Path to the local chart.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Update progress or failure diagnostics.

## `IHelmHubSearch`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmHubSearch.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmHubSearch.cs#L4) |

```csharp
public interface IHelmHubSearch
```

Searches Artifact Hub independently of configured chart repositories.

### Methods

```csharp
public Task<CommandResult> SearchHubAsync(string keyword, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmHubSearch.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmHubSearch.cs#L10)

Searches Artifact Hub for charts matching a keyword.

**Parameters:**

- `keyword`: Search term.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** The JSON response with up to 20 results, or search failure diagnostics.

## `IHelmMetadataClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmMetadataClient.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmMetadataClient.cs#L4) |

```csharp
public interface IHelmMetadataClient
```

Reports product and environment information without accessing a cluster.

### Methods

```csharp
public Task<CommandResult> EnvAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmMetadataClient.cs#L15`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmMetadataClient.cs#L15)

Reports Helm-style environment settings.

**Parameters:**

- `cancellationToken`: The cancellation token for the operation.

**Returns:** Environment entries with defaults for unset values.

```csharp
public Task<CommandResult> VersionAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmMetadataClient.cs#L9`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmMetadataClient.cs#L9)

Reports the HelmSharp product version.

**Parameters:**

- `cancellationToken`: The cancellation token for the operation.

**Returns:** The product name and version.

## `IHelmOptionsProvider`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmOptionsProvider.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmOptionsProvider.cs#L10) |

```csharp
public interface IHelmOptionsProvider
```

Supplies the shared execution settings (kubeconfig, defaults, timeouts) used by HelmSharp operations.

### Methods

```csharp
public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmOptionsProvider.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmOptionsProvider.cs#L13)

Resolves the options in effect for the upcoming operation.

## `IHelmRegistryClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmRegistryClient.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRegistryClient.cs#L4) |

```csharp
public interface IHelmRegistryClient
```

Manages registry credentials. Login does not test connectivity or imply OCI pull or push support.

### Methods

```csharp
public Task<CommandResult> RegistryLoginAsync(string host, string username, string password, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmRegistryClient.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRegistryClient.cs#L12)

Stores credentials for a normalized registry host and updates registry metadata.

**Parameters:**

- `host`: Registry host, including its port when applicable.
- `username`: Registry username.
- `password`: Registry password or token.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Confirmation or diagnostics from credential storage, not a registry authentication check.

```csharp
public Task<CommandResult> RegistryLogoutAsync(string host, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmRegistryClient.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRegistryClient.cs#L22)

Removes stored credentials and metadata for a normalized registry host.

**Parameters:**

- `host`: Registry host, including its port when applicable.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Confirmation, including when no credentials were stored, or failure diagnostics.

## `IHelmReleaseClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmReleaseClient.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseClient.cs#L7) |

```csharp
public interface IHelmReleaseClient
```

Runs release lifecycle operations and test hooks. For rollback with explicit options, request HelmSharp.Action.IHelmRollbackRequestClient separately.

### Methods

```csharp
public Task<CommandResult> RollbackAsync(string releaseName, int revision, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseClient.cs#L52`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseClient.cs#L52)

Rolls a release back without waiting for readiness.

**Parameters:**

- `releaseName`: Release to roll back.
- `revision`: Target revision, or zero for the previous non-uninstalled revision.
- `namespace`: Release namespace, or null for the configured default.
- `cancellationToken`: Cancels the operation.

**Returns:** The result of restoring the target as a new revision.

```csharp
public Task<CommandResult> TestAsync(string releaseName, string? @namespace = null, int? timeoutSeconds = null, bool showLogs = false, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseClient.cs#L65`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseClient.cs#L65)

Executes test hooks for a release and records their results.

**Parameters:**

- `releaseName`: Release to test.
- `namespace`: Release namespace, or null for the configured default.
- `timeoutSeconds`: Hook timeout in seconds, or null for the configured timeout.
- `showLogs`: Reserved for compatibility. The built-in client does not stream hook logs.
- `cancellationToken`: Cancels the operation.

**Returns:** The test outcome, including any hook failures.

```csharp
public Task<CommandResult> UninstallAsync(HelmUninstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseClient.cs#L42`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseClient.cs#L42)

Uninstalls a release using the requested hook, deletion and history options.

**Parameters:**

- `request`: Target release and uninstall options.
- `cancellationToken`: Cancels the operation.

**Returns:** The uninstall outcome and diagnostics.

```csharp
public Task<CommandResult> UninstallAsync(string releaseName, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseClient.cs#L33`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseClient.cs#L33)

Uninstalls a release with default options, purging its history.

**Parameters:**

- `releaseName`: Release to uninstall.
- `namespace`: Release namespace, or null for the configured default.
- `cancellationToken`: Cancels the operation.

**Returns:** The uninstall outcome and diagnostics.

```csharp
public Task<CommandResult> UpgradeInstallAsync(HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseClient.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseClient.cs#L13)

Installs or upgrades a release and buffers its progress output.

**Parameters:**

- `request`: Release, chart, values and lifecycle options, including dry run.
- `cancellationToken`: Cancels the operation.

**Returns:** The progress chunks from HelmSharp.Action.IHelmReleaseClient.UpgradeInstallStreamAsync(HelmSharp.Action.HelmUpgradeInstallRequest,System.Threading.CancellationToken) with a newline after each.

```csharp
public IAsyncEnumerable<string> UpgradeInstallStreamAsync(HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseClient.cs#L24`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseClient.cs#L24)

Streams the progress of an install or upgrade as it executes.

**Parameters:**

- `request`: Release, chart, values and lifecycle options, including dry run.
- `cancellationToken`: Cancels the operation during enumeration.

**Returns:** A lazy stream of progress chunks. Enumeration starts the operation and can report recovery progress before throwing. Disposing early does not finish the deployment.

## `IHelmReleaseDiff`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmReleaseDiff.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseDiff.cs#L7) |

```csharp
public interface IHelmReleaseDiff
```

Compares a proposed release with stored state. Unlike HelmSharp.Action.IHelmRenderer, this operation requires read access to release history.

### Methods

```csharp
public Task<CommandResult> DiffAsync(string releaseName, HelmUpgradeInstallRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseDiff.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseDiff.cs#L14)

Renders a proposed install or upgrade without applying or persisting it.

**Parameters:**

- `releaseName`: Release whose history supplies the comparison baseline.
- `request`: Chart, values, namespace and cluster connection settings.
- `cancellationToken`: Cancels the operation.

**Returns:** The last deployed manifest, if any, followed by the proposed manifest, not a unified diff.

## `IHelmReleaseReader`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmReleaseReader.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L7) |

```csharp
public interface IHelmReleaseReader
```

Inspects stored releases without mutating them. Revision-specific status and values are separate capabilities on providers that support those queries.

### Methods

```csharp
public Task<CommandResult> GetAllAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseReader.cs#L97`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L97)

Reads release metadata, manifest and user-supplied values together.

**Parameters:**

- `releaseName`: Release to inspect.
- `namespace`: Release namespace, or null for the configured default.
- `revision`: Revision to read; zero selects the latest stored revision.
- `cancellationToken`: Cancels the operation.

**Returns:** The combined report, or failure diagnostics.

```csharp
public Task<CommandResult> GetHooksAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseReader.cs#L85`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L85)

Reads hook manifests and execution information without running hooks.

**Parameters:**

- `releaseName`: Release to inspect.
- `namespace`: Release namespace, or null for the configured default.
- `revision`: Revision to read; zero selects the latest stored revision.
- `cancellationToken`: Cancels the operation.

**Returns:** Hook details, a placeholder if absent, or failure diagnostics.

```csharp
public Task<CommandResult> GetManifestAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseReader.cs#L61`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L61)

Reads a stored manifest rather than rendering the chart again.

**Parameters:**

- `releaseName`: Release to inspect.
- `namespace`: Release namespace, or null for the configured default.
- `revision`: Revision to read; zero selects the latest stored revision.
- `cancellationToken`: Cancels the operation.

**Returns:** The manifest, or failure diagnostics.

```csharp
public Task<CommandResult> GetNotesAsync(string releaseName, string? @namespace = null, int revision = 0, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseReader.cs#L73`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L73)

Reads the rendered notes recorded for a release revision.

**Parameters:**

- `releaseName`: Release to inspect.
- `namespace`: Release namespace, or null for the configured default.
- `revision`: Revision to read; zero selects the latest stored revision.
- `cancellationToken`: Cancels the operation.

**Returns:** Stored notes, a placeholder if absent, or failure diagnostics.

```csharp
public Task<CommandResult> GetValuesAsync(string releaseName, string? @namespace = null, bool allValues = false, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseReader.cs#L49`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L49)

Reads values for the latest stored revision.

**Parameters:**

- `releaseName`: Release to inspect.
- `namespace`: Release namespace, or null for the configured default.
- `allValues`: Return computed values instead of user-supplied values.
- `cancellationToken`: Cancels the operation.

**Returns:** Values as YAML, or failure diagnostics.

```csharp
public Task<CommandResult> HistoryAsync(string releaseName, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseReader.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L38)

Reads the revision history of a release.

**Parameters:**

- `releaseName`: Release to inspect.
- `namespace`: Release namespace, or null for the configured default.
- `cancellationToken`: Cancels the operation.

**Returns:** Release history as JSON, or failure diagnostics.

```csharp
public Task<CommandResult> ListReleasesAsync(string? @namespace = null, bool allNamespaces = false, string? selector = null, int? limit = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseReader.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L16)

Lists deployed releases, applying a label selector before a positive limit.

**Parameters:**

- `namespace`: Release namespace, or null for the configured default.
- `allNamespaces`: Search all namespaces instead of the specified namespace.
- `selector`: Comma-separated exact key=value label matches.
- `limit`: Maximum number of results; null or zero does not limit the list.
- `cancellationToken`: Cancels the operation.

**Returns:** The matching release records as JSON, or failure diagnostics.

```csharp
public Task<CommandResult> StatusAsync(string releaseName, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseReader.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L28)

Reads the status of the latest stored revision.

**Parameters:**

- `releaseName`: Release to inspect.
- `namespace`: Release namespace, or null for the configured default.
- `cancellationToken`: Cancels the operation.

**Returns:** Release status as JSON, or failure diagnostics.

## `IHelmRenderer`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmRenderer.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRenderer.cs#L7) |

```csharp
public interface IHelmRenderer
```

Renders templates without reading or changing a release in the cluster. A renderer need not implement HelmSharp.Action.IHelmClient or release operations.

### Methods

```csharp
public Task<CommandResult> TemplateAsync(HelmTemplateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmRenderer.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRenderer.cs#L13)

Renders a chart without applying the resulting manifests.

**Parameters:**

- `request`: Chart, values, target capabilities and rendering options.
- `cancellationToken`: Cancels the operation.

**Returns:** Rendered YAML, or an output directory confirmation when writing files.

```csharp
public Task<CommandResult> TemplateWithNotesAsync(HelmTemplateRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmRenderer.cs#L21`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRenderer.cs#L21)

Renders a local chart and appends the rendered NOTES.txt.

**Parameters:**

- `request`: Rendering inputs with a directly loadable chart path.
- `cancellationToken`: Cancels the operation.

**Returns:** The manifest and notes separated by the NOTES.txt heading.

## `IHelmRepositoryClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmRepositoryClient.cs#L6`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRepositoryClient.cs#L6) |

```csharp
public interface IHelmRepositoryClient
```

Manages chart repositories, their indexes and repository search. Does not imply OCI support.

### Methods

```csharp
public Task<CommandResult> RepoAddAsync(string name, string url, string? username = null, string? password = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmRepositoryClient.cs#L15`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRepositoryClient.cs#L15)

Adds or updates a named chart repository. Optional credentials are stored with its configuration.

**Parameters:**

- `name`: Repository name.
- `url`: Chart repository URL.
- `username`: Optional repository username.
- `password`: Optional repository password.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** A confirmation naming the configured repository.

```csharp
public Task<CommandResult> RepoIndexAsync(HelmRepoIndexRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmRepositoryClient.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRepositoryClient.cs#L40)

Builds a repository index using the supplied output, merge and archive options.

**Parameters:**

- `request`: Repository index options.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** The generated index location.

```csharp
public Task<CommandResult> RepoIndexAsync(string dirPath, string? url = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmRepositoryClient.cs#L49`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRepositoryClient.cs#L49)

Builds a repository index from the chart archives in a directory.

**Parameters:**

- `dirPath`: Directory containing chart archives.
- `url`: Optional base URL for the chart archives.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** The generated index location.

```csharp
public Task<CommandResult> RepoListAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmRepositoryClient.cs#L33`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRepositoryClient.cs#L33)

Lists configured chart repositories.

**Parameters:**

- `cancellationToken`: The cancellation token for the operation.

**Returns:** The repositories as JSON.

```csharp
public Task<CommandResult> RepoRemoveAsync(string name, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmRepositoryClient.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRepositoryClient.cs#L26)

Removes the named repository from the configuration.

**Parameters:**

- `name`: Repository name.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** A confirmation naming the removed repository.

```csharp
public Task<CommandResult> RepoUpdateAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmRepositoryClient.cs#L57`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRepositoryClient.cs#L57)

Refreshes the cached indexes of the configured repositories.

**Parameters:**

- `cancellationToken`: The cancellation token for the operation.

**Returns:** Per-repository results and totals. Individual refresh failures do not fail the command.

```csharp
public Task<CommandResult> SearchRepoAsync(string keyword, string? repoUrl = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmRepositoryClient.cs#L65`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmRepositoryClient.cs#L65)

Searches configured repositories or a single repository for charts.

**Parameters:**

- `keyword`: Search term.
- `repoUrl`: Search only this repository URL, or null for all configured repositories.
- `cancellationToken`: The cancellation token for the operation.

**Returns:** Matching chart entries as JSON.

## `IHelmRevisionStatusReader`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmReleaseReader.cs#L105`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L105) |

```csharp
public interface IHelmRevisionStatusReader
```

Opt-in status lookup by revision, independent of revision-specific values support.

### Methods

```csharp
public Task<CommandResult> StatusRevisionAsync(string releaseName, int revision, string? @namespace = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseReader.cs#L113`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L113)

Reads status for the requested release revision.

**Parameters:**

- `releaseName`: Release to inspect.
- `revision`: Revision to read; zero selects the latest stored revision.
- `namespace`: Release namespace, or null for the configured default.
- `cancellationToken`: Cancels the operation.

**Returns:** Release status as JSON, or failure diagnostics.

## `IHelmRevisionValuesReader`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmReleaseReader.cs#L121`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L121) |

```csharp
public interface IHelmRevisionValuesReader
```

Opt-in values lookup by revision, independent of revision-specific status support.

### Methods

```csharp
public Task<CommandResult> GetValuesRevisionAsync(string releaseName, int revision, string? @namespace = null, bool allValues = false, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseReader.cs#L130`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseReader.cs#L130)

Reads values for the requested release revision.

**Parameters:**

- `releaseName`: Release to inspect.
- `revision`: Revision to read; zero selects the latest stored revision.
- `namespace`: Release namespace, or null for the configured default.
- `allValues`: Return computed values instead of user-supplied values.
- `cancellationToken`: Cancels the operation.

**Returns:** Values as YAML, or failure diagnostics.

## `IHelmRollbackRequestClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Action/IHelmReleaseClient.cs#L77`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseClient.cs#L77) |

```csharp
public interface IHelmRollbackRequestClient
```

Opt-in rollback with request options. Check for this interface before requesting options from a legacy client; do not fall back to the non-waiting overload.

### Methods

```csharp
public Task<CommandResult> RollbackAsync(HelmRollbackRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Action/IHelmReleaseClient.cs#L83`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/IHelmReleaseClient.cs#L83)

Rolls a release back using an explicit set of lifecycle options.

**Parameters:**

- `request`: Release, target revision and options. Waiting is enabled by default.
- `cancellationToken`: Cancels the operation.

**Returns:** The result of restoring the target as a new revision.

## `KubeVersionValidator`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `class` |
| Source | [`src/HelmSharp.Action/KubeVersionValidator.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/KubeVersionValidator.cs#L13) |

```csharp
public static class KubeVersionValidator
```

Validates chart kubeVersion requirements against the cluster version. Implements Helm's kubeVersion compatibility check. Constraint forms mirror Helm/Masterminds SemVer: comparison operators (&gt;=, &lt;=, &gt;, &lt;, =), tilde (~1.25.0), caret (^1.20.0), wildcards (1.25.x), and bare minor versions (1.25). Unparseable constraints or cluster versions are treated as compatible so validation never blocks a chart on metadata it cannot understand.

### Methods

```csharp
public static bool IsCompatible(string chartKubeVersion, string clusterVersion)
```

Source: [`src/HelmSharp.Action/KubeVersionValidator.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/KubeVersionValidator.cs#L22)

Checks if a chart's kubeVersion requirement is satisfied by the cluster version. Supports SemVer ranges: &gt;=1.20, ~1.25, ^1.20, 1.25.x, etc.

**Parameters:**

- `chartKubeVersion`: Constraint from Chart.yaml's kubeVersion field.
- `clusterVersion`: Cluster Kubernetes version (a leading 'v' is ignored).

**Returns:** True when compatible, when no requirement is set, or when input cannot be parsed.

```csharp
public static (bool Compatible, string Message) Validate(string chartKubeVersion, string clusterVersion)
```

Source: [`src/HelmSharp.Action/KubeVersionValidator.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Action/KubeVersionValidator.cs#L40)

Returns a detailed compatibility result with a human-readable message, suitable for warnings or failure output.
