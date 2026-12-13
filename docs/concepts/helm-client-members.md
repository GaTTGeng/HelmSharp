# HelmClient member inventory

Companion to the [extraction decision](./helm-client-boundaries.md). This is a **frozen source map**, not a list of services already implemented. Lines identify declarations in [HelmClient.cs at 616c6f1](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/src/HelmSharp.Action/HelmClient.cs), not the moving branch.

- One row per explicit class member, including overloads, fields, constructors and the nested record. Exclude inherited and compiler-generated members. The destination owns the behavior; existing public declarations stay on the façade.
- Edges describe **today's** calls and collaborators, not the direction of future delegation. Request and result types, base-library plumbing, ordinary value types and collection operations are implicit. The three fields are abbreviated as **options** (provider), **kube** (client factory), **repo** (repository factory). A forwarded overload borrows the caller token and leaves resource ownership to its callee.
- Unless specified, **call** means call-local state and borrowed inputs, no separate owned disposable. **Read** owns a Kubernetes client and borrows it into a call-local store. **Write** also scopes lifecycle timeouts as detailed in the decision. **Repo** disposes a repository where acquired. **Stream** owns resources until completion, failure or enumerator disposal. **Process** and **instance** are shared, not per-operation. All other resource notes are in addition to call-local ownership.

## Construction, validation and formatting

| Line | Member | Destination | Current dependencies | Lifetime |
| ---: | --- | --- | --- | --- |
| 25 | `private _optionsProvider` | `OperationContextFactory` | IHelmOptionsProvider | instance |
| 26 | `private _createKubernetesClientAsync` | `KubernetesClientFactory` | HelmExecutionOptions, Kubernetes | instance |
| 27 | `private _createChartRepository` | `ChartRepositoryFactory` | HelmRepositoryOptions, HelmChartRepository | instance |
| 33 | `public HelmClient (provider)` | `HelmClient` | CreateKubernetesClientAsync, IHelmOptionsProvider, HelmChartRepository, ctor L49 | instance |
| 40 | `internal HelmClient (provider, kube)` | `HelmClient` | IHelmOptionsProvider, HelmExecutionOptions, Kubernetes, HelmChartRepository, ctor L49 | instance |
| 49 | `internal HelmClient (provider, kube, repo)` | `HelmClient` | options, kube, repo, IHelmOptionsProvider, HelmExecutionOptions, Kubernetes, HelmRepositoryOptions, HelmChartRepository | instance |
| 116 | `public GenerateReleaseName` | `ReleaseNameGenerator` | filename stem, UTC clock | call |
| 3583 | `private ValidateUpgradeRequest` | `RequestValidator` | HelmUpgradeInstallRequest | call |
| 3635 | `private ValidateServerSideApplyOption` | `RequestValidator` | HelmExecutionOptions | call |
| 3649 | `private ValidateRollbackRequest` | `RequestValidator` | HelmRollbackRequest | call |
| 3803 | `private CreateKubernetesClientAsync` | `KubernetesClientFactory` | Kubernetes, HelmExecutionOptions, KubernetesClientConfiguration | transfer client; close stream |
| 3871 | `private CombineValuesFiles` | `ValuesFileOrder` | single file then file list | call |
| 3881 | `private Ok` | `CommandFormatter` | CommandResult | call |
| 3884 | `private Fail` | `CommandFormatter` | CommandResult | call |
| 3887 | `private JsonDefaults` | `CommandFormatter` | JsonSerializerOptions | process |

## Lifecycle dispatch, revisions and recovery

