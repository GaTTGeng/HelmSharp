# ADR: Discover Helm client capabilities before calling them

**Design for [#224](https://github.com/GaTTGeng/HelmSharp/issues/224), not a list of shipped APIs.** All 16 [capability interfaces](../packages/action.md#request-only-the-operations-you-use) are implemented on the development branch, not in `2.1.0`. The contracts below describe which operations an application can request from a client. They do not describe the Kubernetes APIs visible to a chart through `.Capabilities`.

## Decision

Add independent interfaces to the **`HelmSharp.Action` package and namespace**, alongside the façade, its requests and `CommandResult`. The built-in `HelmClient` implements each contract directly as it is introduced. A renderer or a test double can implement just one. No narrow interface inherits `IHelmClient` or another capability, and `IHelmClient` does not inherit them. Lower-level packages need no reference back to Action.

A capability promises **every** operation in its row. All members of these contracts are abstract, with the same signatures as today, including parameter names, nullability, defaults, cancellation and the asynchronous stream. Do not add throwing defaults. Adding an operation to a published interface could break implementers; use a separate opt-in contract for new optional behavior.

## One owner per signature

Numbers are one-based lines in the [frozen signature baseline](https://github.com/GaTTGeng/HelmSharp/blob/7d0a3dd2bd871d2ac7c31a5f6928e135c69a6c4b/tests/HelmSharp.ApiIndex.Tests/Snapshots/IHelmClient.signatures.txt). Each number corresponds to one member in the same order. Parentheses identify overloads by **first parameter type**, not the entire parameter list.

### Rendering and releases · [#299](https://github.com/GaTTGeng/HelmSharp/issues/299)

| Owner | Lines | Members |
| --- | --- | --- |
| `IHelmRenderer` | 44, 45 | `TemplateAsync`, `TemplateWithNotesAsync` |
| `IHelmReleaseDiff` | 8 | `DiffAsync` |
| `IHelmReleaseReader` | 18, 42, 16, 14, 12, 13, 11, 10 | `ListReleasesAsync`, `StatusAsync`, `HistoryAsync`, `GetValuesAsync`, `GetManifestAsync`, `GetNotesAsync`, `GetHooksAsync`, `GetAllAsync` |
| `IHelmReleaseClient` | 49, 50, 48, 47, 33, 46 | `UpgradeInstallAsync`, `UpgradeInstallStreamAsync`, `UninstallAsync(string)`, `UninstallAsync(HelmUninstallRequest)`, `RollbackAsync(string)`, `TestAsync` |
| `IHelmRevisionStatusReader` | 43 | `StatusRevisionAsync` |
| `IHelmRevisionValuesReader` | 15 | `GetValuesRevisionAsync` |
| `IHelmRollbackRequestClient` | 32 | `RollbackAsync(HelmRollbackRequest)` |

`DiffAsync` reads release history from the cluster. It does not belong on a render-only dependency, even if it shares an internal template operation. Release tests can execute hooks and write evidence, so they belong with mutations, not inspection. The last three rows are independent because a legacy provider may support any subset.

### Charts and dependencies · [#300](https://github.com/GaTTGeng/HelmSharp/issues/300)

| Owner | Lines | Members |
| --- | --- | --- |
| `IHelmChartClient` | 17, 39, 37, 41, 40, 38, 36 | `LintAsync`, `ShowManifestAsync`, `ShowChartAsync`, `ShowValuesAsync`, `ShowReadmeAsync`, `ShowCrdsAsync`, `ShowAllAsync` |
| `IHelmChartCreator` | 1 | `CreateAsync` |
| `IHelmChartDistributionClient` | 19, 20, 21, 22 | `PackageAsync(HelmPackageRequest)`, `PackageAsync(string)`, `PullAsync(HelmPullRequest)`, `PullAsync(string)` |
| `IHelmChartPublisher` | 23 | `PushAsync` |
| `IHelmDependencyClient` | 2, 3, 4, 5, 6, 7 | `DependencyBuildAsync(HelmDependencyBuildRequest)`, `DependencyBuildAsync(string)`, `DependencyListAsync(HelmDependencyListRequest)`, `DependencyListAsync(string)`, `DependencyUpdateAsync(HelmDependencyUpdateRequest)`, `DependencyUpdateAsync(string)` |

`ShowManifestAsync` inspects a chart. `GetManifestAsync` retrieves a stored release. Packaging may update dependencies internally without requiring its caller to implement or resolve a second interface. For a known legacy provider, [bind only the supported rows with `HelmChartAdapters`](../packages/action.md#charts-and-dependencies).

### Repositories, registries, metadata and search · [#301](https://github.com/GaTTGeng/HelmSharp/issues/301)

| Owner | Lines | Members |
| --- | --- | --- |
| `IHelmRepositoryClient` | 26, 30, 29, 27, 28, 31, 35 | `RepoAddAsync`, `RepoRemoveAsync`, `RepoListAsync`, `RepoIndexAsync(HelmRepoIndexRequest)`, `RepoIndexAsync(string)`, `RepoUpdateAsync`, `SearchRepoAsync` |
| `IHelmRegistryClient` | 24, 25 | `RegistryLoginAsync`, `RegistryLogoutAsync` |
| `IHelmMetadataClient` | 51, 9 | `VersionAsync`, `EnvAsync` |
| `IHelmHubSearch` | 34 | `SearchHubAsync` |

Repository search uses repository data; Hub search uses a separate remote service. For a known legacy provider, [bind these capabilities independently with `HelmServiceAdapters`](../packages/action.md#repositories-registries-and-search). Registry login manages credentials. Neither login nor repository access implies OCI transfer support. Only advertise publication when the implementation can perform an OCI push, not when it has a stub. A supported operation can still fail because of credentials, authorization, connectivity or invalid inputs. Discovery does not test those conditions.

## Discovery and legacy adapters

- **Required:** depend on the specific interface. Reject a missing binding when composing the application, before starting work.
- **Optional:** test the actual object for the interface (for example, `client is IHelmRevisionStatusReader reader`) and call through that typed reference only on success. Otherwise disable the feature or report it unavailable. An independently registered adapter must be checked as its own binding; registering it does not change the wrapped object's type.
- **Legacy only:** an `IHelmClient` reference alone proves none of the new contracts. Keep existing callers working. Of 51 members, 48 are abstract and lines 15, 32 and 43 have defaults returning tasks faulted with `NotSupportedException`. Leave those defaults untouched. Never probe by invocation, inspect method names, or catch an exception to discover support.

An unmodified provider can opt in through an explicit, non-owning Action adapter per supported row. Bind only known implementations of **all** its members. For the three defaulted operations require an explicit implementation or supplied typed delegate, never an automatic forwarder over an arbitrary `IHelmClient`. For example, a provider supporting revision status alone can expose that adapter without promising revision values or rollback options. Do not substitute the latest revision, discard request fields or retry a mutation through another overload.

Forward the selected overload once. Preserve the original result, errors, cancellation and lazy stream, including early disposal. Keep `HelmClient(IHelmOptionsProvider)`, static `GenerateReleaseName` and four-argument `RepoIndexAsync` on the class only. No removal, deprecation or typed-result migration is part of this decision; preserve callers inherited from 1.x under the [2.x compatibility policy](../versioning.md).

## Composition and verification

[DI registration](../packages/action.md#migrate-to-scoped-client-registration) creates or reuses **one scoped** built-in `HelmClient` and aliases `IHelmClient` and each supported contract to that same instance. Do not instantiate a client per registration. For custom clients, preserve the host's binding and lifetime; expose only explicitly selected contracts or adapters, never a second built-in client to fill gaps. Do not capture a scoped options provider in a singleton. Keep service lookup at the composition root.

Aliases and adapters borrow the client; disposal stays with its owner. Keep the provider's existing lifetime and read options at the same points in each operation. Sessions, cancellation sources, buffers and enumerators remain per call and are released at their existing boundaries. The [internal extraction decision for #28](./helm-client-boundaries.md) and [class member map](./helm-client-members.md) govern that work separately. The contracts can ship before extraction and must not expose internal services.

To audit the map, pair each row's numbers and names in order. The three sections must cover **20 + 19 + 12 = 51** distinct lines exactly once. Compare each name and overload to the linked snapshot, then compare the full set with `IHelmClient` on .NET 8, 9 and 10. `HelmClientCompatibilityTests` guards old signatures, not additions: assign an owner to every new signature too.

Implementation PRs should compile narrow consumers and an unchanged legacy provider, test positive and negative discovery without executing operations, and compare direct and adapted dispatch. Include a provider implementing only one defaulted operation. Verify reference identity within a scope, isolation across scopes, and no fallback client for unsupported bindings. Check source and binary compatibility before shipping.
