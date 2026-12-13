# HelmSharp.Engine

`HelmSharp.Engine` evaluates Helm-style templates in managed code. It is the package for applications that need manifest text but do not need a Kubernetes lifecycle client.

```powershell
dotnet add package HelmSharp.Engine --version 2.1.0
```

Install `HelmSharp.Chart` with it. The usual entry point is `HelmTemplateRenderer`: give it a loaded chart, a merged values dictionary, release identity, and optional Kubernetes capabilities, then call `Render()` or `RenderNotes()`.

| Type | Use |
| --- | --- |
| `HelmTemplateRenderer` | Evaluate templates and return manifests or notes. |
| `TemplateParseException` | Diagnose malformed template input. |

`TemplateContext`, `ApiVersionSet`, and the `Functions` and `Utilities` namespaces are internal renderer implementation details. They are not supported public APIs and do not appear in the generated reference. Use the renderer, and check the [template-function matrix](../template-function-compatibility.md) before a chart depends on a helper.

[Render for a target cluster](../guide/template-rendering.md) covers release and capabilities context. For member lookup, see the [generated Engine API](../api/generated/engine.md).

## Manifest rendering traces (unreleased)

Subscribe to the `HelmSharp.Engine` activity source with a .NET `ActivityListener`, or include that source name in your OpenTelemetry tracing configuration. The engine does not install a listener or exporter.

Each sampled `HelmTemplateRenderer.Render()` call produces one internal span named `helmsharp.template.render` for the whole chart, including subcharts. It follows the current trace. Construction, `RenderNotes()` and cluster operations are outside this span.

When the listener requests all data, the engine sets only the status (`Ok` or `Error`), without a description, tags or events. It does not attach chart or release identifiers, namespaces, paths, values, manifests or exception details. Render failures still reach the caller unchanged. With no subscriber, no span is created.
