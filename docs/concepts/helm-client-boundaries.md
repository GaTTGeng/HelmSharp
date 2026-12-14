# ADR: Extract operations behind HelmClient

**Status:** In progress for [#28](https://github.com/GaTTGeng/HelmSharp/issues/28). This decision and the [member-by-member map](./helm-client-members.md) record the starting point for [#275](https://github.com/GaTTGeng/HelmSharp/issues/275). The baseline below is frozen; the implementation notes track subsequent extractions.

## Baseline

At [master 616c6f1](https://github.com/GaTTGeng/HelmSharp/tree/616c6f1b25ee00f94727b437e22ec68f0bc3be97), `src/HelmSharp.Action/HelmClient.cs` is **178,421 bytes, 3,891 lines** (Git blob `bb82225f92de2a3ed89a16d7d92a7910a60f9bab`). The earlier estimate in the tracker predates lifecycle and OCI work. Count explicit declarations directly inside the class, not generated record members, inherited members or local variables:

| Accessibility | Constructors | Methods | Fields | Nested records | Total |
| --- | ---: | ---: | ---: | ---: | ---: |
| Public | 1 | 53 | 0 | 0 | 54 |
| Internal | 2 | 16 | 0 | 0 | 18 |
| Private | 0 | 41 | 6 | 1 | 48 |
| Total | 3 | 110 | 6 | 1 | 120 |

The [Action API index](../api/generated/action.md) lists signatures. The independent test fixture `tests/HelmSharp.ApiIndex.Tests/Snapshots/IHelmClient.signatures.txt` pins **51** shared operations, including overloads, parameter names, nullable annotations and defaults. `HelmClientCompatibilityTests` checks both types on .NET 8, 9 and 10, plus three declarations only on the class: the public provider constructor, static `GenerateReleaseName` and the four-argument `RepoIndexAsync` with the cancellation token **before** the merge path. New overloads cannot substitute for old ones. This is a source signature check, not binary compatibility certification. Keep 1.x callers working and apply the [current compatibility policy](../versioning.md).

Direct project references from Action are Chart, Engine, Release, Storage, Kube, Registry, Repo and PostRenderer. The class uses chart loading/values, rendering, release records and Secret persistence, Kubernetes apply/wait and the Kubernetes client, OCI/credentials, repositories, request-supplied post-rendering, and Action-local hook, packaging and dependency collaborators. It constructs concrete `HelmReleaseStore` instances rather than receiving a Storage interface. It also uses file, HTTP, JSON, SHA-256, environment and clock APIs. Package references alone do not define an operation boundary.

## Decision and dependency direction

Retain a public compatibility façade and an **internal**, constructor-wired graph in `HelmSharp.Action`. No new public contracts, result envelope, storage format, service locator or project reference. Do not move the existing private methods wholesale into one helper class: that would leave release writes reachable from read-only operations.

Dependencies flow down the following levels. A level can skip lower levels; it cannot call back up. Pass explicit domain values and narrow dependencies, not the client or its entire service graph.

1. **Entry.** `HelmClient` preserves constructors, static shims, overloads and the observable timing of argument checks. Internal composition builds the graph once. Operation code never depends on `HelmClient` or `IHelmClient`.
2. **Dispatch.** `UpgradeInstallOperation` adapts one asynchronous producer for both public output forms. It resolves inputs, handles preview, reads history and dispatches to either `InstallOperation` or `UpgradeOperation`. At the frozen baseline these paths were interleaved inside the iterator at line 182. See #286 and #287 below for the current split. `ChartDistributionOperation` may request dependency update before packaging, never the reverse.
3. **Workflows.** Install owns first deployment; upgrade owns value reuse, three-way apply and choosing compensation. Rollback owns target selection and reservation identity. Uninstall owns deletion aggregation, keep policy and history disposition. Test owns test-hook ordering and reporting. Rendering, inspection, authoring, dependencies, repository, registry, hub search and environment have the separate owners in the map. No workflow delegates through another public entry point.
4. **Shared transitions.** `ReleaseLifecycleCoordinator` handles only named transitions: record a failed attempt and recovery evidence, commit terminal state, supersede the correct revisions and prune. It uses `ReleaseHistoryPolicy`, `ManifestRecovery` and hook persistence for common rules. No command switch, chart resolution, rendering, general Kubernetes execution or CLI formatting. Operations own sequencing and supply bounded effects for compensation; they do not reach into another workflow. `LifecycleProgress` streams progress and recovery; it does not decide transitions.
5. **Collaborators and adapters.** Share pure history/revision selection with diff, and `StoredHookCodec` with inspection, without giving either write access. `ReleaseInspector` receives read-only history access, not the mutating store or client. `HookExecutionWriter` alone refreshes and writes hook execution state for test and delete hooks. `ChartResolver` uses the repository factory and loader, never returns `CommandResult`. Factories, validators, value-file ordering, release naming, formatting and lower-level packages never reference workflows.

## Construction and ownership

- The public constructor supplies default Kubernetes and repository factories. The internal provider-plus-Kubernetes and provider-plus-both-factories constructors are test seams; keep their null checks and adapter behavior. Borrow the provider and injected factories for the client lifetime. Keep the static HTTP client, assembly version and JSON settings process-scoped. Never share a request, credential, operation token, buffer, mutable history or hook state across calls.
- `OperationContextFactory` must preserve **when** options are fetched. For example, chart loading reads the provider again for archive limits; the uninstall convenience overload also reads options before forwarding. Do not silently turn these into one client-wide snapshot. Resolve namespace from the explicit argument, then the option, then `default` where used; list passes the nullable option through. Kubeconfig checks request-or-option content first, then request-or-option path, then the default chain.
- The client factory closes its temporary config stream and transfers the Kubernetes client to the invoking operation. Each existing `using` owner disposes the client once; the concrete store wraps that same client and has no separate disposal. A future store factory must preserve this ownership. Appliers, hook executors, waiters, readers and the coordinator borrow the context. The iterator owns its linked sources, client and inner enumerators through the last move or early disposal. Disposal is **not** a successful completion, automatic rollback or instruction to drain the stream.
- Repository calls own their returned repository; credentials and a supplied post-renderer remain caller-owned. Dependency staging and temporary push directories are call-local with cleanup in `finally`. Push owns its OCI client and temporary package, not an input archive. Hub search borrows the shared HTTP client; the existing response has no explicit disposal in the method. Record that fact, do not change HTTP lifetime policy during the split.

### Per-call infrastructure in [#276](https://github.com/GaTTGeng/HelmSharp/issues/276)

The existing three-argument constructor composes two internal factories. They retain only the provider and creation delegates, not the results. The public and two-argument constructors supply defaults. Operations can receive these factories individually without a service provider or a reference back to the façade.

- `OperationContextFactory` reads options on demand. A call-local `OperationContext` resolves the namespace and timeouts against that same options object. Calls needing just the options, including chart archive loading, keep their own provider reads.
- `OperationTimeout` owns a timer and linked source, or borrows the original token unchanged. The workflow still decides when the timer starts, whether a non-positive timeout disables it, and how to report cancellation. Dispose the link before the timer. Never cancel the caller's source.
- `ReleaseSessionFactory` opens a client using the injected delegate or `KubernetesClientFactory`, then binds the store to that client. It closes the client if store construction fails. Otherwise the call owns the returned `ReleaseSession`, which disposes only the client. Declare the session after the timeout so it unwinds first, including on stream disposal. Preview never opens a session.

`OperationContextTests` covers option precedence, provider timing, kubeconfig selection, cancellation sources and failure cleanup. The stream and lifecycle tests below exercise these boundaries through the public façade.

### Chart resolution in [#277](https://github.com/GaTTGeng/HelmSharp/issues/277)

`ChartResolver` takes the options and repository factories, not the façade. It returns a path or a loaded chart, never command output. It keeps no per-call state.

- Install/upgrade, template and show manifest use `ResolveAndLoadAsync`. Existing paths pass through unchanged. For an HTTP prefix or `oci://`, the existing repository receives the requested version, archive limits, transport settings, credential provider and operation token. The resolver disposes that repository before loading the chart, including on pull failure or cancellation. Plain `repo/chart` shorthand passes through here. The explicit pull request overload can look up a configured repository instead.
- `LoadAsync` reads archive limits again and does not resolve remote references. Template with notes, diff, lint, the other show commands and dependency inspection keep that distinction. Push and vendored-archive checks retain their own already-resolved limits.
- Explicit pull shares only the repository option mapping. Its request overload still owns destination, authentication overrides, digest verification and extraction choices. Dependency-specific repository configuration is unchanged.

`ChartResolverTests` uses local fixtures and in-memory HTTP and OCI responses to check these boundaries without an external registry.

### Read-only inspection in [#278](https://github.com/GaTTGeng/HelmSharp/issues/278)

`ReleaseInspector` owns list, history, status and the stored values, manifest, notes, hooks and all-output views. It receives the options factory and a delegate that opens an `IReleaseReader`. The reader can list and read history, not save, delete or apply anything. The private adapter in `ReleaseSessionFactory` owns the underlying session. The inspector disposes a reader for every call, including validation errors and cancellation.

List filters exact labels before applying a positive limit. History keeps store order. A revision lookup opens its reader before rejecting a negative revision, then reads history once for a nonnegative revision. Zero selects the highest revision regardless of status. This is not the deployment selection used by diff or rollback.

`StoredHookCodec` decodes hook records or falls back to extracting legacy hooks from the manifest. It does not execute hooks. Inspection and lifecycle callers share this decoder. The existing `Ok`, `Fail` and `JsonDefaults` moved unchanged into `CommandFormatter` so neither operation needs a reference back to the façade. For the subsequent validation, formatting and naming changes, see #285 below.

### Rendering and diff in [#279](https://github.com/GaTTGeng/HelmSharp/issues/279)

`TemplateOperation` has no release reader or Kubernetes client. Plain template resolves chart references and can write the post-rendered documents to disk. Template with notes loads the path directly and appends notes **after** post-rendering the manifest, even when an output directory was supplied. Both use the request's capabilities and upgrade flag.

`DiffOperation` opens an `IReleaseReader` with the request's kubeconfig overrides and reads history before loading the local chart. It disposes the reader after rendering or on failure. The current side uses only the highest deployed revision. The new side uses the explicit release name, configured capabilities and the highest revision of **any** status to decide the next number. This command does not run lifecycle validation, post-renderers or apply logic.

Install/upgrade and these operations share `ValuesFileOrder` for the single file followed by the file list. Only exact matches of the single path are removed from that list. Diff and install/upgrade also share the pure render-state rule in `ReleaseHistoryPolicy`. Renderers, output buffers and history remain local to each call.

### Chart inspection and authoring in [#280](https://github.com/GaTTGeng/HelmSharp/issues/280)

`ChartInspectionOperation` owns lint and the six show commands. It receives only the options factory and chart resolver. Show manifest resolves remote references and the requested version, then loads with a fresh options read. The other commands load the supplied path directly. Lint reports load errors, including cancellation, as a failed command. Show propagates exceptions. Rendering identities remain `lint-test`, `show` and `show-all` in namespace `default`.

`ChartAuthoringOperation` formats the creation result without reading options or opening a session. The existing `HelmChartCreator` owns the files. It rejects a nonempty target before checking a starter, creates the target before copying, and can leave directories behind after an error or cancellation. Starter substitution changes file contents, not relative paths. Neither operation has access to a release store.

### Chart distribution in [#281](https://github.com/GaTTGeng/HelmSharp/issues/281)

`ChartDistributionOperation` owns both package and pull overloads and OCI push. Pull forwards the complete request to a fresh repository and disposes it before returning. Packaging without a dependency update uses the supplied destination and metadata overrides without reading options. When asked to update dependencies first, it calls a delegate bound to the same `DependencyOperation.UpdateAsync` request handler as the public update command. A failed update returns its original result without packaging.

Push still accepts a registry and optional namespace, not a tagged or digest-pinned destination. It derives the chart name and normalized tag from the archive and includes an adjacent provenance file for archive inputs. Each call disposes its own registry client and cleans up only its temporary directory for directory inputs. `ChartDistributionOperationTests` exercises these boundaries with local files and in-memory transports.

### Dependency handling in [#282](https://github.com/GaTTGeng/HelmSharp/issues/282)

`DependencyOperation` owns both overloads of update, build and list. The path overloads construct requests. Update and list read options again when loading the chart through `ChartResolver`. List checks local artifacts against the declared constraints and formats status rows or the existing warning without opening a repository.

Update stages resolved archives before installing them and writing `Chart.lock`. Build checks the lock against `Chart.yaml` before staging, uses exact pins for downloaded and `file://` archives, and never rewrites the lock. Vendored directories retain constraint matching in both paths. Each operation disposes its own repository and removes its staging directory on exit. A resolution error prevents installation; the later file moves are not a transaction.

`DependencyOperationTests` covers cancellation, missing dependencies, invalid locks, optional digest verification, aliases and packaging with an update. The dependency cases in `PackagingRepositoryGoldenTests` and `DependencyListStatusTests` compare local fixtures with the Helm CLI.

### Repository management and search in [#283](https://github.com/GaTTGeng/HelmSharp/issues/283)

`RepositoryOperation` borrows the options factory and a delegate that opens a repository with the default settings. Add, remove, list, search and update each dispose their own repository, including on failure or cancellation. Search without a URL reads named caches. An explicit URL fetches that index instead. Update reports individual refresh failures and totals without failing the whole command.

All three index overloads use the same local request handler. It copies the request, taking archive limits from the current options only when the request omits them. It never opens a repository. `RepositoryOperationTests` checks these boundaries with temporary files and in-memory responses. Artifact Hub search remains separate.

### Registry, Hub search and environment in [#284](https://github.com/GaTTGeng/HelmSharp/issues/284)

`RegistryOperation` checks cancellation before reading options. Each login or logout resolves the current metadata path and delegates to a new `RegistryCredentialConfigStore` using the selected store. Invalid paths return failed commands; errors from the options provider still propagate.

`HubSearchOperation` borrows a process-wide HTTP client. It escapes the keyword before entering the HTTP error handler and returns successful response text unchanged. Transport errors, including cancellation during the request, become failed commands.

`EnvironmentOperation` caches the assembly version, not the environment values. It reads settings in the existing order on every call. Version and environment retain their synchronous results even for a canceled token. `LeafOperationTests` exercises the boundaries with an in-memory store, temporary metadata, a fake HTTP handler and a dictionary of settings.

### Request validation, formatting and naming in [#285](https://github.com/GaTTGeng/HelmSharp/issues/285)

`RequestValidator` checks upgrade and rollback fields before the options read. The stream still starts validation on its first move. Unsupported options are reported by name, in the existing order. Each lifecycle caller checks server-side apply after reading options. An invalid uninstall request returns a failed command before starting its timer. Push checks cancellation, then validates the destination before looking for a chart.

`CommandFormatter` owns the result streams, shared release diagnostics, lint report and indented web JSON. Operations still choose the data to serialize and whether to throw or return a failed command. Lint keeps warnings before errors and a final platform newline. JSON has no added newline.

`HelmClient.GenerateReleaseName` delegates to `ReleaseNameGenerator`. Nonblank templates replace each case-insensitive `%RELEASE-NAME%` with the original chart argument. The default uses the filename without its last extension, truncates the stem to 20 characters and appends whole Unix seconds from the system clock. The naming tests use a fixed clock.

### Fresh install in [#286](https://github.com/GaTTGeng/HelmSharp/issues/286)

At this stage the dispatcher in `HelmClient` owned preview, session lifetime, pending checks and revision selection. Empty history and retained uninstall history select `InstallOperation`. It rejects value reuse, applies without an upgrade baseline and supplies fresh-install cleanup. A retry after a failed first install remains an **upgrade**: even without a deployed predecessor it must preserve deletion evidence for later retries.

`DeploymentExecution` borrows that call's session and deadline. Install and upgrade supply their apply and recovery steps to the same live iterator. It renders and post-renders before namespace changes, runs hooks around apply, waits when requested and streams recovery before rethrowing. Command, stream and typed calls all use this sequence. Stopping enumeration does not drain it.

`ReleaseLifecycleCoordinator` saves the terminal record with the operation token and saves failure evidence without it. There is no new pending write. Superseding and pruning follow a confirmed save. `ReleaseHistoryPolicy` selects labels and checks the latest pending status; `ManifestRecovery` identifies applied and cleaned documents. The upgrade baseline, three-way apply choice and restoration policy remained in the façade until #287.

### Install and upgrade dispatch in [#287](https://github.com/GaTTGeng/HelmSharp/issues/287)

`UpgradeInstallOperation` owns a single lazy producer. The buffered command appends one platform newline per chunk. The public iterator forwards the caller and enumerator cancellation token; the typed adapter records transitions without parsing output. Each enumeration owns its deadline and, after the preview exit, its release session. Stopping early disposes both without draining the workflow.

After the pending check and revision selection, `InstallOperation` and `UpgradeOperation` supply policies to the same `DeploymentExecution`. Reuse prefers the latest deployed values, falling back to the highest revision; reset uses only the requested overrides. Upgrade selects the apply baseline after pre-hooks. `ManifestRecovery` overlays confirmed changes and deletions in revision order and compares resource identities across versions and scopes.

Upgrade cleanup and atomic restoration remain independent. `ReleaseLifecycleCoordinator` saves failed attempts and cleanup evidence once. Only a failed save of **restoration** evidence gets the existing second attempt. A persistence error does not replace the original failure. Successful saves still precede superseding and pruning.

### Rollback in [#288](https://github.com/GaTTGeng/HelmSharp/issues/288)

`RollbackOperation` runs both command overloads and the typed adapter through one workflow. The convenience overload disables waiting. The current revision is the highest deployed one. An explicit target selects that exact record; zero selects the highest earlier revision that is not uninstalled. The new revision follows the highest number in **all** history, including later failures.

The operation reserves that revision with its own ID before running the target's pre-hooks. It applies the target, removes current-only resources using the keep filter shared with uninstall in `ManifestRecovery`, then runs post-hooks and optionally waits. The terminal save, superseding and pruning run outside the caller deadline. Only superseding and pruning use the shared `ReleaseLifecycleCoordinator`.

If reservation visibility is uncertain, recovery retries the same create-only reservation. Only an owned pending record can be marked failed. It records hook state and the completed subset of apply and cleanup without replacing the original exception. A successful recovery of the record does not mean the cluster was restored. `RollbackOperationTests` exercises selection, hook order, partial cleanup and reservation conflicts with in-memory responses.

### Release test command in [#290](https://github.com/GaTTGeng/HelmSharp/issues/290)

`ReleaseTestOperation` owns `TestAsync`. It reads options and checks server-side apply before opening a session. Only a positive effective timeout starts a timer. The command selects the latest deployed revision and returns early without a write for an absent release or an empty test set. `showLogs` remains a no-op.

The command and typed service share `ReleaseTestExecution` and `HookExecutionWriter`, not one another's validation or output. The command saves hook metadata in `finally`, including on failure and caller cancellation. `ReleaseTestOperationTests` compares command output and request order through both the façade and the internal operation using in-memory Job and Pod responses.

## Observable behavior and regression evidence

The names below identify tests or test classes in `tests/HelmSharp.Tests` unless otherwise noted. They are representative checks, not a claim that every failure boundary is covered.

### Output, cancellation and mutation order

- `Ok` sets exit 0 and stdout; `Fail` sets exit 1 and stderr. The unused stream is empty. Do not globally convert throws to results. JSON results using `JsonDefaults` are indented with web defaults. Status includes `app_version` and round-trip `updated`. Diff writes current then new headers and manifests with platform newlines. Template with notes uses the literal LF separator `\n---\n# NOTES.txt:\n`. Check `ReleaseInspection_UsesDurableRevisionRecordsAcrossUpgradeRollbackAndUninstall`, `ReleaseInspection_ReturnsConsistentMissingRevisionDiagnostics` and `ListReleasesAsync_AppliesSupportedSelectorsAndLimitsAfterStableOrdering`.
- Validation starts on the first iterator move. Fetch options and validate server-side apply before starting the install/upgrade timeout. Emit load progress, resolve/load the chart, check kube version (warning before exception), then build overrides. Dry run emits at most one nonblank, right-trimmed manifest chunk and the completion message, with **no cluster access**. The buffered method appends one platform newline per chunk, including the last; it does not split embedded newlines. See `UpgradeInstallStreamAsync_ValidatesWhenEnumerationBegins` and `UpgradeInstallAsync_PreservesStreamChunksAndTrailingNewline`.
- Live execution reads history before rendering. Render and post-render before namespace mutation. Optional namespace progress precedes CRDs (including warnings), pre-hooks, buffered successful apply lines, post-hooks, optional readiness progress, save, supersede, prune, then deployment confirmation. Failure may yield recovery lines before rethrow; no success footer. See `UpgradeInstallStreamAsync_RenderFailureDoesNotCreateNamespace`, `PostRenderer_FailureAndCancellationPrecedeClusterMutations` and `ReleaseLifecycle_AtomicUpgradeRestoresPreviousManifestAfterCleanupDiscoveryFailure`.
- Install/upgrade and rollback link caller cancellation with request timeout or the configured timeout. Uninstall starts a timer only for a positive explicit request timeout, before the options read; the deletion waiter falls back to configured timeout only when omitted. Test hooks use a positive effective timeout, propagate caller cancellation but report timeout as failure. Do not generalize these into one exception policy: hub search currently catches even cancellation in its HTTP block. Check `UpgradeInstallStreamAsync_EnumeratorCancellationStopsBeforeClusterAccess`, `UpgradeInstallStreamAsync_EarlyDisposalClosesClientWithoutFinishingInstall`, `TestAsync_TimeoutCancelsStalledHookApply` and `ReleaseLifecycle_UninstallWaitFallsBackOnlyWhenTimeoutIsOmitted`.

### Persistence and recovery

- Empty history starts at revision 1. Otherwise the highest revision plus one is used, **including reinstall after retained uninstall**. A pending status blocks a new attempt only when it belongs to the highest revision. Upgrade inherits labels from the latest record; reuse values prefers the latest deployed record. Inspection revision zero means highest revision, not rollback's previous non-uninstalled target. See `ResolveReleaseRenderState_UninstalledHistoryStartsInstallWithNextRevision`, `ReleaseLifecycle_UpgradeRejectsActivePendingOperationBeforeApply` and `ReleaseLifecycle_ReuseValuesPrefersTheLatestDeployedRevisionOverAFailedRevision`.
- Install/upgrade builds an in-memory deployed record; it does **not** first persist a pending reservation. Save uses the operation token. Failure evidence, recovery and post-save superseding/pruning use non-cancelable tokens. Preserve attempted chart/values, computed values, manifest, labels, hooks, timestamps, notes and the Helm v3 Secret envelope. Check `ReleaseLifecycle_FailedNewRevisionSavePersistsFailedRevisionAndKeepsPreviousRevisionDeployed`, `HelmV3ReleaseStorageTests` and `StorageTests`.
- [PR #270](https://github.com/GaTTGeng/HelmSharp/pull/270), previously in flight, **merged on 2026-11-02** and is already in this baseline. Start with the last deployed manifest; replay newer failed revisions' confirmed deletions and applications by resource identity in revision order. Atomic restoration uses supported schema conversions and confirmed effects, not the whole failed attempt as the old side of the merge. Preserve the recovery-metadata retry. See `FailedUpgradeBaselineTests`, `ThreeWayMergeTests`, `ThreeWayMergeReviewTests` and `HelmClientReleaseTests`. Do not reintroduce a pre-merge transition.
- Rollback reserves a **new** pending revision with an operation ID before apply, then records deployment or the owned failure. Terminal save, superseding and pruning survive caller cancellation. Positive history limits retain newest revisions; individual deletion failures are best effort. See `ReleaseLifecycle_RollbackReservationConflictDoesNotApplyManifests`, `ReleaseLifecycle_RollbackFinalSaveCompletesAfterOperationCancellation` and `ReleaseLifecycle_RollbackRequestPersistsOptions`.
- Uninstall runs pre-delete hooks, deletes applicable failed-revision resources before the main manifest, honors keep/propagation, optionally waits, runs post-delete hooks and purges by default. With retained history, the store supersedes the live revision and appends a new uninstalled tombstone. A later purge can remove retained history. Test orders hooks by weight, name, kind and path. Preserve execution evidence even on failure. See `ReleaseLifecycle_UninstallWaitSeparatesMultipleFailedRevisionManifests`, `ReleaseLifecycle_RetainedUninstallPreservesPostDeleteHookExecution`, `ReleaseLifecycle_UninstallPurgesPreviouslyRetainedHistory` and `TestAsync_OrdersHooksByWeight`.

### Charts and distribution

Existing paths pass through. HTTP-prefixed and OCI references use repository pull where resolution is requested; shorthand otherwise passes through. Template with notes and diff load the supplied chart directly. Do not make these paths perform new network calls. Preserve lock verification, staging, and per-operation credentials. OCI push is now implemented; do not restore an older unsupported-result stub. Use `OperationRequestTests`, `HelmTemplateGoldenTests`, `PackagingRepositoryGoldenTests`, `OciChartPullTests`, `OciPushTests`, `OciPushPullInteropTests` and `RegistryLoginLogoutTests`. Helm CLI is a test oracle only.

## Extraction order

1. **#276**: compose adapters and per-call contexts, retaining both test constructors. Verify disposal and cancellation on success, error and early stop.
2. **#277, #278, #285**: chart resolution, read-only inspection and validation/formatting/naming. After #276, **#283, #284 and #290** can proceed separately on repository, registry/environment/search and release tests.
3. **#279–#282** after #277: rendering/diff, inspection/authoring, distribution and dependencies. Preserve the one-way package-to-dependency call even if extraction happens in separate steps.
4. **#286** after #276, #277 and #285: isolate fresh install and the minimum transitions. Then **#287 → #288 → #289**: dispatch/upgrade and the single stream, rollback, then uninstall. Rebase each step on merged lifecycle work, including #270. Move a rule and its tests once; do not keep shadow implementations.
5. **#291** after the branches converge: remove dead helpers, enforce the thin façade and acyclic dependencies, review public/package compatibility and update the final architecture and release notes. A smaller line count is not proof of isolation.

Before each extraction, compare this snapshot to the new base. To audit the map, read the pinned Git blob (not a CRLF checkout), parse the class with the C# syntax tree and match each direct member by declaration line, accessibility and name. Count each field declarator once. A renamed, added or removed declaration needs an explicit ownership decision. Run the Release suite serially where fixtures are shared, verify the API baseline and relevant golden/component checks, and inspect package contents. Use the [kind lifecycle lane](../testing-kind-lifecycle.md) for cluster effects. New failure-injection tests belong with the boundary being moved.
