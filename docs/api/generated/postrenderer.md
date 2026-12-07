# HelmSharp.PostRenderer Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net8.0`, `net9.0`, `net10.0`

## `IPostRenderer`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.PostRenderer` |
| Kind | `interface` |
| Source | [`src/HelmSharp.PostRenderer/IPostRenderer.cs#L8`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.PostRenderer/IPostRenderer.cs#L8) |

```csharp
public interface IPostRenderer
```

Transforms rendered manifests after template rendering (equivalent to Helm's --post-renderer).

### Methods

```csharp
public Task<string> RunAsync(string renderedManifest, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.PostRenderer/IPostRenderer.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.PostRenderer/IPostRenderer.cs#L11)

Runs the post-renderer over the rendered manifest YAML and returns the rewritten YAML.
