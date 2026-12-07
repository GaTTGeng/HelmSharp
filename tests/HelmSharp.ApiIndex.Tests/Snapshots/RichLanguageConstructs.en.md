# HelmSharp.Sample Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net10.0`

## `IProjection<out T>`

| Field | Value |
| --- | --- |
| Namespace | `Sample.Alpha` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Sample/Alpha/Projection.cs#L10`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Alpha/Projection.cs#L10) |

```csharp
public interface IProjection<out T>
```

Covariant read-only projection.

**Type parameters:**

- `T`: Element type.

### Properties

```csharp
public IReadOnlyList<T?> Items { get; }
```

Source: [`src/HelmSharp.Sample/Alpha/Projection.cs#L12`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Alpha/Projection.cs#L12)

## `ProjectionExtensions`

| Field | Value |
| --- | --- |
| Namespace | `Sample.Alpha` |
| Kind | `class` |
| Source | [`src/HelmSharp.Sample/Alpha/Projection.cs#L15`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Alpha/Projection.cs#L15) |

```csharp
public static class ProjectionExtensions
```

### Methods

```csharp
public static int CountNonNull<T>(this IProjection<T> source) where T : class
```

Source: [`src/HelmSharp.Sample/Alpha/Projection.cs#L23`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Alpha/Projection.cs#L23)

Counts non-null items in the projection.

**Type parameters:**

- `T`: Reference element type.

**Parameters:**

- `source`: Projection to inspect.

**Returns:** Number of non-null entries.

## `Repository<TKey, TValue>`

| Field | Value |
| --- | --- |
| Namespace | `Sample.Zeta` |
| Kind | `class` |
| Source | [`src/HelmSharp.Sample/Zeta/Repository.cs#L16`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L16) |

```csharp
public class Repository<TKey, TValue> where TKey : notnull where TValue : class, IComparable<TValue>, new()
```

Generic repository with constraints, nullable annotations, overloads, and XML docs.

**Remarks:** Supports &#123;&#123; .Values.name &#125;&#125; and generic &lt;T&gt; references.

**Type parameters:**

- `TKey`: Non-null lookup key.
- `TValue`: Reference value type.

### Constants

```csharp
public const int DefaultLimit = 64
```

Source: [`src/HelmSharp.Sample/Zeta/Repository.cs#L23`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L23)

Default capacity limit.

### Constructors

```csharp
public Repository(string? name = null)
```

Source: [`src/HelmSharp.Sample/Zeta/Repository.cs#L29`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L29)

Initializes a repository with an optional name.

**Parameters:**

- `name`: Optional display name.

### Properties

```csharp
public int Count { get; }
```

Source: [`src/HelmSharp.Sample/Zeta/Repository.cs#L35`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L35)

Current count of stored entries.

**Value:** Always non-negative.

```csharp
public string? UndocumentedTag { get; set; }
```

Source: [`src/HelmSharp.Sample/Zeta/Repository.cs#L37`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L37)

### Methods

```csharp
public TValue? Find(TKey key, TValue? fallback = null)
```

Source: [`src/HelmSharp.Sample/Zeta/Repository.cs#L47`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L47)

Resolves an item by key.

**Parameters:**

- `key`: Key to locate.
- `fallback`: Optional fallback value.

**Returns:** The resolved value, or null when absent.

**Exceptions:**

- `System.ArgumentNullException`: Thrown when key is null.
- `System.InvalidOperationException`: Thrown when the repository is closed.

```csharp
public Task<TValue?> Find(TKey key, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Sample/Zeta/Repository.cs#L55`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L55)

Resolves an item asynchronously.

**Parameters:**

- `key`: Key to locate.
- `cancellationToken`: Token to cancel the lookup.

**Returns:** A task returning the resolved value or null.

```csharp
public TResult Transform<TResult>(TKey key, Func<TValue?, TResult> selector) where TResult : notnull
```

Source: [`src/HelmSharp.Sample/Zeta/Repository.cs#L58`](https://example.invalid/repo/blob/master/src/HelmSharp.Sample/Zeta/Repository.cs#L58)
