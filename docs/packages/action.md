# HelmSharp.Action

`HelmSharp.Action` is the application-facing package for Helm-style operations. Install it for an API, worker, operator, or CLI that owns more than manifest text.

```powershell
dotnet add package HelmSharp.Action --version 2.2.0
```

It brings in the chart, renderer, Kubernetes, release, repository, registry, storage, and post-renderer layers. Use `HelmSharp.Chart` plus `HelmSharp.Engine` instead when an application only renders YAML.

Set `PostRenderer` on `HelmTemplateRequest` or `HelmUpgradeInstallRequest` to transform rendered YAML using an `IPostRenderer`. Templates and hooks are passed together, as in Helm 4's default strategy; chart CRDs and notes are not included. Template and dry-run output uses the transformed YAML, while install and upgrade apply and store it in the release revision. Renderer failures and cancellation stop the operation before resources are changed.

Set `HelmTemplateRequest.IncludeCRDs` to include static YAML files from `crds/` in the root chart and enabled dependencies. They precede the rendered templates and do not pass through the post-renderer. Directory export keeps each CRD file intact and uses the library's existing flat output naming. The default remains false; templates that generate CRDs are unaffected.

## The entry point

`HelmClient` implements `IHelmClient` and accepts an `IHelmOptionsProvider`. Keep product defaults—namespace, field manager, and timeout—in that provider. `TemplateAsync` takes target capabilities from `HelmTemplateRequest.KubeVersion` and `ApiVersions`, so set those fields on each rendering request. These command methods return `CommandResult`, so callers can handle output and errors without parsing exceptions into a command-line shape.

| Operation | Request or method | Read first |
| --- | --- | --- |
| Render a chart | `TemplateAsync(HelmTemplateRequest)` | [Render a chart](../guide/first-render.md) |
| Install or upgrade | `UpgradeInstallAsync(HelmUpgradeInstallRequest)` | [Release workflow](../guide/release-workflows.md) |
| Roll back or uninstall | `RollbackAsync`, `UninstallAsync` | [Release workflow](../guide/release-workflows.md) |
| Inspect a stored release | `StatusAsync`, `HistoryAsync`, `GetManifestAsync`, `GetValuesAsync` | [Release workflow](../guide/release-workflows.md) |
| Package, index, pull, or resolve dependencies | Request-object methods such as `PackageAsync` and `DependencyBuildAsync` | [Chart delivery](../guide/chart-distribution.md) |

Inspection reads stored revisions; it does not re-render today's version of a chart. Revision `0` selects the latest stored record, including a retained uninstall. `ListReleasesAsync` lists deployed revisions and supports comma-separated exact `key=value` label selectors.

## Typed release inspection {#typed-release-inspection}

In 2.2.0, create `new HelmReleaseInspection(optionsProvider)` with your existing `IHelmOptionsProvider`. It uses the built-in client's configuration and read-only store. It does not adapt a third-party `IHelmClient`. Use a nonempty release name valid as a Kubernetes label value. Keep the original methods if you need their command output.

**Status endpoint.** Replace `StatusAsync` and JSON parsing with one `StatusResultAsync` call. Authorize the release and namespace first, then return only the fields your caller needs. A successful read can describe a failed or uninstalled revision.

<<< @/snippets/HelmSharp.DocsSnippets/ReleaseInspectionExamples.cs#status{csharp}

**Automation.** Use `GetValuesResultAsync` instead of `GetValuesRevisionAsync`. Pass a revision to pin the read or zero for the highest stored revision. If an older record lacks computed values, rebuilding them from stored defaults and user values succeeds with a `release.values_reconstructed` warning.

<<< @/snippets/HelmSharp.DocsSnippets/ReleaseInspectionExamples.cs#values{csharp}

`ListReleasesResultAsync` filters by label before applying a positive limit. `HistoryResultAsync` includes failed attempts. An empty list is a successful result; missing releases and revisions return `release.not_found` and `release.revision_missing` respectively. An unreadable stored record returns `storage.read`. Caller cancellation still throws `OperationCanceledException`.

