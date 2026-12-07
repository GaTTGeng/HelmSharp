# HelmSharp.PostRenderer 公共 API 索引

> 自动生成的公共 API 索引。本页由 `docs/scripts/generate-api-reference.ps1`（`tools/HelmSharp.ApiIndex`）基于 Roslyn 语义分析生成。本页是公共 API 索引，并非完整的 API 参考文档；人工整理的使用建议在对应包页面中维护。

此页按命名空间和类型列出公开可调用类型、完整 C# 签名、源码位置以及源码中已编写的 XML 文档。

目标框架：`net8.0`、`net9.0`、`net10.0`

## `IPostRenderer`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.PostRenderer` |
| 类型类别 | `interface` |
| 源文件 | [`src/HelmSharp.PostRenderer/IPostRenderer.cs#L8`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.PostRenderer/IPostRenderer.cs#L8) |

```csharp
public interface IPostRenderer
```

Transforms rendered manifests after template rendering (equivalent to Helm's --post-renderer).

### 方法

```csharp
public Task<string> RunAsync(string renderedManifest, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.PostRenderer/IPostRenderer.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.PostRenderer/IPostRenderer.cs#L11)

Runs the post-renderer over the rendered manifest YAML and returns the rewritten YAML.
