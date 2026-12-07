# Fixture Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net10.0`

## `HelmHookDeletePolicy`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Action` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Action/HelmHookExecutor.cs#L9`](https://example.invalid/repo/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L9) |

```csharp
public enum HelmHookDeletePolicy
```

Hook delete policy.

### Enum members

```csharp
BeforeHookCreation = 0
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L12`](https://example.invalid/repo/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L12)

Delete an earlier instance before creating the hook.

```csharp
HookFailed = 2
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L18`](https://example.invalid/repo/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L18)

Attempt bounded cleanup after hook failure.

```csharp
HookSucceeded = 1
```

Source: [`src/HelmSharp.Action/HelmHookExecutor.cs#L15`](https://example.invalid/repo/blob/master/src/HelmSharp.Action/HelmHookExecutor.cs#L15)

Delete the hook after its execution succeeds.
