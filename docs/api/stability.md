# Published 2.x API stability

**All public types and members in the nine packages below are stable in the versions that shipped them.** No API in [2.0.0](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.0.0), [2.0.1](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.0.1) or [2.1.0](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.1.0) was marked experimental with the explicit opt-in required by the [versioning policy](../versioning.md#stable-and-experimental-apis). This includes public implementation helpers as well as contracts used by third-party implementers. Internal and private details are outside the public contract.

## Package inventory

Versions 2.0.0 and 2.0.1 each expose 69 public types, including six interfaces. Version 2.1.0 exposes 85, including eight interfaces. The table counts types once per release, not once per target framework. All public members are covered, not just the examples. Equal type counts do not imply identical signatures or behavior.

| Package and namespace (2.1.0 index) | Status | 2.0.0 and 2.0.1 each | 2.1.0 | All public interfaces and selected types |
| --- | --- | ---: | ---: | --- |
| [`HelmSharp.Action`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/api/generated/action.md) | Stable | 23 | 23 | `IHelmClient`, `IHelmOptionsProvider`; `HelmClient`, `CommandResult`, `HelmProvenance` and `KubeVersionValidator` |
| [`HelmSharp.Chart`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/api/generated/chart.md) | Stable | 9 | 9 | `HelmChart`, `HelmChartLoader`, `HelmValues`, `HelmYaml` and archive limits |
| [`HelmSharp.Engine`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/api/generated/engine.md) | Stable | 15 | 15 | `HelmTemplateRenderer`, `TemplateParser`, `TemplateTokenizer` and public syntax tree nodes |
| [`HelmSharp.Kube`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/api/generated/kube.md) | Stable | 3 | 3 | `KubernetesManifestApplier`, `KubernetesResourceWaiter`, `ManifestIdentity` |
| [`HelmSharp.PostRenderer`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/api/generated/postrenderer.md) | Stable | 1 | 1 | `IPostRenderer` |
| [`HelmSharp.Registry`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/api/generated/registry.md) | Stable | 1 | 17 | `IOciRegistryClient`; 2.1.0 adds `IRegistryCredentialProvider`, `IRegistryCredentialStore`, `OciRegistryClient` and transport types |
| [`HelmSharp.Release`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/api/generated/release.md) | Stable | 4 | 4 | `HelmReleaseRecord`, `HelmReleaseHookRecord`, `HelmReleaseStore` and `HelmReleaseStoreException` |
| [`HelmSharp.Repo`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/api/generated/repo.md) | Stable | 11 | 11 | `HelmChartRepository`, `HelmRepoIndexer`, `HelmRepoIndex` and `HelmPullRequest` |
| [`HelmSharp.Storage`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/api/generated/storage.md) | Stable | 2 | 2 | `IHelmReleaseStore`, `IHelmReleasePurgeStore` |

## How to check a specific API

The release notes above link to each NuGet package. For each package, the public type and interface lists match across `net8.0`, `net9.0` and `net10.0` and agree with the index at the release commit. The assemblies contain no `ExperimentalAttribute` or `RequiresPreviewFeaturesAttribute`. The package links in the table open the 2.1.0 declarations. For earlier versions see the [2.0.0 index](https://github.com/GaTTGeng/HelmSharp/tree/1db9aca1921ebacf8f518c6516fb325d02f43024/docs/api/generated) or [2.0.1 index](https://github.com/GaTTGeng/HelmSharp/tree/b22d90e375d17009254d08f8a09a0d68af7e9782/docs/api/generated). Those older indexes list names rather than full signatures. For exact members, use the matching package: source links inside generated pages may follow `master`.

**Registry:** The [older installation guide](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/guide/installation.md#L48) called the OCI client experimental. Neither the API documentation nor the release notes defined an experimental API with an explicit opt-in. The 2.1.0 option to allow plaintext credential fallback controls runtime behavior, not API stability. The Registry contracts are stable; this does not promise complete [Helm compatibility](../helm-compatibility.md).

## 2.2.0 additions

The 2.2.0 packages expose **159 public types, including 24 interfaces**, on each of the same three targets. All additions follow the stable default; none requires an experimental opt-in. Compared with 2.1.0:

- [Action](generated/action.md) grows from 23 to 96 public types, including the 16 new [capability interfaces](../packages/action.md#request-only-the-operations-you-use) and result types such as `HelmOperationResult<T>`. The existing `IHelmClient` contract is unchanged.
- [Chart](generated/chart.md) grows from 9 to 10 with `HelmValuesOptions`. The new `HelmValues.BuildAsync` overload keeps both earlier overloads available.
- Public type counts in the other seven packages are unchanged.

These counts come from the 2.2.0 build assemblies, not the moving branch index. See [plugin source requirements](../packages/action.md#trusted-plugin-sources) for the installation changes under the [security exception](../versioning.md#security-fixes).