| Line | Member | Destination | Current dependencies | Lifetime |
| ---: | --- | --- | --- | --- |
| 163 | `public UpgradeInstallAsync` | `UpgradeInstallOperation` | UpgradeInstallStreamAsync, Ok | drain stream |
| 182 | `public UpgradeInstallStreamAsync` | `UpgradeInstallOperation` | stream pipeline (below) | stream + write unless dry run |
| 512 | `internal ResolveReleaseLabels` | `ReleaseHistoryPolicy` | HelmReleaseRecord | call |
| 541 | `internal ResolveReleaseRenderState` | `ReleaseHistoryPolicy` | HelmReleaseRecord | call |
| 554 | `internal ResolvePreviousManifestForUpgrade` | `ManifestRecovery` | ManifestIdentityKey, HelmReleaseRecord, KubernetesManifestApplier, ManifestIdentity | call |
| 599 | `internal GetSuccessfullyAppliedManifest` | `ManifestRecovery` | KubernetesManifestApplier, ManifestIdentity | call |
| 632 | `internal GetSuccessfullyDeletedManifest` | `ManifestRecovery` | GetSuccessfullyAppliedManifest, KubernetesManifestApplier | call |
| 648 | `private HasActivePendingOperation` | `ReleaseHistoryPolicy` | HelmReleaseRecord | call |
| 660 | `private ResolveUpgradeOverrides` | `UpgradeOperation` | MergeValues, HelmReleaseRecord, HelmYaml | call |
| 686 | `private MergeValues` | `UpgradeOperation` | recursive override merge | call |
| 706 | `private SupersedeDeployedReleasesAsync` | `ReleaseLifecycleCoordinator` | HelmReleaseStore, HelmReleaseRecord | call |
| 720 | `private StreamWithFailureHandlingAsync` | `LifecycleProgress` | progress iterator, recovery callback | stream; close inner iterator |
| 762 | `private PersistFailedLifecycleAsync` | `ReleaseLifecycleCoordinator` | failure pipeline (below) | call |
| 1018 | `private PersistFailedRollbackAsync` | `RollbackOperation` | HelmReleaseStore, HelmReleaseRecord | call |
| 1056 | `internal GetAttemptedOnlyManifest` | `ManifestRecovery` | ManifestIdentityKey, KubernetesManifestApplier, ManifestIdentity | call |
| 1081 | `internal GetAttemptedOnlyManifestAsync` | `ManifestRecovery` | ManifestResourceKey, ManifestIdentityKey, ResolveResourceScopeAsync, KubernetesManifestApplier, ManifestIdentity | call |
| 1143 | `private ResolveResourceScopeAsync` | `ManifestRecovery` | ManifestResourceTypeKey, KubernetesManifestApplier, ManifestIdentity, KubernetesResourceOperationException, KubernetesApiResourceNotFoundException, HttpOperationException | call |
| 1189 | `internal FilterManifestForDeletion` | `ManifestRecovery` | KubernetesManifestApplier, ManifestIdentity, HelmYaml | call |
| 1222 | `private ManifestIdentityKey` | `ManifestRecovery` | ManifestResourceTypeKey, ManifestIdentity | call |
| 1227 | `private MergeAppliedManifests` | `ManifestRecovery` | ManifestIdentityKey, KubernetesManifestApplier, ManifestIdentity | call |
| 1241 | `internal RemoveCleanedDocuments (resource list)` | `ManifestRecovery` | KubernetesManifestApplier, ManifestIdentity, resource IDs | call |
| 1258 | `internal RemoveCleanedDocuments (manifest)` | `ManifestRecovery` | ManifestIdentityKey, KubernetesManifestApplier, ManifestIdentity | call |
| 1276 | `internal ConvertRestorationApiVersions` | `ManifestRecovery` | ManifestIdentityKey, KubernetesManifestApplier, ManifestIdentity, KubernetesManifestSchemaConverter | call |
| 1316 | `internal ComposeAtomicRestorationBaseline` | `ManifestRecovery` | MergeAppliedManifests | call |
| 1327 | `private ManifestResourceKey` | `ManifestRecovery` | ManifestResourceTypeKey, ManifestIdentity | call |
| 1332 | `private ManifestResourceTypeKey` | `ManifestRecovery` | ManifestIdentity | call |
| 1354 | `private LoadReleaseHistoryForUpgradeInstallAsync` | `UpgradeInstallOperation` | HelmReleaseRecord, HelmReleaseStore, HttpOperationException | call |
| 1374 | `public UninstallAsync (convenience)` | `UninstallOperation` | options, UninstallAsync (request) | call |
| 1396 | `public UninstallAsync (request)` | `UninstallOperation` | uninstall pipeline (below) | write |
| 1541 | `private AppendManifestDocuments` | `UninstallOperation` | deletion buffer | call |
| 1595 | `public RollbackAsync (convenience)` | `RollbackOperation` | RollbackAsync (request) | call |
| 1609 | `public RollbackAsync (request)` | `RollbackOperation` | rollback pipeline (below) | write |
| 3838 | `private PruneOldReleasesAsync` | `ReleaseLifecycleCoordinator` | HelmReleaseStore | call |

