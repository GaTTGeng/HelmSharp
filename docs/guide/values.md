# Values and overrides

Values are the boundary between your application and a chart. Build them once, keep the inputs that produced them, and use the same result for every preview or deployment decision that must be reproducible.

## Preview a chart with two overrides

`HelmValuesOptions` is on the development branch. If your package lacks it, including 2.1.0, use the [existing overload](#existing-overload). Both eight-argument overloads remain supported.

Copy the methods below into a static class in a C# 12 project with implicit usings, references to HelmSharp.Chart and HelmSharp.Engine, and these imports:

```csharp
using HelmSharp.Chart;
using HelmSharp.Engine;
```

<<< @/snippets/HelmSharp.DocsSnippets/ValuesExamples.cs#values-preview{csharp}

From the repository root, pass `"examples/sample-chart"` to `RenderPreviewAsync`. The result contains `replicas: 2` and `image: nginx:001`. The first override is an integer; the second keeps its leading zeroes. No cluster is needed. To use defaults alone, call `await HelmValues.BuildAsync(chart, new HelmValuesOptions())`.

## Precedence

`HelmValues.BuildAsync` merges sources from top to bottom; a source later in the table overrides an earlier value at the same path.

| Order | Source | Typical use |
| ---: | --- | --- |
| 1 | Chart and subchart defaults | The chart's `values.yaml` files. |
| 2 | `ValuesFile`, then `ValuesFiles` | YAML paths, applied left to right. The list skips exact matches of the single path. |
| 3 | `ValuesContent` | YAML held by a database, API request, or generated configuration. |
| 4 | `SetFileValues` | File content assigned to a value path. |
| 5 | `SetStringValues` | A value that must remain a string. |
| 6 | `SetValues` | Helm `--set`-style scalar overrides. |
| 7 | `SetJsonValues` | A JSON object or array assigned to a path. |

## Layer files, inline YAML and overrides

<<< @/snippets/HelmSharp.DocsSnippets/ValuesExamples.cs#values-layered{csharp}

Pass a loaded sample chart and three local paths. For example, put `replicaCount: 2` in the base file, `replicaCount: 3` in the environment file and a line of text in the banner file.

- The inline YAML raises the count to `4`; `SetValues` wins with `5`. The property order in the initializer does not set precedence.
- `SetFileValues` stores the banner text, including its final newline, not its path. The method reads it explicitly; the SDK reads the two YAML paths.
- `service.ports` is a list of objects, not JSON text. Malformed JSON falls back to text, so validate it first if the chart requires a list. This example inspects the values map; the sample deployment itself reads `service.port`.

## Reuse and diagnostics

Each call snapshots the paths and overrides before the first read. You can reuse options between calls, but do not mutate the collections during capture. Files are read again on every build. Cancellation applies to file reads, not an in-memory merge.

An invalid override such as `servers[].port` raises an argument error naming the property and key. File errors identify `ValuesFile` or a zero-based position such as `ValuesFiles[0]`; malformed inline YAML identifies `ValuesContent`. The options overload omits input text and file paths from those errors. Handle errors from your own banner read separately. See the [values options contract](../concepts/values-options.md).

## Existing overload

No migration is required. To switch later, keep the chart and token, move the other named arguments to the matching PascalCase properties and omit unused inputs. Keep passing file **contents** to `SetFileValues`.

```csharp
var license = await File.ReadAllTextAsync(licensePath, cancellationToken);

var values = await HelmValues.BuildAsync(
    chart,
    valuesFiles: ["values.base.yaml", "values.production.yaml"],
    valuesContent: """
        global:
          environment: production
        """,
    setValues: new Dictionary<string, string> { ["replicaCount"] = "3" },
    setFileValues: new Dictionary<string, string> { ["license.text"] = license },
    setStringValues: new Dictionary<string, string> { ["image.tag"] = "001" },
    setJsonValues: new Dictionary<string, string>
    {
        ["service.ports"] = """[{"name":"http","port":80}]"""
    },
    cancellationToken: cancellationToken);
```

## Choose the right override form

| Input | Use it when | Avoid it when |
| --- | --- | --- |
| `SetValues` | You have simple scalar input such as `replicaCount=3`. | The value's type or leading zeroes matter. |
| `SetStringValues` | A tag, ID, or code must remain text. | You intend the chart to receive a boolean or number. |
| `SetJsonValues` | The caller owns a list or object and can validate JSON. | A human is editing YAML; use a values file instead. |
| `SetFileValues` | The value is the contents of a certificate, license, or other file. | You only have a path. Read the file first. |

## Keep input handling safe

Treat values as untrusted configuration when they come from a user or tenant. Limit inline YAML size, validate allowed override paths, and retain the values-file names and explicit overrides alongside any rendered artifact. Secrets may appear in values and rendered YAML; do not put either in general-purpose logs.

To render conditionals for a real cluster version, see [Render for a target cluster](template-rendering.md). To send the result to a cluster, use [Install and upgrade releases](release-workflows.md).