`GetManifestResultAsync` never re-renders. Absent notes and hooks produce null `Notes` from `GetNotesResultAsync` and an empty collection from `GetHooksResultAsync`. `GetAllResultAsync` reads metadata, manifest and user values from one revision in one call. Payloads can contain sensitive data. Do not log the whole result or forward it to unauthorized callers. See the [inspection payloads](../concepts/operation-results.md#release-inspection).

## Typed rendering and chart inspection {#typed-rendering}

Available from `2.2.0`. The [operation map](../concepts/operation-results.md) lists all ten payloads.

Use `HelmRenderOperations` for these ten operations. Replace the command suffix `Async` with `ResultAsync`. This is a separate service, not a new requirement on `IHelmClient`. Only diff reads release history. All ten report `HelmClusterMutation.None`; that does not rule out a chart download or a caller-supplied post-renderer.

```csharp
using HelmSharp.Action;

static async Task<string?> PreviewAsync(
    IHelmOptionsProvider options, string chartPath, CancellationToken cancellationToken)
{
    var operations = new HelmRenderOperations(options);
    var result = await operations.TemplateResultAsync(
        new HelmTemplateRequest { Chart = chartPath, ReleaseName = "preview" }, cancellationToken);
    if (!result.Succeeded)
    {
        // Select diagnostics, not the submitted values or exception messages.
        foreach (var finding in result.Diagnostics)
            Console.Error.WriteLine($"{finding.Operation}: {finding.Code}");
        return null;
    }
    return result.Value!.Manifest; // Deliver only to an authorized caller.
}
```

- Template and diff need a nonblank chart and release name. Diff requires a nonblank resolved namespace and an explicit name valid as a Kubernetes label value. It returns null for `CurrentManifest` when nothing is deployed. `ProposedManifest` still uses the next revision after the entire history.
- `TemplateResultAsync` returns post-rendered YAML. A nonblank `OutputDir` produces `validation.unsupported` before any reads or writes. Use `TemplateAsync` for file export. `TemplateWithNotesResultAsync` loads a local path and ignores the output directory like its command counterpart. `Notes` is separate from the transformed manifest and null when empty.
- Lint warnings allow success. Errors leave the payload absent. Chart inspection returns original defaults, ordered CRD documents and template text by path. Missing README text is null, even though the command prints a placeholder. A packaged chart's root README is available to the typed reader.
- `CreateAsync` and `EnvAsync` stay command-only: scaffolding returns a confirmation and environment output is for display. Neither is a typed query. Never log the whole result; even metadata can contain private references.

## Typed installation and upgrade {#typed-deployment}

In 2.2.0, use `HelmClient.UpgradeInstallResultAsync` on the built-in client. Existing `IHelmClient` implementations need no new member. Authorize the target and trust the chart first. Choose **one** entry point: the command, the stream and the typed method share the same lifecycle. Never deploy again to obtain a result.

<<< @/snippets/HelmSharp.DocsSnippets/DeploymentExample.cs#deploy{csharp}

- On success, `Value` identifies the release, namespace, revision and whether it was an upgrade. A preview has `IsDryRun` set and reports the requested revision without reading cluster history or writing a release. The typed method requires a nonempty label value for the release name, a nonblank namespace, a positive timeout and a positive preview revision.
- On failure, `Value` is null. An active pending revision yields `release.pending` and `None`; its diagnostic revision belongs to the competing operation. `AttemptedRevision` identifies this attempt's target. `PersistedRevision` confirms a save, which can be a **failed** record. Successful compensation never turns failure into success.
- Check observed writes and recovery, not the `Atomic` flag. A rejected optional CRD request yields a `kube.crd_skipped` warning. An unconfirmed one yields `kube.unconfirmed`, even if the release was saved. Reconcile history and resources before retrying after `Partial`, `Unknown` or cancellation after dispatch. Caller cancellation throws without a receipt.

## Typed rollback and uninstall {#typed-lifecycle}

In 2.2.0, replace the corresponding command with **one** call on the built-in `HelmClient`. Both methods run the existing lifecycle, including configured hooks. Authorize the release and trust its stored content first. Neither method is a preview. They add no requirements to `IHelmClient`.

**Rollback.** Revision zero selects the previous non-uninstalled revision. Set `Wait = false` to match the short command overload; the request default is true.

<<< @/snippets/HelmSharp.DocsSnippets/LifecycleExamples.cs#rollback{csharp}

A successful rollback reports both the selected source and the new deployed revision. On failure, the primary diagnostic identifies the selected source when known. `Evidence.AttemptedRevision` is the intended new number. `release.revision_conflict` means another reservation won. A persisted revision may still be pending or failed. `Recovery = Succeeded` means the owned pending reservation was marked failed and its failure metadata saved. **It does not mean any resource was restored.**

**Uninstall.** The default purges history. This example instead keeps history and waits for deletion. A subsequent uninstall without `KeepHistory` can purge a previously retained history without repeating the resource phase (`HistoryOnly`).

<<< @/snippets/HelmSharp.DocsSnippets/LifecycleExamples.cs#remove{csharp}

- `DeletedCount` counts acknowledged manifest deletes, not completed garbage collection. `AlreadyAbsentCount` counts idempotent not-found responses and `RetainedCount` counts keep-policy skips. `PurgedRevisionCount` is separate. A successful retained uninstall reports `TombstoneRevision`. If that write failed, `PersistedRevision` may identify only a superseded revision or a hook metadata save.
- On failure `Value` is absent. Read ordered `Evidence.Steps`: cleanup entries are indexed by observed order, `NotRun` denotes a kept entry, `Succeeded` includes already-absent resources, and indexed `Save` successes denote purged records. Partial cleanup and unacknowledged writes are different: `Unknown` takes precedence over `Partial`.
- Both methods validate the release label and effective namespace before mutation. Rollback and waiting uninstalls require a positive timeout. Without a wait, a zero or negative uninstall timeout disables the operation timer; hooks still use the configured fallback. Caller cancellation throws without a receipt. Reconcile history and resources before retrying after possible writes.

## Typed release tests {#typed-release-tests}

`HelmReleaseTestOperations` is available from `2.2.0`. Authorize the release first and run only trusted hooks: they can create or delete resources and update release storage. Call `TestResultAsync` **instead of** `TestAsync`, not in addition to it. Use a positive timeout.

<<< @/snippets/HelmSharp.DocsSnippets/ReleaseTestExample.cs#test{csharp}

- The latest deployed revision is selected. No deployed revision returns `release.not_found`. No tests means success, empty `Value.Tests` and no cluster writes. After all tests pass and metadata is saved, the payload includes hook names, kinds and timestamps in execution order. Keep names out of public logs.
- Read the `Test` steps in `Evidence.Steps` by zero-based index in weight/name/kind/path order. An ordinary failure lets later tests run. The operation deadline records `TimedOut` and leaves later tests `NotRun`. On failure the steps survive even though `Value` is null. Only a confirmed hook metadata save sets `PersistedRevision`. Caller cancellation still attempts finalization and then throws. Check history and cluster state before retrying.
- Neither entry point reads pod logs. Requesting `showLogs: true` on the typed method yields a `test.logs_unavailable` warning. The execution log excludes hook names, raw output and exception text. Legacy `TestAsync` keeps its command text and ignores `showLogs` as before.

## Typed chart distribution and dependencies {#typed-distribution}

`HelmDistributionOperations` is available from `2.2.0`. Replace `Async` with `ResultAsync` for the eleven [mapped signatures](../concepts/operation-results.md). Call one surface, not both: a second call repeats the work.

<<< @/snippets/HelmSharp.DocsSnippets/DistributionExample.cs#package{csharp}

- Packaging returns the actual archive path, name and effective version. If `DependencyUpdate` is requested, a failed update stops packaging. The typed method rejects `SkipSchemaValidation = true` before doing any work.
- Pull returns the local path and, when known, an indexed `name:version` or the actual OCI tag or digest selector. Direct archive URLs and local paths have no resolved selector. Push supports OCI only. The reference, manifest digest and digest-pinned reference in `OciChartPushResult` require a registry acknowledgement.
- Dependency status and warnings are separate. `IncludeDiagnostics = false` suppresses `dependency.attention`. With no declarations, list, update and build succeed with `dependency.none` and no archive or lock commit. Build validates `Chart.lock` first and never rewrites it. Build and update distinguish observed versions from locked constraints and report written, retained and deleted archives by final path. Update also reports whether it rewrote the lock.
- Authorize payloads separately. Do not log a whole result containing paths. `ClusterMutation.None` rules out Kubernetes writes, not local or registry effects. Caller cancellation throws. After cancellation or failure, check the destination before retrying.

## Read-only repository queries {#typed-repository-queries}

`HelmRepositoryQueries` is available from `2.2.0`. Use `new HelmRepositoryQueries()` for Helm locations or supply an application-controlled configuration file path and index cache directory. If the file is absent, the cache can supply a legacy `repositories.json`. Specifying just a configuration file disables fallback to the ambient catalog. Never take those paths from an HTTP request.

**HTTP endpoint.** Authorize the caller for this catalog first. Use `RepoListResultAsync` to read names and HTTP(S) origins, then return only the required fields. An origin contains the scheme, host and non-default port, not a fetch URL. Unavailable origins are null. Check `repository.omitted` when names or origins were omitted.

<<< @/snippets/HelmSharp.DocsSnippets/RepositoryQueryExamples.cs#http{csharp}

**Release service.** `SearchRepoResultAsync` matches chart names or descriptions against cached indexes and selects stable versions. Partial cache availability produces `repository.cache_skipped`; no readable indexes or no usable repositories is an error. This example requires an exact match and no warnings. Stop the release if no version was confirmed.

<<< @/snippets/HelmSharp.DocsSnippets/RepositoryQueryExamples.cs#release{csharp}

Only `SearchHubResultAsync` contacts a service. It returns up to twenty package names, versions and optional repository names in service order. HTTP 401 and 403 yield `hub.denied`. A known HTTP timeout yields `operation.timeout`. Query identities allow letters, digits and `._-+`. `VersionResultAsync` returns the HelmSharp product version. Caller cancellation throws.

Direct URL searches write an index, so typed search rejects any explicit `repoUrl`. Keep using the command API for that mode, repository changes, index generation, refresh, registry login/logout and environment display.

## Request only the operations you use

The following interfaces are available from `2.2.0`. The built-in `HelmClient` implements these interfaces alongside `IHelmClient`. Existing clients and callers need no changes. These contracts narrow the dependency in your code, not the package dependencies.

A renderer needs no release history. Pass an `IHelmRenderer` for templates with or without notes. Ask for `IHelmReleaseDiff` separately when comparing a chart with a deployed release: diff reads cluster history.

<<< @/snippets/HelmSharp.DocsSnippets/ClientCapabilities.cs#render-only{csharp}

Use `IHelmReleaseClient` for install, upgrade, uninstall, non-waiting rollback and test hooks. This example requests a dry run. Use `IHelmReleaseReader` for read-only inspection.

<<< @/snippets/HelmSharp.DocsSnippets/ClientCapabilities.cs#release-only{csharp}

For a custom provider, check revision status, revision values and rollback with options independently. An `IHelmClient` alone does not guarantee those operations. In this example, null means the provider does not advertise revision status. A failed lookup still returns its own result or throws.

<<< @/snippets/HelmSharp.DocsSnippets/ClientCapabilities.cs#optional-status{csharp}

Use the same check for `IHelmRevisionValuesReader` and `IHelmRollbackRequestClient`. Do not substitute the latest values or silently drop rollback options. The [capability map](../concepts/helm-client-capabilities.md) lists the exact overloads.

### Charts and dependencies

Use `IHelmDependencyClient` to list, build or update dependencies. For optional linting and inspection, check for `IHelmChartClient` before calling it. In this example, `null` means that the provider does not advertise inspection, not that the chart is missing.

<<< @/snippets/HelmSharp.DocsSnippets/ClientCapabilities.cs#chart-dependencies{csharp}

Request `IHelmChartCreator` for scaffolding and `IHelmChartDistributionClient` for packaging and pulling. Neither implies that the client can push. Check for `IHelmChartPublisher` separately, even if the client manages registry credentials.

If a legacy provider is known to support **every** operation in a contract, bind it explicitly at startup. For example, `HelmChartAdapters.ForInspection(legacy)` exposes inspection alone. The other factories are `ForCreation`, `ForDistribution`, `ForPublication` and `ForDependencies`. They borrow the client and forward calls without probing support. Register only known capabilities and keep the client's original lifetime.

### Repositories, registries and search

Use `IHelmRepositoryClient` to manage repositories, build indexes and search repository data. Searching Artifact Hub is a separate network operation. Check for `IHelmHubSearch` before offering it. Here `null` means the provider does not advertise Hub search; a failed `CommandResult` means the search ran but failed.

<<< @/snippets/HelmSharp.DocsSnippets/ClientCapabilities.cs#repository-hub{csharp}

Use `IHelmMetadataClient` for version and environment information. `IHelmRegistryClient` manages stored credentials. A successful login does not verify registry access. Neither repository nor registry support guarantees OCI transfers. Check for `IHelmChartDistributionClient` to pull and `IHelmChartPublisher` to push.

For a legacy provider known to implement **every** operation in a contract, use the matching `HelmServiceAdapters` factory: `ForRepositories`, `ForRegistry`, `ForMetadata` or `ForHubSearch`. An adapter borrows the client and exposes only that contract. It does not discover capabilities or change the client's type.

## Migrate to scoped client registration

In 2.2.0, `HelmSharp.Action` references `Microsoft.Extensions.DependencyInjection.Abstractions` 8.0.2. Use your host's container and import `HelmSharp.Action` and `Microsoft.Extensions.DependencyInjection`. Direct construction still works; registration is optional.

**Built-in client.** Keep your `IHelmOptionsProvider` registration, typically scoped. At startup, call the following method on the host's service collection. A single existing `AddScoped<IHelmClient, HelmClient>()` or `AddScoped<HelmClient>()` registration can stay in place.

<<< @/snippets/HelmSharp.DocsSnippets/ClientRegistration.cs#register-previews{csharp}

Resolve the consumers in a request or job scope, not from the root container. In that scope, the concrete client, `IHelmClient` and all 16 default capabilities refer to the same instance. The next scope gets a new client. Existing capability overrides and keyed registrations are preserved. Each operation uses its own request and cancellation token; neither consumer takes a service provider.

<<< @/snippets/HelmSharp.DocsSnippets/ClientRegistration.cs#preview-consumers{csharp}

**Custom client.** Register the client first. If the unkeyed client registration uses a custom implementation, factory, instance or non-scoped lifetime, or there are multiple client registrations, `AddHelmClientCapabilities()` adds nothing. This avoids creating a second client, probing unsupported operations or changing who owns a disposable provider.

Bind only known capabilities at startup. For example, for a scoped legacy client that implements Hub search, import `Microsoft.Extensions.DependencyInjection.Extensions` and register this non-owning adapter. Leave it out when support is unknown. Consumers that require Hub search take `IHelmHubSearch`; optional callers check the binding separately. The wrapped client's type does not change.

<<< @/snippets/HelmSharp.DocsSnippets/ClientRegistration.cs#register-hub{csharp}

## Important lifecycle constraints

Use dry run for review. Install, upgrade, rollback, and retained uninstalls leave Secret-backed lifecycle evidence for later inspection; a default uninstall purges its history. Successful upgrades and rollbacks supersede the prior deployed revision. Once a lifecycle record has been constructed and persistence handling is active, a failure retains a failed revision; validation, chart loading or rendering, client/history initialization, and namespace-creation failures can occur earlier and leave no revision. Unsupported options fail before cluster mutation rather than being silently ignored.

Traditional HTTP repositories and local dependencies are supported. Full OCI authentication and every Helm CLI switch are not `2.2.0` guarantees; check [Compatibility](../helm-compatibility.md) for the current boundary.

## Plugin names and storage boundaries

`HelmPluginManager` treats its configured plugin directory as a security boundary. Pass a single portable plugin name, not a path: names may contain ASCII letters, digits, dots, underscores, and hyphens, and must begin and end with a letter or digit. Absolute paths, directory separators, `.` and `..`, whitespace, Windows device names such as `CON` or `NUL`, and linked plugin directories are rejected by install, uninstall, and run operations.

### Trusted plugin sources

**A plugin runs with the host process's OS privileges.** `RunAsync` is not a sandbox. Neither HTTPS nor a pinned download makes code safe to run. Never let untrusted tenants install or run plugins through a service API. If a service must handle untrusted code, isolate it in an external sandbox. Keep the source tree and plugin root under trusted control.

The original constructor continues to accept trusted local directories. Remote URLs require HTTPS by default. To pin a release, obtain its SHA-256 independently from a trusted source. Configure one manager per pinned artifact:

```csharp
var plugins = new HelmPluginManager(pluginDirectory, new HelmPluginInstallOptions
{
    AllowedHosts = ["packages.example.org"],
    IsRemoteSourceAllowed = uri => uri.IsDefaultPort && uri.AbsolutePath == "/releases/demo.zip",
    ExpectedSha256 = trustedReleaseSha256,
    RequireSha256 = true
});
await plugins.InstallAsync("demo", "https://packages.example.org/releases/demo.zip", ct);
```

Installation writes the payload and `plugin.json` in a unique sibling directory. `List` skips it and `RunAsync` cannot select it. A single rename publishes the complete directory without replacing an existing installation. Use a filesystem that supports atomic same-directory renames. A successful rename commits the install; later cancellation does not undo it.

Before publication, a failed write or cancellation triggers cleanup of that install's staging directory only. A crash or an OS error during cleanup can leave an unlisted staging directory. Wait for active installs to finish before inspecting leftovers. Existing plugin names and metadata need no migration.

- The manager snapshots exact, case-insensitive ASCII host names (no ports or wildcards). A null list accepts any host; an empty list denies all. The predicate can further restrict each resolved URI, including up to five redirects. Use trusted URLs without credentials or fragments.
- Prefer moving HTTP sources to HTTPS. `AllowInsecureHttp` explicitly permits an initial HTTP URL without confidentiality or integrity. An HTTPS request cannot redirect to HTTP. A custom `HttpMessageHandler` is caller-owned and trusted: use a single-hop anonymous handler with TLS validation, no automatic redirects, no cookies and no credentials.
- Supply 64 hexadecimal digits, optionally prefixed with `sha256:`. A supplied pin is always checked. `RequireSha256` rejects a missing pin at construction, even if a verifier is configured. Without either setting, no digest is required.
- The pin covers the complete final response body, before extraction or text decoding. A match establishes only that these bytes match the trusted digest. It says nothing about publisher identity, archive safety, later modifications or whether the code is safe to run.
- `VerifyContentAsync` can apply a host-defined check to a private copy of the bytes after any digest matches. Returning false, throwing or cancelling stops installation. A verified script is written byte for byte. Without a pin or verifier the previous text-to-UTF-8 conversion remains.
- For a plain script, use a non-archive URL such as `/releases/demo.sh`. If an older source served text from a `.zip` URL, change the original URL and any path allowlist. A mismatched archive is rejected, never installed as a script.
- Match the original URL extension to the download: `.zip` for ZIP or `.tgz` / `.tar.gz` for one gzip-compressed tar. Do not rename ZIP to `.tgz`. Archive signatures must match the declared format. Keep names relative, with ordinary files and directories only. Links, special entries, conflicting paths and a top-level `plugin.json` are rejected. The manager owns that metadata file.
- Extraction preserves subdirectories, not archive permission bits. It never runs setup commands. Limits are 32 MiB downloaded, 16 MiB per file, 64 MiB expanded (including tar headers and padding), 1,024 entries including tar metadata, 32 path components and a 200:1 expansion ratio. An invalid archive is rejected before any entry is written.
- Local paths require `AllowLocalDirectories` when using explicit options. A digest or verifier always disables local paths: directories have no single response body to verify. Use a separate manager for trusted, existing directories without links or reparse points. Windows copies local file contents without inheriting read-only attributes so a failed installation can be removed.

`RegistryLoginAsync` and `RegistryLogoutAsync` normalize registry hosts, persist secrets through `HelmExecutionOptions.RegistryCredentialStore` (defaulting to `SecureRegistryCredentialStore`), and atomically update secret-free metadata in `HelmExecutionOptions.RegistryConfigPath` without writing plaintext passwords or base64 `auth`. See [HelmSharp.Registry](registry.md) for supported OS providers, fallback opt-in, and config boundaries.

For all public members, use the [generated Action API](../api/generated/action.md).