## Inspection, hooks and tests

| Line | Member | Destination | Current dependencies | Lifetime |
| ---: | --- | --- | --- | --- |
| 76 | `public ListReleasesAsync` | `ReleaseInspector` | options, kube, TryParseExactLabelSelector, Fail, Ok, JsonDefaults, HelmReleaseStore, JsonSerializer | read |
| 134 | `private TryParseExactLabelSelector` | `ReleaseInspector` | selector text | call |
| 1553 | `public StatusAsync` | `ReleaseInspector` | StatusRevisionAsync | call |
| 1560 | `public StatusRevisionAsync` | `ReleaseInspector` | options, kube, FindReleaseRecordAsync, Fail, GetStoredNotes, Ok, JsonDefaults, HelmReleaseStore, JsonSerializer | read |
| 1903 | `public HistoryAsync` | `ReleaseInspector` | options, kube, Fail, Ok, JsonDefaults, HelmReleaseStore, JsonSerializer | read |
| 1922 | `public GetValuesAsync` | `ReleaseInspector` | GetValuesRevisionAsync | call |
| 1930 | `public GetValuesRevisionAsync` | `ReleaseInspector` | options, kube, FindReleaseRecordAsync, Fail, Ok, GetStoredValuesYaml, HelmReleaseStore | read |
| 1951 | `public GetManifestAsync` | `ReleaseInspector` | options, kube, FindReleaseRecordAsync, Fail, Ok, HelmReleaseStore | read |
| 1972 | `public GetNotesAsync` | `ReleaseInspector` | options, kube, FindReleaseRecordAsync, Fail, Ok, GetStoredNotes, HelmReleaseStore | read |
| 1994 | `internal GetStoredValuesYaml` | `ReleaseInspector` | HelmReleaseRecord, HelmYaml, HelmValues | call |
| 2009 | `internal GetStoredNotes` | `ReleaseInspector` | HelmReleaseRecord | call |
| 2021 | `private FindReleaseRecordAsync` | `ReleaseInspector` | ReleaseRecordLookup, HelmReleaseStore | call |
| 2048 | `private ReleaseRecordLookup` | `ReleaseInspector` | HelmReleaseRecord | call |
| 2054 | `public GetHooksAsync` | `ReleaseInspector` | options, kube, FindReleaseRecordAsync, Fail, ResolveStoredManifest, Ok, HelmReleaseStore | read |
| 2096 | `public GetAllAsync` | `ReleaseInspector` | options, kube, FindReleaseRecordAsync, Fail, Ok, HelmReleaseStore | read |
| 2139 | `public TestAsync` | `ReleaseTestOperation` | options, ValidateServerSideApplyOption, kube, Fail, ResolveStoredManifest, Ok, PersistHookExecutionAsync, CancellationTokenSource, HelmReleaseStore, HelmHookEvent, HelmHookExecutor | write |
| 3669 | `internal ResolveStoredManifest` | `StoredHookCodec` | FromReleaseHook, HelmHook, HelmReleaseRecord, HelmHookExecutor | call |
| 3679 | `private ToReleaseHook` | `StoredHookCodec` | ToReleaseHookEvent, ToReleaseHookDeletePolicy, HelmReleaseHookRecord, HelmHook | call |
| 3695 | `private FromReleaseHook` | `StoredHookCodec` | TryParseReleaseHookEvent, TryParseReleaseHookDeletePolicy, HelmHook, HelmReleaseHookRecord, ManifestIdentity | call |
| 3724 | `private WithHookExecution` | `StoredHookCodec` | ToReleaseHook, HelmReleaseRecord, HelmHook | call |
| 3732 | `private PersistHookExecutionAsync` | `HookExecutionWriter` | WithHookExecution, HelmReleaseStore, HelmReleaseRecord, HelmHook | call |
| 3746 | `private ToReleaseHookEvent` | `StoredHookCodec` | HelmHookEvent | call |
| 3761 | `private ToReleaseHookDeletePolicy` | `StoredHookCodec` | HelmHookDeletePolicy | call |
| 3770 | `private TryParseReleaseHookEvent` | `StoredHookCodec` | HelmHookEvent | call |
| 3789 | `private TryParseReleaseHookDeletePolicy` | `StoredHookCodec` | HelmHookDeletePolicy | call |

