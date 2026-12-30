# Render for a target cluster

Charts often branch on `.Capabilities.KubeVersion` or `.Capabilities.APIVersions`. A preview should describe the target cluster, not whichever machine happens to run the preview service.

## Supply capabilities explicitly

```csharp
var renderer = new HelmTemplateRenderer(
    chart,
    releaseName: "preview",
    releaseNamespace: "platform",
    values: values,
    kubeVersion: "1.30.0",
    apiVersions:
    [
        "monitoring.coreos.com/v1",
        "policy/v1"
    ],
    isUpgrade: false);

var manifests = renderer.Render();
var notes = renderer.RenderNotes();
```

## Offline capabilities

**Decision:** Keep HelmSharp's offline target-version behavior for existing callers. It is an extension, not an exact copy of client-side `helm template`. Rendering does not query a cluster. Set `isUpgrade` independently to switch from `.Release.IsInstall` to `.Release.IsUpgrade`.

`CapabilitiesContractTests` uses the `capabilities` fixture chart to check `.Capabilities.KubeVersion` (Version, Major, Minor) and `.Capabilities.APIVersions.Has`. The same reported Kubernetes version can produce different API sets:

| Input | HelmSharp version fields | HelmSharp has `batch/v1beta1` | Helm CLI v4.2.2 version fields | Helm has `batch/v1beta1` |
| --- | --- | --- | --- | --- |
| No version | `v1.29.0`, `1`, `29` | Yes | `v1.36.0`, `1`, `36` | Yes |
| Explicit `1.29.0` | `v1.29.0`, `1`, `29` | No | `v1.29.0`, `1`, `29` | Yes |
| Explicit `1.25.0` | `v1.25.0`, `1`, `25` | No | `v1.25.0`, `1`, `25` | Yes |

- **No target:** When `kubeVersion` is null, empty or whitespace, HelmSharp keeps the full static catalog for backward compatibility. Helm's [default capabilities](https://github.com/helm/helm/blob/v4.2.2/pkg/chart/common/capabilities.go#L130-L180) instead derive from the CLI build's client-go version and registered API groups.
- **Explicit target:** HelmSharp excludes catalog entries whose removal minor is at or below the requested Kubernetes minor. This does not account for introduction dates, disabled APIs or installed CRDs. Helm's [client-side override](https://github.com/helm/helm/blob/v4.2.2/pkg/action/install.go#L328-L336) changes the reported version without pruning that set.
- **Custom APIs:** `apiVersions` adds exact, case-sensitive strings after filtering. It can restore a removed entry. It cannot replace the defaults. Adding `example.test/v1` does not imply `example.test/v1/Widget`. HelmSharp keeps the first occurrence of each string; repeated Helm `--api-versions` arguments remain visible when iterating.

Matching Helm's exact offline defaults or [cluster discovery](https://github.com/helm/helm/blob/v4.2.2/pkg/action/action.go#L532-L565) would require a new explicit opt-in, not a change to existing defaults. Neither mode is available today. A discovery mode should use a cluster snapshot rather than silently combining it with static defaults.

**Catalog maintenance:** When updating `HelmTemplateRenderer.ApiVersionCatalog`, check removal minors against the [Kubernetes deprecation guide](https://kubernetes.io/docs/reference/using-api/deprecation-guide/). Test both sides of each cutoff, unfiltered defaults and explicit additions. Recheck the fixture against the pinned Helm CLI when the baseline changes. Record any change to existing chart output under the [versioning policy](../versioning.md).

## What the renderer gives a template

| Template object | Comes from |
| --- | --- |
| `.Values` | The dictionary returned by `HelmValues.BuildAsync`. |
| `.Chart` | `Chart.yaml` metadata and chart dependencies. |
| `.Release` | The release name, namespace, revision, service, and install/upgrade state passed to the renderer. |
| `.Capabilities` | The Kubernetes version and known API versions. |
| `.Files` | Files bundled in the chart, excluding templates. |
| `.Template` | The current template name and base path. |

Named templates, `include`, `tpl`, `required`, `.Files`, and the implemented Helm/Sprig functions are evaluated in-process. The [function matrix](../template-function-compatibility.md) is the authority for individual helpers; do not assume a helper is present because another Helm environment has it.

## Keep manifests and notes separate

`NOTES.txt` is information for a person after a release. It is intentionally returned by `RenderNotes()` instead of being mixed into Kubernetes YAML. Store or display it beside a preview, but never pass it to a manifest applier.

For high-level template operations, `HelmTemplateRequest` provides `KubeVersion`, `ApiVersions`, and `IsUpgrade` at the client boundary. Static CRDs from the chart and enabled dependencies are included only with `IncludeCRDs = true`. By default, `TemplateAsync` does not show notes. Set `ShowNotes = true` for human-readable command output: nonempty root chart notes appear once after the post-rendered manifest, or after the confirmation when exporting to a directory. Notes are never sent to the post-renderer or written into exported YAML. For machine-readable output use `TemplateResultAsync` (manifest only) or `TemplateWithNotesResultAsync` (manifest and notes in separate fields); neither needs the display flag. See [Install and upgrade releases](release-workflows.md) for the mutation path.
