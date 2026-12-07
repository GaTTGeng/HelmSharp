# HelmSharp.Sample 公共 API 索引

> 自动生成的公共 API 索引。本页由 `docs/scripts/generate-api-reference.ps1`（`tools/HelmSharp.ApiIndex`）基于 Roslyn 语义分析生成。本页是公共 API 索引，并非完整的 API 参考文档；人工整理的使用建议在对应包页面中维护。

此页按命名空间和类型列出公开可调用类型、完整 C# 签名、源码位置以及源码中已编写的 XML 文档。

目标框架：`net10.0`

## `IProjection<out T>`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `Sample.Alpha` |
| 类型类别 | `interface` |
| 源文件 | [`src/HelmSharp.Sample/Alpha/Projection.cs#L10`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Alpha/Projection.cs#L10) |

```csharp
public interface IProjection<out T>
```

Covariant read-only projection.

**类型参数：**

- `T`：Element type.

### 属性

```csharp
public IReadOnlyList<T?> Items { get; }
```

源文件：[`src/HelmSharp.Sample/Alpha/Projection.cs#L12`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Alpha/Projection.cs#L12)

## `ProjectionExtensions`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `Sample.Alpha` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Sample/Alpha/Projection.cs#L15`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Alpha/Projection.cs#L15) |

```csharp
public static class ProjectionExtensions
```

### 方法

```csharp
public static int CountNonNull<T>(this IProjection<T> source) where T : class
```

源文件：[`src/HelmSharp.Sample/Alpha/Projection.cs#L23`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Alpha/Projection.cs#L23)

Counts non-null items in the projection.

**类型参数：**

- `T`：Reference element type.

**参数：**

- `source`：Projection to inspect.

**返回值：**Number of non-null entries.

## `Repository<TKey, TValue>`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `Sample.Zeta` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Sample/Zeta/Repository.cs#L16`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L16) |

```csharp
public class Repository<TKey, TValue> where TKey : notnull where TValue : class, IComparable<TValue>, new()
```

Generic repository with constraints, nullable annotations, overloads, and XML docs.

**备注：**Supports &#123;&#123; .Values.name &#125;&#125; and generic &lt;T&gt; references.

**类型参数：**

- `TKey`：Non-null lookup key.
- `TValue`：Reference value type.

### 常量

```csharp
public const int DefaultLimit = 64
```

源文件：[`src/HelmSharp.Sample/Zeta/Repository.cs#L23`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L23)

Default capacity limit.

### 构造函数

```csharp
public Repository(string? name = null)
```

源文件：[`src/HelmSharp.Sample/Zeta/Repository.cs#L29`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L29)

Initializes a repository with an optional name.

**参数：**

- `name`：Optional display name.

### 属性

```csharp
public int Count { get; }
```

源文件：[`src/HelmSharp.Sample/Zeta/Repository.cs#L35`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L35)

Current count of stored entries.

**值：**Always non-negative.

```csharp
public string? UndocumentedTag { get; set; }
```

源文件：[`src/HelmSharp.Sample/Zeta/Repository.cs#L37`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L37)

### 方法

```csharp
public TValue? Find(TKey key, TValue? fallback = null)
```

源文件：[`src/HelmSharp.Sample/Zeta/Repository.cs#L47`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L47)

Resolves an item by key.

**参数：**

- `key`：Key to locate.
- `fallback`：Optional fallback value.

**返回值：**The resolved value, or null when absent.

**异常：**

- `System.ArgumentNullException`：Thrown when key is null.
- `System.InvalidOperationException`：Thrown when the repository is closed.

```csharp
public Task<TValue?> Find(TKey key, CancellationToken cancellationToken = default)
```

源文件：[`src/HelmSharp.Sample/Zeta/Repository.cs#L55`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L55)

Resolves an item asynchronously.

**参数：**

- `key`：Key to locate.
- `cancellationToken`：Token to cancel the lookup.

**返回值：**A task returning the resolved value or null.

```csharp
public TResult Transform<TResult>(TKey key, Func<TValue?, TResult> selector) where TResult : notnull
```

源文件：[`src/HelmSharp.Sample/Zeta/Repository.cs#L58`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L58)