## Rendering and chart operations

| Line | Member | Destination | Current dependencies | Lifetime |
| ---: | --- | --- | --- | --- |
| 1823 | `public TemplateAsync` | `TemplateOperation` | options, ResolveChartPathAsync, LoadChartAsync, CombineValuesFiles, Ok, HelmValues, HelmTemplateRenderer, Directory, KubernetesManifestApplier, ManifestIdentity, File, post-renderer | call |
| 1878 | `public TemplateWithNotesAsync` | `TemplateOperation` | options, LoadChartAsync, CombineValuesFiles, Ok, HelmValues, HelmTemplateRenderer, post-renderer | call |
| 2236 | `public DiffAsync` | `TemplateOperation` | options, kube, LoadChartAsync, CombineValuesFiles, RenderDiffManifest, Ok, HelmReleaseStore, HelmValues | read |
| 2273 | `internal RenderDiffManifest` | `TemplateOperation` | ResolveReleaseRenderState, HelmChart, HelmExecutionOptions, HelmReleaseRecord, HelmTemplateRenderer | call |
| 2299 | `public LintAsync` | `ChartInspectionOperation` | LoadChartAsync, Fail, Ok, HelmValues, HelmTemplateRenderer | call |
| 2371 | `public ShowManifestAsync` | `ChartInspectionOperation` | ResolveChartPathAsync, options, LoadChartAsync, Ok, HelmValues, HelmTemplateRenderer | call |
| 2387 | `public ShowChartAsync` | `ChartInspectionOperation` | LoadChartAsync, Ok, JsonDefaults, JsonSerializer | call |
| 2411 | `public ShowValuesAsync` | `ChartInspectionOperation` | LoadChartAsync, Ok | call |
| 2423 | `public PullAsync (convenience)` | `ChartDistributionOperation` | PullAsync (request) | call |
| 2438 | `public PullAsync (request)` | `ChartDistributionOperation` | options, repo, CreateRepositoryOptions, Ok | repo |
| 2453 | `public PackageAsync (convenience)` | `ChartDistributionOperation` | PackageAsync (request) | call |
| 2470 | `public PackageAsync (request)` | `ChartDistributionOperation` | DependencyUpdateAsync, Ok, Fail, HelmChartPackager | call; optional dependency work |
| 2504 | `public CreateAsync` | `ChartAuthoringOperation` | Ok, HelmChartCreator | call |
| 2739 | `public PushAsync` | `ChartDistributionOperation` | OCI push pipeline (below) | dispose OCI client; remove staging dir |
| 2861 | `private BuildHelmOciConfigBytes` | `ChartDistributionOperation` | HelmChart, JsonSerializer | call |
| 2897 | `private ReadBoundedPushFileAsync` | `ChartDistributionOperation` | bounded file stream | close input and buffer |
| 3029 | `public ShowReadmeAsync` | `ChartInspectionOperation` | LoadChartAsync, Ok, File | call |
| 3051 | `public ShowCrdsAsync` | `ChartInspectionOperation` | LoadChartAsync, Ok, HelmYaml | call |
| 3165 | `public ShowAllAsync` | `ChartInspectionOperation` | LoadChartAsync, Ok, HelmYaml, HelmTemplateRenderer | call |
| 3537 | `private LoadChartAsync` | `ChartResolver` | options, HelmChart, HelmChartLoader | call |
| 3548 | `private ResolveChartPathAsync` | `ChartResolver` | repo, CreateRepositoryOptions, HelmExecutionOptions, Directory, File | repo for remote pull |
| 3569 | `private CreateRepositoryOptions` | `ChartResolver` | HelmRepositoryOptions, HelmExecutionOptions, IRegistryCredentialProvider, DefaultRegistryCredentialProvider | call |

