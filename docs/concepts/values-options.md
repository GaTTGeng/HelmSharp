# Values options contract

The options overload is available on the development branch. For a package without this overload, use the [eight-argument values API](../guide/values.md).

## Decision

`HelmSharp.Chart.HelmValuesOptions` is a mutable class, not a builder. Its property names and types match `HelmTemplateRequest` and `HelmUpgradeInstallRequest` so callers can transfer their inputs without converting file contents into paths or losing a string's type. The overload on `HelmValues` is:

```csharp
public static Task<Dictionary<string, object?>> BuildAsync(
    HelmChart chart, HelmValuesOptions options, CancellationToken cancellationToken = default);
```

Pass a chart and options; an empty options instance means chart defaults. Both eight-argument overloads retain their parameter names and null handling. The new arity avoids ambiguity with the single-file and multiple-file calls inherited from 1.x. Neither overload is deprecated; no migration is required under the [current 2.x policy](../versioning.md).

## Inputs, lowest to highest precedence

All properties have public getters and setters and default to null (source absent). The table names the existing parameters used by the shared merge pipeline.

| Property | Existing input | Meaning |
| --- | --- | --- |
| None | `chart` | Chart and enabled dependency defaults; prune null map entries in defaults, not explicit user nulls. |
| `ValuesFile` (`string?`), `ValuesFiles` (`List<string>?`) | `valuesFiles` | YAML paths. Apply the single path first, then list order. As in the requests, omit list entries exactly equal to the single path; do not otherwise deduplicate, sort or resolve paths. |
| `ValuesContent` (`string?`) | `valuesContent` | Inline YAML mapping after the files. |
| `SetFileValues` | `setFileValues` | Raw **contents**, including whitespace. Never open the value as a file. |
| `SetStringValues` | `setStringValues` | Literal strings, including leading zeroes. |
| `SetValues` | `setValues` | YAML coercion, including booleans, numbers, nulls and collections. Quoted scalars and the empty string remain strings; parse failures retain the text. |
| `SetJsonValues` | `setJsonValues` | JSON values, including arrays and null. JSON numbers currently become `double`, even for integers; a bare integer in `SetValues` becomes `long`. Malformed JSON or duplicate object names that fail conversion retain the original string. |

Each `Set*` property is a `Dictionary<string, string>?`. The caller's comparer and prior assignments determine which entries reach the call. Apply them in enumeration order: a scalar at `app` replaces an earlier `app.port`; writing the child last creates a map instead. Maps merge recursively, while later scalar or list values replace earlier ones. Do not flatten keys, reorder overrides or evaluate template text. The renderer exposes the result as `.Values`; only explicit `tpl` evaluates a template stored there.

## Lifetime, validation and failures

- Options belong to the caller. Snapshot paths, keys and strings at each call, preserving order and comparers. Do not mutate or cache the caller's collections. Reuse between builds is fine; concurrent mutation during capture is unsupported. Every build returns a fresh mutable result.
- Skip blank file entries and blank inline YAML. Read each remaining path at build time, in sequence, not in a property setter or a preflight check. Pass the token to each read. An already cancelled token cancels a read, but an in-memory build does not poll it. The existing enumerable overload still reads each occurrence before asking for the next path.
- Keep YAML parsing and file failures at their original stage: a missing file fails its read, duplicate YAML mapping keys fail parsing, and a non-mapping document contributes no keys. Do not silently skip errors or treat a pre-cancelled read as an invalid value.
- Only the options overload rejects null chart/options, null override values and invalid override keys. Use nonblank dot-separated names, each optionally followed by one nonnegative decimal list index fitting `Int32` (for example `servers[0].port`). Reject empty segments, unmatched brackets and stray index text rather than partially matching. Preserve names as supplied. An empty override string is valid.
- Invalid options raise argument errors naming the property and key. The options overload reports file positions using zero-based indices. File I/O, YAML parsing and cancellation failures remain distinguishable, without echoing supplied contents, paths or parser excerpts. Legacy diagnostics are unchanged.
