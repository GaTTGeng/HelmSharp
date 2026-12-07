# HelmSharp.Multi Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net8.0`, `net9.0`, `net10.0`

## `Net10OnlyFeature`

| Field | Value |
| --- | --- |
| Namespace | `Sample.MultiTarget` |
| Kind | `class` |
| Target frameworks | `net10.0` |
| Source | [`src/HelmSharp.Multi/RuntimeBridge.cs#L29`](https://example.invalid/repo/blob/master/src/HelmSharp.Multi/RuntimeBridge.cs#L29) |

```csharp
public sealed class Net10OnlyFeature
```

### Properties

```csharp
public int Version { get; }
```

Source: [`src/HelmSharp.Multi/RuntimeBridge.cs#L31`](https://example.invalid/repo/blob/master/src/HelmSharp.Multi/RuntimeBridge.cs#L31)

## `RuntimeBridge`

| Field | Value |
| --- | --- |
| Namespace | `Sample.MultiTarget` |
| Kind | `class` |
| Source | [`src/HelmSharp.Multi/RuntimeBridge.cs#L9`](https://example.invalid/repo/blob/master/src/HelmSharp.Multi/RuntimeBridge.cs#L9), [`src/HelmSharp.Multi/RuntimeBridge.cs#L11`](https://example.invalid/repo/blob/master/src/HelmSharp.Multi/RuntimeBridge.cs#L11) |

```csharp
// net8.0, net9.0
public sealed class RuntimeBridge
```

```csharp
// net10.0
public sealed class RuntimeBridge : IDisposable
```

Type with target-framework-dependent base interface and member.

### Properties

```csharp
public string Name { get; }
```

Source: [`src/HelmSharp.Multi/RuntimeBridge.cs#L14`](https://example.invalid/repo/blob/master/src/HelmSharp.Multi/RuntimeBridge.cs#L14)

### Methods

```csharp
public ReadOnlySpan<char> AsSpan()
```

Source: [`src/HelmSharp.Multi/RuntimeBridge.cs#L20`](https://example.invalid/repo/blob/master/src/HelmSharp.Multi/RuntimeBridge.cs#L20) · Target frameworks: `net9.0`, `net10.0`

Available on .NET 9 and newer.

```csharp
public void Dispose()
```

Source: [`src/HelmSharp.Multi/RuntimeBridge.cs#L24`](https://example.invalid/repo/blob/master/src/HelmSharp.Multi/RuntimeBridge.cs#L24) · Target frameworks: `net10.0`