## Dependencies, repositories and other leaves

| Line | Member | Destination | Current dependencies | Lifetime |
| ---: | --- | --- | --- | --- |
| 21 | `private SharedHttpClient` | `HubSearchOperation` | HttpClient | process |
| 22 | `private ProductVersion` | `EnvironmentOperation` | assembly version | process |
| 63 | `public VersionAsync` | `EnvironmentOperation` | Ok, ProductVersion | call |
| 2515 | `public DependencyUpdateAsync (convenience)` | `DependencyOperation` | DependencyUpdateAsync (request) | call |
| 2529 | `public DependencyUpdateAsync (request)` | `DependencyOperation` | options, LoadChartAsync, Ok, repo, ResolveVendoredDependencyAsync, Fail, InstallStagedDependencyArchivesAsync, Directory, HelmResolvedDependency, HelmRepositoryOptions, HelmDependencySource, HelmDependencyLockFile | repo + staging dir |
| 2667 | `private FilesHaveSameDigestAsync` | `DependencyOperation` | File, SHA-256 | close both files |
| 2687 | `private InstallStagedDependencyArchivesAsync` | `DependencyOperation` | FilesHaveSameDigestAsync, HelmChartArchiveLimits, Directory, File, HelmChartLoader | staged files |
| 2924 | `public RepoAddAsync` | `RepositoryOperation` | repo, Ok | repo |
| 2937 | `public RepoRemoveAsync` | `RepositoryOperation` | repo, Ok | repo |
| 2947 | `public RepoListAsync` | `RepositoryOperation` | repo, Ok, JsonDefaults, JsonSerializer | repo |
| 2959 | `public SearchRepoAsync` | `RepositoryOperation` | repo, Ok, JsonDefaults, JsonSerializer | repo |
| 2976 | `public RegistryLoginAsync` | `RegistryOperation` | options, Fail, RegistryCredentialConfigStore, RegistryCredentialStoreException, SecureRegistryCredentialStore, credential store | call |
| 3004 | `public RegistryLogoutAsync` | `RegistryOperation` | options, Fail, RegistryCredentialConfigStore, RegistryCredentialStoreException, SecureRegistryCredentialStore, credential store | call |
| 3069 | `public RepoIndexAsync (path, URL, token)` | `RepositoryOperation` | RepoIndexAsync (request) | call |
| 3081 | `public RepoIndexAsync (path, URL, token, merge path)` | `RepositoryOperation` | RepoIndexAsync (request) | call |
| 3096 | `public RepoIndexAsync (request)` | `RepositoryOperation` | options, Ok, HelmRepoIndexer | call |
| 3119 | `public RepoUpdateAsync` | `RepositoryOperation` | repo, Ok | repo |
| 3142 | `public SearchHubAsync` | `HubSearchOperation` | SharedHttpClient, Ok, Fail | borrow shared HTTP client |
| 3228 | `public EnvAsync` | `EnvironmentOperation` | Ok, environment | call |
| 3241 | `public DependencyBuildAsync (convenience)` | `DependencyOperation` | DependencyBuildAsync (request) | call |
| 3255 | `public DependencyBuildAsync (request)` | `DependencyOperation` | options, Ok, Fail, repo, ResolveVendoredDependencyAsync, VerifyDependencyArchiveDigestAsync, InstallStagedDependencyArchivesAsync, HelmDependencyLock, HelmDependencyLockFile, Directory, HelmRepositoryOptions, HelmDependencySource, File | repo + staging dir |
| 3424 | `private VerifyDependencyArchiveDigestAsync` | `DependencyOperation` | File, SHA-256 | close archive |
| 3454 | `private ResolveVendoredDependencyAsync` | `DependencyOperation` | HelmChart, HelmChartArchiveLimits, Directory, HelmChartLoader, HelmChartVersionResolver | call |
| 3492 | `public DependencyListAsync (convenience)` | `DependencyOperation` | DependencyListAsync (request) | call |
| 3504 | `public DependencyListAsync (request)` | `DependencyOperation` | options, LoadChartAsync, Ok, HelmDependencyStatusInspector | call |

