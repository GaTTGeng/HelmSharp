# Values options contract

**Design only ([#303](https://github.com/GaTTGeng/HelmSharp/issues/303)).** The options overload is not available yet. Use the [current values API](../guide/values.md) today.

## Decision

Add one mutable `HelmSharp.Chart.HelmValuesOptions` class, not a builder. Use the property names and types of `HelmTemplateRequest` and `HelmUpgradeInstallRequest` so callers can transfer their inputs without converting file contents into paths or losing a string's type. The proposed overload on `HelmValues` is:

```csharp
public static Task<Dictionary<string, object?>> BuildAsync(
    HelmChart chart, HelmValuesOptions options, CancellationToken cancellationToken = default);
```

Require a chart and options; an empty options instance means chart defaults. Keep both eight-argument overloads, including their parameter names and null handling, callable without warnings. The new arity avoids ambiguity with the single-file and multiple-file calls inherited from 1.x. Under the [current 2.x policy](../versioning.md), verify source and binary compatibility before shipping the addition. No deprecation or migration is required.

## Inputs, lowest to highest precedence

All properties have public getters and setters and default to null (source absent). The table names the existing parameters the adapter must pass to the same merge pipeline, **not** a second implementation.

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
- For the new overload only, reject null chart/options, null override values and invalid override keys. Require nonblank dot-separated names, each optionally followed by one nonnegative decimal list index fitting `Int32` (for example `servers[0].port`). Reject empty segments, unmatched brackets and stray index text rather than partially matching. Preserve names as supplied. An empty override string is valid.
- Use argument errors for invalid options. Identify the property and offending key or file position, never the supplied value. Keep I/O, YAML and cancellation failures distinguishable; avoid echoing input text or parser excerpts in diagnostics, logs or string representations. Do not change legacy diagnostics.

`HelmValuesContractTests` pins the existing overloads at the merge, read, cancellation and rendering boundaries. Run the same cases against the adapter when implementing [#304](https://github.com/GaTTGeng/HelmSharp/issues/304).
