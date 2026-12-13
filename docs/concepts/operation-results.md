# ADR: Return operation data separately from command output

[简体中文](../zh/concepts/operation-results.md) · [Current Action API](../api/generated/action.md) · [Compatibility policy](../versioning.md)

**Implementation status:** `HelmSharp.Action` now defines the common result, diagnostics and evidence types from [#293](https://github.com/GaTTGeng/HelmSharp/issues/293). The development branch implements [typed release inspection](../packages/action.md#typed-release-inspection), [typed rendering and chart inspection](../packages/action.md#typed-rendering), [typed release tests](../packages/action.md#typed-release-tests), [typed chart distribution](../packages/action.md#typed-distribution), [typed installation and upgrade](../packages/action.md#typed-deployment) and [typed rollback and uninstall](../packages/action.md#typed-lifecycle). Four [read-only repository queries](../packages/action.md#typed-repository-queries) are also available. Other operation-specific methods are proposals unless marked as implemented. `IHelmClient` and `CommandResult` have not changed.

A CLI needs printable text. A deployment service needs to know which revision was written and whether it is safe to retry. An exit code cannot answer both questions.

## Decision

Produce domain data and execution evidence once. Project them into a typed result for applications or format them for the existing command surface. Do not parse stdout, stderr or progress, replay a command to obtain metadata, or persist an operation result as a release record. Keep the [existing execution boundaries](./helm-client-boundaries.md), including when the stream starts, fails and disposes its resources.

`HelmOperationResult<T>` captures the outcome:

- `Succeeded` is true only for completed work with a non-null `Value` and no error diagnostics. An empty collection is a value. A warning does not turn success into failure.
- On failure, `Value` is absent and at least one diagnostic is an error. Optional `Evidence` records confirmed facts, not a usable success value: attempted versus saved revision, per-item outcomes, confirmed effects and recovery. Keep attempted, acknowledged and recovered effects distinct. Unknown fields stay absent. For example, a failed test run still identifies which hooks passed.
- `Diagnostics` is an ordered, never-null list of `HelmDiagnostic` entries. `ClusterMutation` describes the cluster writes of this invocation, independently of success. No failure result represents caller cancellation.

## Constructing a result

This example constructs a successful result with a warning. It does not execute an operation.

```csharp
using HelmSharp.Action;

var warning = new HelmDiagnostic(
    nameof(IHelmClient.DependencyListAsync), "dependency.none", HelmOperationPhase.Load);
var result = new HelmOperationResult<IReadOnlyList<string>>(
    true, Array.Empty<string>(), new[] { warning }, HelmClusterMutation.None);
```

`T` is a reference type. Supply an immutable snapshot: the constructor copies the diagnostics and `HelmOperationEvidence` copies the ordered steps, but the domain payload is not cloned. Serialize the full result only for callers authorized to see `Value`. For operational reporting, select `Diagnostics` and `Evidence` separately. A failed result has no value and includes an error. It can still have confirmed writes, for example when a test fails but its execution record is saved.

Use the exact `IHelmClient` method name and a catalog code. Severity, category and message come from the code, not from caller-supplied text. The current catalog is:

- `Info`: `operation.completed`
- `Warning`: `dependency.none`, `dependency.attention`, `lint.no_templates`, `lint.empty_manifest`, `lint.unclosed_expression`, `repository.refresh_failed`, `repository.omitted`, `repository.cache_skipped`, `release.values_reconstructed`, `test.logs_unavailable`, `kube.crd_skipped`
- `Error`: `validation.invalid_option`, `validation.unsupported`, `dependency.invalid_lock`, `dependency.failed`, `release.not_found`, `release.revision_missing`, `release.pending`, `release.revision_conflict`, `chart.invalid`, `render.failed`, `kube.forbidden`, `kube.failed`, `kube.unconfirmed`, `storage.read`, `storage.save`, `registry.unavailable`, `repository.unconfigured`, `repository.invalid`, `repository.cache_unavailable`, `hub.denied`, `hub.unavailable`, `hub.invalid_response`, `test.failed`, `operation.io`, `operation.timeout`

Optional context is limited to phase, positive revision, HTTP status (100–599) and these request field **names**: `Chart`, `ChartPath`, `ChartReference`, `Remote`, `Keyword`, `RepoUrl`, `SkipSchemaValidation`, `ReleaseName`, `Namespace`, `Selector`, `OutputDir`, `ServerSideApply`, `Revision`, `MaxHistory`, `TimeoutSeconds`, `DeletionPropagation`, `Wait`, `WaitForJobs`, `Atomic`, `DryRun`, `ReuseValues`, `ResetValues`. Deployments can also identify these option names, never their values: `DryRunRevision`, `Force`, `Devel`, `GenerateName`, `NameTemplate`, `TakeOwnership`, `RollbackOnFailure`, `RenderSubchartNotes`, `HideSecret`, `CaFile`, `CertFile`, `KeyFile`, `InsecureSkipTlsVerify`, `Username`, `Password`, `PassCredentials`, `PlainHttp`, `Keyring`, `Verify`, `DisableOpenApiValidation`, `EnableDns`, `DependencyUpdate`. Omit other context. Unknown identifiers are rejected without echoing them. A step can carry an outcome and a zero-based item index, not a hook name or log. With `System.Text.Json`, deserialization rechecks constructor invariants and reconstructs display text from the code.

## Operation map

One row per [baseline signature](https://github.com/GaTTGeng/HelmSharp/blob/b86fd39f01bb8e44cdfada64cd9e091e1a34c20a/tests/HelmSharp.ApiIndex.Tests/Snapshots/IHelmClient.signatures.txt), numbered by line and checked against [the interface](https://github.com/GaTTGeng/HelmSharp/blob/b86fd39f01bb8e44cdfada64cd9e091e1a34c20a/src/HelmSharp.Action/IHelmClient.cs). Parentheses distinguish overloads by first parameter type. `C` means `Task<CommandResult>` (50); `S` means `IAsyncEnumerable<string>` (1). Class-only helpers are excluded. [Capability discovery](./helm-client-capabilities.md) is a separate decision.

Today, `CommandResult.Succeeded` means `ExitCode == 0`. Neither `StandardOutput` nor `StandardError` proves whether a cluster write occurred. The stream can fail after emitting progress.

The implemented and proposed columns name the payload `T`, not a new interface. `[]` means an ordered read-only collection. Adapter rows deliberately keep their present result only. The names describe data, not permission to expose it over HTTP.

### Release inspection

| # | Member | Now | Implemented payload | Meaning |
| ---: | --- | --- | --- | --- |
| 18 | `ListReleasesAsync` | C | `HelmReleaseSummary[]` | Ordered matches after selector and limit. Empty is success. |
| 42 | `StatusAsync` | C | `HelmReleaseStatus` | Latest stored identity, chart, status, timestamps and notes. |
| 43 | `StatusRevisionAsync` | C | `HelmReleaseStatus` | Same projection at the selected revision. |
| 16 | `HistoryAsync` | C | `HelmRevisionSummary[]` | Ordered stored revisions, including failed attempts. |
| 14 | `GetValuesAsync` | C | `HelmReleaseValues` | Latest user or computed YAML and which form was returned. |
| 15 | `GetValuesRevisionAsync` | C | `HelmReleaseValues` | Same projection at the selected revision. |
| 12 | `GetManifestAsync` | C | `HelmStoredManifest` | Release identity, revision and stored YAML; do not render again. |
| 13 | `GetNotesAsync` | C | `HelmStoredNotes` | Revision and optional rendered text, not a placeholder sentence. |
| 11 | `GetHooksAsync` | C | `HelmReleaseHooks` | Revision and ordered hooks with events, weight, policies and last run. |
| 10 | `GetAllAsync` | C | `HelmReleaseSnapshot` | Metadata, manifest and user values from one revision. |

`HelmReleaseInspection` implements these ten rows with eight `*ResultAsync` methods. Status and values use a single method each: revision zero names the ordinary operation in diagnostics, while a nonzero revision names `StatusRevisionAsync` or `GetValuesRevisionAsync`. For the other six, insert `Result` before `Async`. Each call reads at most one list or history. `ClusterMutation` is always `None`.

### Release lifecycle and tests

| # | Member | Now | Typed payload | Meaning |
| ---: | --- | --- | --- | --- |
| 49 | `UpgradeInstallAsync` | C | `HelmDeployment` | Install or upgrade, preview flag, attempted and persisted revision, recovery evidence. |
| 50 | `UpgradeInstallStreamAsync` | S | Stream adapter | Keep progress, dry-run output and completion text. Choose the typed operation instead of replaying the stream. |
| 32 | `RollbackAsync(HelmRollbackRequest)` | C | `HelmRollback` | Target, newly reserved revision if any, final persistence and recovery. |
| 33 | `RollbackAsync(string)` | C | `HelmRollback` | Same outcome using the short form’s defaults. |
| 47 | `UninstallAsync(HelmUninstallRequest)` | C | `HelmRemoval` | Deleted and retained resources, purge or retained history, tombstone revision if saved. |
| 48 | `UninstallAsync(string)` | C | `HelmRemoval` | Same outcome using the short form’s defaults. |
| 46 | `TestAsync` | C | `HelmTestRun` | Per-hook pass, failure, timeout or not run; record evidence persistence separately. No raw logs. |

Rows 32–33 and 47–48 share two [request-based methods](../packages/action.md#typed-lifecycle) on `HelmClient`. `RollbackResultAsync` reports the selected target separately from the new revision. `UninstallResultAsync` distinguishes a tombstone save from a history purge. Cleanup counts describe acknowledgements, not proof of final absence.

Row 46 is implemented on the development branch. [Release tests](../packages/action.md#typed-release-tests) return `HelmTestRun` on success. The structured execution log in `Evidence.Steps` identifies each test by index even when the run fails. A final `Save` step reports hook metadata persistence, not whether the tests passed.

### Rendering and chart inspection

On the development branch, `HelmRenderOperations` implements the first ten rows. Insert `Result` before `Async` in the command name. See the [rendering migration example](../packages/action.md#typed-rendering) for file export and diagnostic handling.

| # | Member | Command | Typed payload | Meaning |
| ---: | --- | --- | --- | --- |
| 44 | `TemplateAsync` | C | `HelmRender` | Manifest YAML, without progress messages. |
| 45 | `TemplateWithNotesAsync` | C | `HelmRenderWithNotes` | Manifest and optional notes in separate fields. |
| 8 | `DiffAsync` | C | `HelmManifestComparison` | Latest deployed manifest if present and proposed manifest; reads cluster history. |
| 17 | `LintAsync` | C | `HelmLintReport` | Chart identity and check counts. Findings are diagnostics; errors fail lint. |
| 39 | `ShowManifestAsync` | C | `HelmChartManifest` | Rendered chart YAML, not a stored release. |
| 37 | `ShowChartAsync` | C | `HelmChartMetadata` | Chart name, version, application version and metadata. |
| 41 | `ShowValuesAsync` | C | `HelmChartDefaults` | Chart defaults as YAML, not release overrides. |
| 40 | `ShowReadmeAsync` | C | `HelmChartReadme` | Optional README content, not a fallback message. |
| 38 | `ShowCrdsAsync` | C | `HelmChartCrds` | Ordered CRD documents, possibly empty. |
| 36 | `ShowAllAsync` | C | `HelmChartContents` | Metadata, defaults, templates by path, CRDs and optional notes. |
| 1 | `CreateAsync` | C | Command adapter | Keep the scaffold creation confirmation; this decision adds no authoring API. |

### Distribution and dependencies

On the development branch, [`HelmDistributionOperations`](../packages/action.md#typed-distribution) implements all eleven rows. Replace the command suffix `Async` with `ResultAsync`.

| # | Member | Command | Typed payload | Meaning |
| ---: | --- | --- | --- | --- |
| 19 | `PackageAsync(HelmPackageRequest)` | C | `HelmChartPackage` | Archive path and packaged chart identity. |
| 20 | `PackageAsync(string)` | C | `HelmChartPackage` | Same archive outcome with scalar options. |
| 21 | `PullAsync(HelmPullRequest)` | C | `HelmChartDownload` | Local output path and resolved chart reference when known. |
| 22 | `PullAsync(string)` | C | `HelmChartDownload` | Same download outcome with scalar options. |
| 23 | `PushAsync` | C | `OciChartPushResult` | OCI reference, manifest digest and resolved reference. |
| 2 | `DependencyBuildAsync(HelmDependencyBuildRequest)` | C | `HelmDependencyBuild` | Locked dependencies, staged archive outcomes and commit status. |
| 3 | `DependencyBuildAsync(string)` | C | `HelmDependencyBuild` | Same build outcome for a chart path. |
| 4 | `DependencyListAsync(HelmDependencyListRequest)` | C | `IReadOnlyList<HelmDependencyStatus>` | Name, version, repository identity and observed status. |
| 5 | `DependencyListAsync(string)` | C | `IReadOnlyList<HelmDependencyStatus>` | Same list for a chart path. |
| 6 | `DependencyUpdateAsync(HelmDependencyUpdateRequest)` | C | `HelmDependencyUpdate` | Resolved versions, lock write and archive outcomes. |
| 7 | `DependencyUpdateAsync(string)` | C | `HelmDependencyUpdate` | Same update outcome for a chart path. |

### Repositories, search and metadata

[`HelmRepositoryQueries`](../packages/action.md#typed-repository-queries) implements rows 29, 35 (cached indexes only), 34 and 51 on the development branch. The other rows are outside this read-only subset.

| # | Member | Command | Typed or proposed payload | Meaning |
| ---: | --- | --- | --- | --- |
| 26 | `RepoAddAsync` | C | `RepositoryChange` | Repository name and add outcome, without credentials. |
| 30 | `RepoRemoveAsync` | C | `RepositoryChange` | Repository name and removal outcome. |
| 29 | `RepoListAsync` | C | `IReadOnlyList<HelmRepositorySummary>` | Configured names and sanitized endpoints. |
| 27 | `RepoIndexAsync(HelmRepoIndexRequest)` | C | `RepositoryIndex` | Written index path and whether a merge was requested. |
| 28 | `RepoIndexAsync(string)` | C | `RepositoryIndex` | Same index output for a directory and optional URL. |
| 31 | `RepoUpdateAsync` | C | `RepositoryRefresh` | Per-repository outcomes and counts, not just a batch exit code. |
| 35 | `SearchRepoAsync` | C | `IReadOnlyList<HelmRepositoryMatch>` | Repository and matching chart identities with versions. |
| 34 | `SearchHubAsync` | C | `IReadOnlyList<HelmHubMatch>` | Package summaries from the service response, not CLI JSON. |
| 24 | `RegistryLoginAsync` | C | `CredentialChange` | Normalized host and storage outcome; no credential material. |
| 25 | `RegistryLogoutAsync` | C | `CredentialChange` | Normalized host and removal outcome, including an absent entry. |
| 51 | `VersionAsync` | C | `HelmProductVersion` | HelmSharp product version, not a Helm CLI version. |
| 9 | `EnvAsync` | C | Command adapter | Environment display only; do not copy paths into diagnostics. |

For inspection, revision zero means the highest stored revision, not necessarily a deployed release. Rollback zero selects the previous non-uninstalled revision. Missing requested releases or revisions are errors; missing notes or an empty hook list are not. Computed values may be reconstructed for older records. Keep release name, namespace and resolved revision together in release projections.

## Diagnostics and exceptions

Use `Info`, `Warning` or `Error`, a stable machine code, a category, a safe message and an operation name. Allow only validated phase, field identifier, revision or HTTP status as context. Never copy arbitrary input, exception text, response bodies, credentials, URLs with query strings, manifests, values or hook logs into diagnostic fields. Omit unsafe context rather than masking selected substrings. Domain content may itself be sensitive; authorize it separately. Test serialized diagnostics and nested evidence with sentinel secrets.

| Condition at the typed boundary | Contract |
| --- | --- |
| No dependencies to list | Success, empty collection, `Warning / dependency.none`. |
| Invalid option combination or unsupported request flag | `Validation` error with the field identifier before writes. Null required objects and programmer misuse still throw argument exceptions. |
| Missing revision, pending operation, invalid chart, render failure | Distinct codes, for example `release.revision_missing`, `release.pending`, `release.revision_conflict`, `chart.invalid` and `render.failed`. Do not classify by matching exception text. |
| Expected Kubernetes, storage, registry or I/O failure | Report the failing phase and category, e.g. `kube.forbidden`, `storage.save` or `registry.unavailable`. A status code alone is not a retry decision. |
| Completed repository refresh with failed items | Return item outcomes and warnings for the failed repositories; successful batch completion does not mean every repository refreshed. A batch-level failure returns an error. |
| Operation-owned deadline expired | `Timeout` error when the deadline is the known cause. Preserve effects already observed. |
| Caller cancellation | Throw `OperationCanceledException`, including during enumeration. Caller cancellation takes precedence over a simultaneous deadline. Never turn it into success, a warning or an ordinary timeout. |
| Unexpected fault or unclassified cancellation | Propagate the exception; do not blanket-catch or expose it as a public diagnostic. Lower-level library exception contracts remain unchanged. |

These rules apply to **new typed operations**. Preserve each existing member’s signatures, defaults, output, stream chunks and exception behavior. For example, the existing Hub search catches exceptions in its HTTP block, whereas release tests distinguish caller cancellation from timeout. Neither behavior is evidence that every legacy method follows the new taxonomy.

## Cluster mutation is a separate axis

Count Kubernetes writes, including namespace and CRD creation, hooks and tests, release storage, cleanup and recovery. Reads, local files, credential storage and OCI publication do not count. A `None` cluster outcome therefore does **not** make a package write or registry push safe to repeat.

| State | Required evidence | Example |
| --- | --- | --- |
| `None` | No cluster write was dispatched. | A successful dry run, or a pending-revision conflict detected on read. |
| `Succeeded` | The requested cluster changes and required persistence are confirmed. | A live upgrade applied its resources, completed the requested waits and saved the new revision. |
| `Failed` | A write was attempted but definitively rejected; no earlier write took effect. | The first write was denied by authorization. |
| `Partial` | Some writes are confirmed, the workflow failed, and the relevant effects are known. | Apply succeeded but a later write was rejected; record any confirmed atomic restoration separately. |
| `Unknown` | A material write outcome is unresolved, even if other writes are known. | The connection dropped after dispatching a release save, before its acknowledgement. |

Uncertainty takes precedence over `Partial`. Retain confirmed effects even then. Record recovery separately as not attempted, succeeded, failed or unknown. A successful compensation does not erase a failed attempt or prove that nothing was written. A failed test can leave hook evidence. A canceled task, an exception or an abandoned stream gives **no terminal receipt**: after a possible write assume uncertainty until the application checks history and live state. Never infer restoration from the atomic flag.

## Additive naming and migration

The original 1.x plan was additive: use `<Operation>ResultAsync` (for example `StatusResultAsync`), not a return-type-only overload or a new requirement on existing `IHelmClient` implementers. Where two forms share a payload, prefer one request-based typed entry point with the scalar defaults mapped explicitly. Retain command-only operations. Do not infer support for typed results from a legacy provider, including the defaulted methods on lines 15, 32 and 43.

**2.0 has already shipped.** The historical 1.x → 2.0 migration is not a removal schedule for `CommandResult`. Existing 1.x-style callers keep the corresponding command methods on 2.x. Introduce compatible typed entry points separately in a minor release after source and binary checks. No deprecation starts here. A future stable removal requires replacement guidance, a non-error obsolete warning for at least one stable minor and six months, then an eligible major release under the [policy](../versioning.md). Do not change stored releases.

### Two caller migrations

- **HTTP preview:** on the development branch call `HelmRenderOperations.TemplateResultAsync` once. For an authorized successful request, return the manifest field as YAML. Map a validation error to HTTP 400 with an allowlisted code, not stderr. A warning can accompany HTTP 200. Propagate request cancellation.
- **Release automation:** on the built-in client replace the buffered `UpgradeInstallAsync` call with `HelmClient.UpgradeInstallResultAsync`, not an additional call after consuming the stream. Record the confirmed revision on success. For a pending conflict with `None`, wait for the active operation. For `Partial` or `Unknown`, inspect history and affected resources before retrying. On cancellation after dispatch, schedule the same reconciliation separately and rethrow.

## Verification for follow-up changes

Check all 51 rows against both the current declarations and the frozen signatures, including overloads. Keep old output and exception characterization tests. For the typed implementation, inject failures before dispatch, after apply, during save and during recovery; exercise cancellation separately from timeout. Check warning-only success, redaction after serialization and latest versus explicit revision selection. These are requirements for subsequent implementation, not claims of runtime coverage by this decision.