## Multi-stage members

Long rows above use these expanded dependency lists. Helpers are identified by name in the same table.

- **Stream (182):** `ValidateUpgradeRequest`, options, `ValidateServerSideApplyOption`, timeout and linked sources, `ResolveChartPathAsync`, `LoadChartAsync`, `KubeVersionValidator`, `CombineValuesFiles`, `HelmValues`. Dry run uses `HelmTemplateRenderer` and optional post-renderer. Live execution also takes kube, `HelmReleaseStore`, `LoadReleaseHistoryForUpgradeInstallAsync`, `HasActivePendingOperation`, `ResolveReleaseRenderState`, `ResolveUpgradeOverrides`; renders and post-renders. It uses `KubernetesManifestApplier`, `HelmYaml`, `HelmHookExecutor`, `HelmHookEvent`, `HelmReleaseRecord`, `HelmV3ReleaseCodec`, `ToReleaseHook`, `ResolveReleaseLabels`, `StreamWithFailureHandlingAsync`, `ResolvePreviousManifestForUpgrade`, `GetSuccessfullyAppliedManifest`, `KubernetesResourceWaiter`, `WithHookExecution`, `PersistFailedLifecycleAsync`, `SupersedeDeployedReleasesAsync` and `PruneOldReleasesAsync`.
- **Failure (762):** borrowed store, attempted record, applier, request and history. Uses `ResolvePreviousManifestForUpgrade`, `GetAttemptedOnlyManifestAsync`, `MergeAppliedManifests`, the manifest overload of `RemoveCleanedDocuments`, `GetSuccessfullyDeletedManifest`, `ConvertRestorationApiVersions`, `ComposeAtomicRestorationBaseline` and `GetSuccessfullyAppliedManifest`.
- **Uninstall (1396) and rollback (1609):** options, `ValidateServerSideApplyOption`, timeout and linked sources, kube, `HelmReleaseStore`, `HasActivePendingOperation`, `ResolveStoredManifest`, `HelmHookExecutor`, `HelmHookEvent`, `KubernetesManifestApplier`, `GetAttemptedOnlyManifestAsync`, `FilterManifestForDeletion`, `KubernetesResourceWaiter`, `WithHookExecution`, `Ok` and `Fail`. Uninstall also uses `PersistHookExecutionAsync` and `AppendManifestDocuments`. Rollback also uses `ValidateRollbackRequest`, `HelmReleaseRecord`, `ResolveReleaseLabels`, `ToReleaseHook`, `PersistFailedRollbackAsync`, `GetSuccessfullyAppliedManifest`, `GetSuccessfullyDeletedManifest`, `SupersedeDeployedReleasesAsync` and `PruneOldReleasesAsync`.
- **OCI push (2739):** options, `OciChartReference`, local files, `HelmChartPackager`, `HelmChartLoader`, `ReadBoundedPushFileAsync`, `OciChartContentValidator`, `BuildHelmOciConfigBytes`, `OciRegistryClient`, configured transport and credentials, `Ok` and `Fail`. The operation owns temporary packaging, not the caller's archive or credential store.
