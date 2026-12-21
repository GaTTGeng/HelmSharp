# Changelog

All notable changes to HelmSharp will be documented in this file.

HelmSharp 2.x follows the [versioning and compatibility policy](docs/versioning.md).

## [Unreleased]

## [2.3.0] - 2026-12-21

### Deprecated

- .NET 8 and .NET 9 package assets remain available in 2.3.0. They are planned for removal in a later major release, no earlier than 14 days after publication of the immediately preceding stable version and only if there is no known blocking regression. See the [migration notice](docs/guide/installation.md#net-8-and-net-9-deprecation-notice).

### Compatibility

- All nine packages retain their `net8.0`, `net9.0`, and `net10.0` targets. We recommend moving applications, CI and runtime images to .NET 10. If you cannot retarget yet, keep all HelmSharp packages on the same compatible 2.x version. Package compatibility does not extend Microsoft's runtime security servicing.

## [2.2.0] - 2026-12-14

Use the same version for all HelmSharp packages in your application. The new capability interfaces, typed results and values overload are optional. Existing `IHelmClient` implementations need no new members. The persisted release format is unchanged.

### Changed

- **Plugin installation (2.x security exception):** `HelmPluginManager.InstallAsync` requires HTTPS by default and checks every destination (up to five redirects). Move HTTP sources to HTTPS and remove embedded credentials and fragments. `AllowInsecureHttp` explicitly permits an initial HTTP request without transport protection. HTTPS cannot redirect to HTTP. The original constructor still accepts trusted local directories. Replace links with regular files. With explicit [`HelmPluginInstallOptions`](docs/packages/action.md#trusted-plugin-sources), opt into local sources separately. Existing plugins and metadata need no migration. Downgrading removes the new source and archive checks (#327).
- The same exception applies to mismatched plugin formats. Put the correct extension on the original URL, not just the final redirect. Use a non-archive URL such as `demo.sh` for plain scripts previously served at a `.zip` URL and update path allowlists. A mismatch stops installation; there is no fallback to a script (#329).
- Check the whole chart `kubeVersion` range before upgrade/install, including upper bounds that could previously be ignored. Direct `KubeVersionValidator` calls now distinguish prereleases from stable versions. Review compound ranges before upgrading; use a lower bound such as `>=1.22.0-0` to include prereleases in direct checks. A partial bound such as `>1.30` excludes the entire minor; use `>1.30.0` to include later patches. Install and upgrade compare the numeric cluster version, as in Helm CLI v4.2.2. See the [compatibility notes](docs/helm-compatibility.md#chart-kubeversion-checks) (#150).

### Added

- Support Sprig’s `all` and `any` in templates. Both evaluate every argument and treat nonempty strings, including `"false"`, as present (#338).
- Support `add1f`, `addf`, `subf`, `mulf`, `divf`, `maxf` and `minf` in templates. Pipelines supply the last operand, and division by zero stops rendering (#342).
- Support `regexQuoteMeta`, `mustRegexFind`, `mustRegexFindAll`, `mustRegexMatch`, `mustRegexReplaceAll` and `mustRegexSplit`. Strict calls report invalid patterns and use the final pipeline argument for the input, replacement or limit. See the [matching limits](docs/template-function-compatibility.md) (#344).
- Support `osBase`, `osClean`, `osDir`, `osExt` and `osIsAbs` in templates. These helpers use the [renderer host’s path rules](docs/template-function-compatibility.md) without accessing the filesystem. Existing unprefixed helpers are unchanged (#346).
- Support Sprig’s `biggest` in direct and pipeline calls. It compares signed 64-bit integers without changing the managed `max` helper’s floating-point behavior (#341).
- Support `seq` and `toStrings` in direct and pipeline calls. Both helpers fail rendering above the documented item limits instead of truncating the result (#340).
- Support `chunk`, `mustChunk`, `mustFirst`, `mustInitial`, `mustLast`, `mustRest` and `mustSlice` in templates. A new slice cannot extend beyond the current slice’s visible elements (#339).
- Add `fromJsonArray`, `fromYamlArray`, `mustFromJson`, `mustToPrettyJson` and `mustToRawJson` to the managed renderer. The array helpers return a one-item diagnostic list for invalid data; the strict JSON helpers fail rendering on conversion errors (#349).
- Support `toYamlPretty` in direct and pipeline calls, with two-space list indentation and an empty result on encoding failure. Existing `toYaml` output is unchanged (#351).
- Support `fromToml` and `toToml` in managed templates. Engine uses Tomlyn 2.11.2 for bounded, in-memory decoding. See [TOML limits and differences](docs/template-function-compatibility.md#helm-only-additions) before migrating charts (#350).
- Add an opt-in `HelmSharp.Engine` activity for manifest rendering. It reports the outcome without attaching chart data or exception details (#415).
- Trace chart version selection in a loaded repository index with the opt-in `HelmSharp.Repo` activity source. The span excludes network requests, chart metadata and exception details (#415).
- Support `abbrevboth` and `splitn` in direct and pipeline calls, with UTF-8 byte offsets for abbreviation and bounded splitting into numbered fields. See the [template compatibility matrix](docs/template-function-compatibility.md) (#343).
- Compare 60 text, regex, path, URL, JSON, encoding and digest helpers with Helm CLI v4.2.2 in both direct and pipeline calls. Keep 34 observed differences separate from matching cases (#359).
- Exercise 34 numeric, semantic version and Go template helpers against Helm CLI v4.2.2. Record differing results and rejected calls separately from matching cases (#361).
- Compare 51 collection, default, reflection and merge helpers with Helm CLI v4.2.2. Track ten observed differences separately from matching cases without changing the renderer (#360).
- Add seven independent rendering and release interfaces to `HelmSharp.Action`. Use `IHelmRenderer` for templates or `IHelmReleaseClient` for lifecycle operations. Check for revision status, revision values and rollback options separately on custom providers. Existing `IHelmClient` implementations remain supported (#299).
- Expose chart inspection, creation, packaging and pulling, OCI publication and dependency operations through five independent interfaces in `HelmSharp.Action`. Use `HelmChartAdapters` to opt known legacy providers into specific contracts without changing `IHelmClient` (#300).
- Expose repository operations, registry credential management, product metadata and Artifact Hub search as four independent `HelmSharp.Action` interfaces. Bind known legacy providers with `HelmServiceAdapters`. Registry login does not imply OCI transfer support (#301).
- Add opt-in `AddHelmClientCapabilities()` registration for a shared scoped client in `HelmSharp.Action`, with a new dependency on `Microsoft.Extensions.DependencyInjection.Abstractions` 8.0.2. Existing custom clients retain their own bindings and lifetimes (#302).
- Add `HelmValuesOptions` and an additive `HelmValues.BuildAsync` overload with per-call snapshots, validated override paths and source-specific errors. Both existing overloads and their merge behavior remain supported (#304).
- Add typed operation results, catalog-based diagnostics and structured evidence of cluster writes to `HelmSharp.Action`. Existing command methods and output are unchanged (#294).
- Add [typed release inspection](docs/packages/action.md#typed-release-inspection) through `HelmReleaseInspection`. Read stored revisions without parsing command output; existing `IHelmClient` methods and text are unchanged (#295).
- Add [typed rendering and chart inspection](docs/packages/action.md#typed-rendering) through `HelmRenderOperations`. Read manifests, notes, comparisons, lint findings and chart contents separately from command output (#296).
- Add [typed release tests](docs/packages/action.md#typed-release-tests) through `HelmReleaseTestOperations`. Inspect each test outcome and metadata save separately without parsing command output or collecting pod logs (#366).
- Add [typed install and upgrade results](docs/packages/action.md#typed-deployment) to the built-in `HelmClient`. Inspect the selected revision, confirmed writes and recovery separately without replaying a deployment (#364).
- Add [typed rollback and uninstall results](docs/packages/action.md#typed-lifecycle) on `HelmClient`. Distinguish a rollback target from its new revision and acknowledged deletes from retained resources, missing resources and history cleanup (#365).
- Add [typed chart distribution and dependency results](docs/packages/action.md#typed-distribution) through `HelmDistributionOperations`. Get package paths, download selectors, acknowledged OCI digests and dependency outcomes without parsing command text (#367).
- Add [read-only repository queries](docs/packages/action.md#typed-repository-queries) through `HelmRepositoryQueries`. Read repository names and origins, cached chart matches, Artifact Hub package identities and the HelmSharp version without parsing command output (#368).
- Add a test-only function ownership manifest and named Helm CLI v4.2.2 parity probes for `substr` and `uuidv4` (#357).
- Support `toDate`, `mustToDate`, `htmlDate`, `htmlDateInZone` and `ago` in the managed renderer, including date parsing with Go reference layouts (#348).
- Support elapsed time adjustments with `dateModify`, `date_modify`, `mustDateModify` and `must_date_modify`, plus the `date_in_zone` alias for formatting in a time zone (#347).
- Install remote ZIP plugins using a `.zip` URL. Previous versions treated that suffix as a script rather than extracting the archive (#329).
- Pin remote plugins with `HelmPluginInstallOptions.ExpectedSha256`. Set `RequireSha256` to reject missing pins or supply `VerifyContentAsync` for an additional host check. Verification runs before installation and preserves the exact downloaded script bytes. [Plugin integrity](docs/packages/action.md#trusted-plugin-sources) (#328).

### Fixed

- Parse string operands of `int`, `int64`, `add1` and the integer math helpers using Helm’s signed base prefixes. Use `"10"` for decimal ten: `"010"` now means eight, as in Helm CLI v4.2.2. Invalid or out-of-range strings convert to zero. `atoi` and `toDecimal` keep their existing bases (#383).
- Publish plugin files and metadata together after a successful install. Failed or cancelled writes no longer expose a partial plugin to `List` or `RunAsync`. Existing installs are not replaced. See [trusted sources and the external sandbox requirement](docs/packages/action.md#trusted-plugin-sources) (#330).
- Extract `.tgz` and `.tar.gz` plugin downloads as gzip-compressed tar, not ZIP. If you renamed a ZIP to `.tgz`, serve it as `.zip` instead. [Extraction limits and entry rules](docs/packages/action.md#trusted-plugin-sources) apply before writing files (#329).
- Preserve leading and trailing whitespace from named templates and apply trim markers to source text, matching Helm CLI v4.2.2. Charts that relied on implicit trimming can use `include "name" . | trim` (#358).
- Preserve percent-encoded non-UTF-8 bytes through `urlParse`, field quoting and `urlJoin`. Bare fields still render as text with `%HH` escapes for invalid bytes (#390).

## [2.1.0] - 2026-12-07

### Added

- Render the Roslyn public-symbol inventory (`tools/HelmSharp.ApiIndex`) into deterministic bilingual public API index Markdown pages with full C# signatures, GitHub source line anchors, and available XML documentation without inventing absent docs, switch `docs/scripts/generate-api-reference.ps1` to the semantic generator (removing the regex parser), and add golden snapshot and real-project rendering tests (#307).
- Add a Roslyn-based public-symbol inventory (`tools/HelmSharp.ApiIndex`) with multi-target-framework deterministic merging and ownership/language-construct regression fixtures (`tests/HelmSharp.ApiIndex.Tests`), including `HelmHookDeletePolicy` internal-type exclusion (#306).
- Add cross-tool local-registry OCI push/pull interoperability and round-trip tests against Helm CLI `v4.2.2` (`OciPushPullInteropTests`) and document the bilingual OCI compatibility contract, credentials, media-type/tag limitations, and overwrite/failure policies (#326).
- Implement scoped OCI repository tag listing (`IOciRegistryClient.ListTagsAsync`) in `OciRegistryClient` over `OciRegistryTransport` with normalized repository validation, RFC 8288 `Link`-header pagination, cross-repository isolation, cursor loop detection, bounded page/tag limits, and deterministic lexical ordering (#325).
- Implement Helm OCI chart blob upload (config, chart archive, and optional sibling `.tgz.prov` provenance) and manifest publication in `OciRegistryClient` (`PushAsync`, `PushChartAsync`, `OciChartPushResult`) and `HelmClient.PushAsync`, adding `OciRegistryErrorKind.Conflict` and `OciRegistryErrorKind.UnsupportedMediaType`, digest-based blob deduplication, and explicit registry acknowledgement verification (#324).
- Add `OciRegistryClient` implementing `IOciRegistryClient.PullAsync` and wire validated OCI tag and digest chart pulls into `HelmChartRepository` and `HelmClient` with atomic staging, partial-output cleanup, `HelmChartArchiveLimits` enforcement, and `OciRegistryTransportOptions` forwarding (#322).
- Add cancellable OCI registry HTTP and authentication transport (`OciRegistryTransport`, `OciRegistryTransportOptions`, `OciRegistryRequest`, `OciRegistryResponse`, `OciRegistryException`) with Bearer/Basic challenge handling, cross-host redirect credential isolation, TLS/custom CA/mTLS/proxy policy, response byte limits, and redacted error translation (#320).
- Add OS-backed secure registry credential storage (`SecureRegistryCredentialStore`), in-memory storage (`InMemoryRegistryCredentialStore`), and fail-closed fallback with explicit insecure opt-in (#317).
- Support post-rendering templates, hooks, and release manifests for template and install/upgrade operations (#401).
- Resolve registry credentials by source priority and normalized host and port (#316).
- Define the 2.x compatibility, deprecation, and release interoperability policy (#292).
- Add bounded Helm OCI manifest and content validation groundwork for registry pulls (#321).
- Validate OCI chart references before registry requests, including tags, digests, and version build metadata (#319).
- Documented the Kubernetes readiness, Job, hook wait, timeout, and caller cancellation compatibility contract in English and Chinese with a compiled SDK example and reconciled M4 roadmap links (#315).

### Changed

- Wire `HelmClient.RegistryLoginAsync` and `RegistryLogoutAsync` to scoped `IRegistryCredentialStore` storage and atomic, secret-free metadata updates with restrictive permissions, replacing plaintext config writes (#318).

### Fixed

- Return a failure instead of reporting a successful OCI push when no chart was uploaded (#323).

## [2.0.1] - 2026-11-18

### Added

- Support the Sprig `urlParse` and `urlJoin` template functions (#345).

### Changed

- Document Helm CLI v4.2.2 as the baseline for new compatibility validation.
- Update README and documentation site version references and provenance capability descriptions.

### Fixed

- Render nested parenthesized defaults and Sprig `dig` with Helm-compatible argument ordering (#384).
- Render empty dictionaries in included helpers with two-variable ranges (#379).
- Support the Sprig `add1` template function (#380).

## [2.0.0] - 2026-11-18

### Added

- Documented Kubernetes apply, resource ownership, deletion, and hook cleanup behavior in English and Chinese (#314).
- Documented the public API surface and key implementation notes with English XML documentation and comments so IntelliSense and source readers can understand Helm equivalence, constraints, and non-obvious behavior without reverse-engineering the code.
- Added an opt-in kind-backed Kubernetes lifecycle integration lane covering install-through-uninstall, namespace identity, CRD discovery, readiness, hook Jobs, rollback after failure, retained uninstall, wait timeout post-state, and Helm v3 release Secret storage contract (#27).
- Added real OpenPGP clear-signing and verification for chart provenance (`HelmProvenance.SignAsync` / `VerifyAsync`) with explicit private-key and trusted-key inputs, signer fingerprint reporting, and Helm-compatible `.prov` files (#262).

### Changed

- Aligned Service, CustomResourceDefinition, and Job wait readiness with Helm's ReadyChecker: ExternalName/ClusterIP/LoadBalancer service exposure, CRD Established and NamesAccepted conditions, and Job completion versus backoff-limit failure (#148).
- Aligned workload readiness checks with Helm's observed-generation, rollout, partition, and selected-Pod semantics (#234).
- Made Kubernetes deletion deterministic across uninstall, rollback, and hook cleanup, including reverse ordering, propagation policies, keep annotations, discovered resource identity, and actionable failure diagnostics (#232).
- Hardened Kubernetes wait controls by rejecting non-positive waiter timeouts and documenting standard polling, cancellation, Job waiting, and unsupported Helm status-watcher semantics (#233).
- Retried Kubernetes API discovery briefly on apply when a custom-resource kind is not yet registered, so a CRD and its custom resource can ship in one release without intermittent install failures.

### Removed

- Removed the Helm comparison tool and its API server configuration from the documentation site because no supported server is available.

### Fixed

- Preserve the complete chart root when passing the current context to included templates through a dictionary (#374).
- Keep crash-looping Pods pending until they become Ready or the wait times out (#259).
- Preserved live-only Kubernetes fields during release upgrades while applying chart-owned changes and removals (#258).
- Plugin listing now falls back to default metadata when an installed plugin's `plugin.json` contains valid JSON with unsupported value types, so one malformed plugin does not interrupt listing (#265).

### Security

- Updated the documentation build's Vite dependency to address development-server and editor integration advisories (#376).
- Enforced decompressed resource limits for chart archive loading and repository extraction (compressed input size, total decompressed bytes, per-entry bytes, entry count, decompression amplification, and packaged dependency depth), metered on every decompressed byte and every tar entry and shared across nested dependency archives. Repository downloads abort mid-stream at the compressed-input limit instead of buffering oversized responses, pull/extraction applies the budgets before any archive traversal, directory-sourced dependency archives are size-checked before buffering, cached extractions are scoped to the active limit profile, and dependency and pull operations honor the configured limits. Explicit trusted-chart options and partial-extraction cleanup on failure (#261).
- Replaced the HelmProvenance pseudo-signature (a Base64 SHA-512 digest presented as a PGP signature) with real OpenPGP verification that binds chart digest, signed metadata, and trusted signer identity ([GHSA-p8v5-2m72-3hrw](https://github.com/GaTTGeng/HelmSharp/security/advisories/GHSA-p8v5-2m72-3hrw)). Authenticity verification now requires explicit trusted keys and fails closed on tampered charts, tampered signed metadata, malformed armor, unknown keys, and invalid signatures. **Breaking API change:** `GenerateProvFileAsync` and the hash-only `VerifyAsync` overload are removed; legacy pseudo-signature `.prov` files no longer pass authenticity checks and must be re-signed. Hash-only integrity remains available under the explicitly non-authenticating `CheckDigestAsync` (#262).
- Trusted provenance keyrings now import only keys OpenPGP authorizes to sign: revoked keys, expired keys, and encryption-only (or otherwise non-signing) keys can no longer act as trusted signers, and verification fails closed when the signer is not a valid signing key.
- Provenance and key-policy verification reject MD5, SHA-1, and RIPEMD-160 signatures, report the certified primary user ID, match archive names case-sensitively, and exclude DSA and RSA keys below 2048 bits; V3 and V6 signing keys are rejected until their signature generation is supported (#262).
- Provenance digest lookup now selects the archive entry in the signed `files:` map by filename instead of returning the first `sha256:`-shaped scalar, so chart metadata such as an annotation value that looks like a digest can no longer be mistaken for the archive digest.
- Provenance verification enforces algorithm-specific signature hash strength, validates key revocation signatures instead of trusting packet presence, merges renewed certificate copies before filtering, and applies the chart archive decompression budget while signing.
- Provenance verification rejects malformed signatures with missing hashed creation times or incompatible OpenPGP key/signature versions, honors validated critical revocation reasons, and clears owned secret-key buffers when signing keys are disposed.
- Clear-signed provenance and trusted-key policy signatures reject unsupported critical subpackets, preventing unknown certificate, direct-key, subkey-binding, and embedded back-signature extensions from granting signing authority. Clear-signed provenance also rejects unsigned text around the signed message, malformed armor headers, and non-canonical signature types; signing rejects unsafe archive paths while accepting conventional directory records.
- Provenance verification rejects files that are not strict UTF-8 without a byte-order mark, and trusted ECDSA signers are limited to NIST P-256, P-384, or P-521 curves.
- Provenance verification streams chart hashing and caps `.prov` input at 16 MiB; trusted-key policy now lets the latest valid self-signature or subkey binding supersede older KeyFlags, including when the latest assertion omits KeyFlags.
- Provenance signing validates directory-entry paths, and digest checking streams chart archives while enforcing the default compressed-size limit and bounded `.prov` input.
- Trusted-key verification honors V2/V3 key-packet expiration, takes V6 primary-key expiry from its Direct Key signature, and rejects modern policy signatures without hashed creation times; provenance verification rejects non-V6 signatures made by V6 keys and unregistered clear-signature hash-header names.

## [1.3.2] - 2026-08-13

### Added

- Added direct, cluster-independent component coverage for Kubernetes manifest application and resource waiting, including deterministic polling and HTTP endpoint assertions (#26).

### Changed

- Rebuilt the VitePress documentation around concrete developer tasks, copyable workflows, package boundaries, troubleshooting, and independently written English and Simplified Chinese guidance.
- Hardened Kubernetes manifest application so discovered cluster-scoped resources never carry a namespace, Service-assigned networking fields survive replacement, and unsupported server-side apply is rejected before mutation (#231).

### Security

- Enforced portable plugin names and plugin-directory boundaries across install, uninstall, listing, and execution operations ([GHSA-2rh6-8xhh-mjqm](https://github.com/GaTTGeng/HelmSharp/security/advisories/GHSA-2rh6-8xhh-mjqm)).
- Updated the documentation build's transitive Nano ID dependency to resolve [GHSA-2v37-7h3g-55p8](https://github.com/advisories/GHSA-2v37-7h3g-55p8).

## [1.3.1] - 2026-08-03

### Security

- Updated the documentation build's transitive PostCSS dependency to resolve the public GHSA-r28c-9q8g-f849 path-traversal advisory.

## [1.3.0] - 2026-08-03

### Added

- Added deterministic lifecycle coverage that verifies Kubernetes resource operations and persisted release transitions through install, upgrade, rollback, and retained uninstall (#25).
- Completed lifecycle hook execution: deterministic ordering, Job/Pod completion waiting, cleanup policies, and persisted run status (#194).
- Added Helm v3 release Secret interoperability, legacy HelmSharp payload compatibility, and actionable storage diagnostics (#190).
- Added uninstall history retention, purge, hook control, and timeout request semantics (#192).
- Added revision-specific status and values inspection methods, with durable inspection of historical and retained-uninstall release records (#193).
- Added explicit install/upgrade/rollback lifecycle option semantics, including upgrade-only installs, stored-value reuse, operation-wide timeouts, rollback request options, and pre-mutation diagnostics for unsupported options (#198).

### Changed

- Clarified that golden-chart coverage is regression evidence, not complete Sprig compatibility; unknown template functions now report a renderer-specific diagnostic, and apply/delete discover untyped Kubernetes resources from the target cluster.
- Maintain Helm's single-active-revision invariant across successful upgrade and rollback operations (#48).
- Persist failed install and upgrade revisions while preserving the previous deployed revision during recovery (#191).
- Made status, history, manifest, values, notes, hooks, and combined inspection resolve one durable release revision with consistent missing-revision diagnostics (#193).
- Validate packaged NuGet README files and require the Markdown HelmSharp wordmark before artifacts are uploaded or published.

### Fixed

- Hardened chart-repository compatibility verification against ambient HTTP proxy configuration (#217).
- Exclude Sprig's `env` and `expandenv` helpers from managed rendering, matching Helm's function map and retaining path-aware diagnostics (#203).
- Preserve rollback release history when the caller's operation token is canceled during final persistence (#207).

## [1.2.0] - 2026-07-16

### Added

- Added extensible request objects for package, pull, repository index, and dependency operations while preserving convenience overloads (#140).

### Changed

- Released M2 chart packaging and repository parity, with synchronized English and Simplified Chinese workflow guidance and generated API references.
- Closed the M2 repository and pull review gaps around custom-CA chains, credential scoping, and configured-index request credentials (#184).
- Completed dependency parity follow-ups for list status, descendant globals, vendored charts, alias staging, and exact lock-file builds (#185).
- Normalized packaged root and nested `Chart.yaml` metadata to Helm-compatible LF payloads on every platform while preserving source chart files (#180).
- Hardened repository state with secure atomic writes, Helm-compatible cross-platform cache paths, and collision-safe cache identities (#181).
- Documented complete packaging, repository, pull, and dependency workflows in English and Simplified Chinese, with compile-checked examples and explicit OCI/provenance boundaries (#141).
- Added dependency repository aliases, local `file://` packaging, and alias-aware update/build handling while preserving Helm-compatible lock identities (#139).
- Made dependency builds reproduce exact `Chart.lock` versions, reject missing or stale locks, restore archives, and validate dependency digests without rewriting the lock (#138).
- Aligned dependency updates with exact version resolution, original repository archives, Helm-compatible `Chart.lock` generation, stale archive cleanup, and failing diagnostics (#137).
- Aligned traditional chart pulls with configured repository references, archive destinations, optional extraction, semantic version selection, and digest verification (#135).
- Aligned dependency list status inspection for lock files, packaged and unpacked charts, semantic versions, aliases, and conditional dependencies (#136).
- Updated English and Simplified Chinese installation guidance for the 1.2.0 release.
- Aligned chart repository configuration and cache locations with Helm-style durable settings (#133).
- Added offline chart search across updated repository caches with repository-qualified results and partial update failure handling (#134).
- Aligned dependency tags, ordered conditions, recursive enablement, and `import-values` processing with Helm chartutil semantics (#147).

## [1.1.1] - 2026-07-13

### Added

- Expanded the VitePress documentation into workflow guides, real integration examples, package-by-package pages, and generated API reference indexes in English and Simplified Chinese.
- Added HelmSharp logo and wordmark assets to the READMEs and VitePress documentation site.
- Added Helm CLI golden coverage for package, repository index, pull, and dependency workflows (#128).
- Added chart loader support for packaged dependency archives under `charts/` in directory and archive charts (#129).
- Added Helm-compatible SemVer resolution for repository chart versions and dependency constraints (#130).
- Added repository index generation diagnostics for invalid chart packages while continuing to index valid packages (#131).
- Added Helm-compatible repository index merge and URL rewriting support (#132).

### Changed

- Updated GitHub Actions workflow dependencies and bumped YamlDotNet to 18.1.0.
- Reframed public-chart golden results in the VitePress docs and READMEs as compatibility evidence instead of primary marketing copy.
- Polished Simplified Chinese documentation wording to reduce unnecessary English terms while preserving API and product names.

### Fixed

- Completed the Helm Compare Quick Examples flow with localized chart descriptions and visible loading and download-error feedback.
- Matched Helm manifest sorting for `PriorityClass`.
- Matched Helm v4 manifest separator formatting and chart-default null pruning while preserving explicit null overrides.
- Updated Helm CLI compatibility references and CI oracle version to Helm `v4.2.2`.
- Reported HelmSharp package versions from assembly metadata instead of stale hardcoded values.
- Tightened bare minor `kubeVersion` compatibility checks to avoid matching later Kubernetes minors.
- Aligned chart packaging metadata validation and version/appVersion override behavior with Helm package expectations.
- Matched Helm package `.helmignore` filtering for comments, directory and glob patterns, normalized paths, and supported negation behavior (#126).
- Hardened chart archive layout and extraction safety for packaged charts, chart loading, and repository pulls (#127).
- Matched Helm repository index digest casing, version ordering, and HTTP chart-reference parsing used by repository pulls (#128).
- Matched Helm partial comparator, wildcard exclusion, and prerelease constraint semantics in chart version resolution (#130).
- Matched Helm repository index entry metadata for annotations, dependencies, maintainers, sources, keywords, home, kubeVersion, appVersion, deprecated, and chart type fields (#131).

## [1.1.0] - 2026-07-01

### :tada: M1 Complete — Helm Template Parity Achieved

HelmSharp achieves **byte-for-byte identical output** with `helm template` across all five real-world golden test charts (129/129 templates). All five charts now carry the **Pass** verdict:

| Chart | Version | Templates | Full Render | Verdict |
| --- | --- | --- | --- | --- |
| podinfo | 6.14.0 | 21/21 | 52/52 docs exact | **Pass** |
| metrics-server | 3.13.1 | 18/18 | 45/45 docs exact | **Pass** |
| external-dns | 1.21.1 | 7/7 | 37/37 docs exact | **Pass** |
| ingress-nginx | 4.12.1 | 42/42 | 90/90 docs exact | **Pass** |
| cert-manager | 1.17.1 | 41/41 | 52/52 docs exact | **Pass** |

Key M1 parity milestones closed: block right-trim matching Go `text/template` (#109, #111, #113), define body right-trim (#112), complete Sprig function parity (#97), YAML tag/octal/merge key/block scalar handling (#102), golden test normalization (#101, #100), and real-chart content diff resolution (#96, #99, #108).

### Added

- Added managed renderer support for Helm `.Files.Glob`, `.Files.AsConfig`, and `.Files.AsSecrets` helpers.
- Preserved Helm-compatible `.Files.AsConfig` quoted scalar output for multiline and CRLF file content.
- Added a VitePress documentation site and GitHub Pages deployment workflow.
- Added Helm CLI golden coverage for whitespace trimming, `indent`/`nindent`, YAML document separators, and NOTES rendering (#9).
- Added named-template golden coverage for current-dot `include` and `tpl` calls (#84).

### Changed

- Hardened CI, documentation, and NuGet release workflows with PR validation, release tag guards, package caching, and symbol package publishing.
- Bumped `Microsoft.NET.Test.Sdk` from 18.6.0 to 18.7.0.
- Reworked the VitePress documentation around user workflows and added Simplified Chinese localization.
- Updated all documentation to reflect M1 Pass verdicts — golden test results, compatibility page, and AGENTS.md (#14).

### Fixed

- Restored block right-trim behavior and guarded `IsFormattingWhitespace` against newline suppression, restoring cert-manager golden test to 52/52 Pass verdict (#109, #111, #113).
- Applied right-trim to define body in `ParseDefine`, matching `ParseBlock` behavior for `{{- define \"name\" -}}` (#112).
- Matched Helm named template scope for `include`, `template`, `tpl`, and `$` root lookups (#8).
- Matched Helm whitespace behavior for block end trim markers, `nindent` output after `{{- ... }}`, and escaped newlines in quoted template strings (#9).
- Matched Helm failure boundaries for `fail`, missing template functions, required values, and malformed templates (#13).
- Matched Helm/Sprig string slicing behavior for negative `trunc` lengths and `substr` end indexes (#10).
- Render install and upgrade manifests before creating missing namespaces so render failures do not mutate the cluster (#32).
- Render aliased dependency instances independently and merge subchart defaults for every declared alias.
- Patched the docs Vite dependency resolution to clear Dependabot security alerts.

## [1.0.4] - 2026-06-23

### :rocket: AST-Based Template Parsing

This release introduces a **tokenizer and AST-based template parsing pipeline**, replacing the previous regex-driven approach. This is the foundational M1 architecture change that enables accurate Helm template compatibility:

- **Tokenizer** (`HelmTokenizer`): Lexes Helm templates into a structured token stream (text, `{{`, `}}`, `|`, `:=`, identifiers, strings, numbers, operators, parentheses, etc.), preserving source positions for diagnostics.
- **AST** (`AstBuilder`): Parses the token stream into an abstract syntax tree with nodes for `TemplateNode`, `TextNode`, `ActionNode`, `PipelineNode`, `CommandNode`, `FieldNode`, `IfNode`, `RangeNode`, `WithNode`, `DefineNode`, and `IncludeNode` — faithfully modeling Helm's template grammar.
- **Malformed template error handling** (`#62`): The AST parser now produces structured `TemplateParseException` errors for malformed templates instead of cryptic low-level failures, with source location information for debugging.

### :building_construction: Parse–Evaluation Layer Boundary

- **`#57`** — Defined a clean separation between the parsing layer (tokenizer + AST) and the evaluation layer (rendering). Decomposed `HelmTemplateRenderer` into focused components: `TemplateParser` (orchestrates tokenize → AST), `TemplateEvaluator` (walks AST nodes), and `HelmTemplateRenderer` (public API facade). This boundary enables future optimizations like AST caching and incremental re-rendering.

### Fixed

- **#55** — Chart values now follow Helm's precedence rules (user-supplied `--values` files override `values.yaml`; later files override earlier ones). Multiple values files are now supported.
- **#54** — `DefaultApiVersions` now adapts to `kubeVersion` in `Capabilities` (fixes `#49`). API versions are filtered based on the target Kubernetes version.
- **#64** — `Render()` now collects `TemplateParseException` per-template, so a single broken template doesn't abort the entire chart render.
- **#65** — `IncludeTemplate` now preserves `TemplateParseException` for structured per-template error reporting.
- **#59** — `ExtractQuotedFirstArg` now requires quoted define names, aligning with Helm's `define`/`template` syntax.
- **#66** — Removed dead `DefineRegex` static field.

### Changed

- `HelmTemplateRenderer` decomposed into `TemplateParser` + `TemplateEvaluator` with a clean public API surface.
- Token positions tracked throughout the tokenizer for error diagnostics.

### Changed

- Synced golden test results to `README.zh-CN.md`.

## [1.0.3] - 2026-06-22

### :tada: Golden Test Milestone — 129/129 Templates Render Successfully

HelmSharp now renders **all 129 templates across 5 real-world public Helm charts without a single parser exception**:

| Chart | Version | Templates | Result |
| --- | --- | --- | --- |
| **ingress-nginx** | 4.12.1 | 42/42 | :white_check_mark: |
| **cert-manager** | 1.17.1 | 41/41 | :white_check_mark: |
| **external-dns** | 1.21.1 | 7/7 | :white_check_mark: |
| **podinfo** | 6.14.0 | 21/21 | :white_check_mark: |
| **metrics-server** | 3.13.1 | 18/18 | :white_check_mark: |
| **Total** | — | **129/129 (100%)** | :white_check_mark: |

This was achieved by fixing two parser bugs that blocked full-chart rendering (#50, #51). Output is structurally comparable to `helm template` — remaining differences are at the YAML formatting and value-evaluation level, not the parser level. A new golden test harness (`RealChartGoldenTests`) now runs as part of CI to prevent regressions.

### Added

- Real-chart golden test harness comparing HelmSharp against `helm template` for 5 public charts.
- Golden test results and per-chart breakdown in README.

### Fixed

- **#51** — `SplitByTopLevel` now tracks parentheses depth so `|` inside `(...)` is not treated as a pipeline separator. Fixes `(empty .x)` and `($value | quote | len)` patterns.
- **#50** — else-if chain reconstruction: C# string interpolation `{{- end }}` was producing `{- end }` (single braces) instead of `{{- end }}` (double braces), causing `RenderSection` to fail finding matching end tokens. Also now includes full remaining content rather than stopping at the first `else`/`end`, preserving multi-branch chains.
- Per-template variable isolation: each template now receives a fresh `Variables` dictionary.
- Removed dead code `ExtractUntilElseOrEnd`.
- `SplitByTopLevel` quote toggling now guarded by `parenDepth == 0` for consistency with `SplitArguments`.

### Changed

- `Render()` accumulates `NotSupportedException` per-template rather than failing on the first one.
- `IncludeTemplate` and `RenderSection` errors now include template name and block expression for diagnostics.
- `GoldenResult.ToJson()` uses `System.Text.Json` serialization.

## [1.0.2] - 2026-06-20

### Added

- Example projects for rendering charts and dry-run release workflows.
- Open source SDK readiness documentation, including getting started, API overview, Helm compatibility, and roadmap pages.
- GitHub issue templates for bug reports, feature requests, and Helm compatibility gaps.
- README badges, NuGet package links, support policy, CODEOWNERS, and Dependabot configuration.
- Helm CLI golden test harness and baseline parity fixture charts.
- Built-in template objects aligned with Helm: `.Chart`, `.Release`, `.Capabilities`, `.Files`, `.Template`.
- Support for `.Capabilities.APIVersions.Has` method calls, including on variables.
- Support for dependency aliases, subchart identity, and chart file binary access.

### Changed

- Replaced placeholder extension point classes with named public interfaces (`IPostRenderer`, `IOciRegistryClient`, `IHelmReleaseStore`).
- Expanded NuGet package metadata with repository, project URL, XML docs, symbols, and SourceLink settings.
- Chart loader now reads files as `byte[]` internally for correct binary file handling.
- Refactored range loop iteration to use `CreateRangeContext` helper for consistency.
- `HelmHookExecutor` Try-parse methods no longer use nullable enum out parameters.

### Fixed

- `ApiVersionSet` constructor now validates non-null input (#42).
- `ApiVersionSet` defensively copies the input list (#43).
- `.Capabilities.APIVersions.Has` now errors on arity mismatch (#40).
- `.Capabilities.APIVersions.Has` counts piped nil value in arity check (#45).
- Removed dead-code ternary in release status assignment.

## [1.0.1] - 2026-06-17

### Added

- Initial managed Helm-style chart rendering and Kubernetes release workflow implementation.
- Open source project documentation.
- GitHub Actions workflows for CI and NuGet release publishing.

[Unreleased]: https://github.com/GaTTGeng/HelmSharp/compare/2.3.0...maintenance/2.x
[2.3.0]: https://github.com/GaTTGeng/HelmSharp/compare/2.2.0...2.3.0
[2.2.0]: https://github.com/GaTTGeng/HelmSharp/compare/2.1.0...2.2.0
[2.1.0]: https://github.com/GaTTGeng/HelmSharp/compare/2.0.1...2.1.0
[2.0.1]: https://github.com/GaTTGeng/HelmSharp/compare/2.0.0...2.0.1
[2.0.0]: https://github.com/GaTTGeng/HelmSharp/compare/1.3.2...2.0.0
[1.3.2]: https://github.com/GaTTGeng/HelmSharp/compare/1.3.1...1.3.2
[1.3.1]: https://github.com/GaTTGeng/HelmSharp/compare/1.3.0...1.3.1
[1.3.0]: https://github.com/GaTTGeng/HelmSharp/compare/1.2.0...1.3.0
[1.2.0]: https://github.com/GaTTGeng/HelmSharp/compare/1.1.1...1.2.0
[1.1.1]: https://github.com/GaTTGeng/HelmSharp/compare/1.1.0...1.1.1
[1.1.0]: https://github.com/GaTTGeng/HelmSharp/compare/1.0.4...1.1.0
[1.0.4]: https://github.com/GaTTGeng/HelmSharp/compare/1.0.3...1.0.4
[1.0.3]: https://github.com/GaTTGeng/HelmSharp/compare/1.0.2...1.0.3
[1.0.2]: https://github.com/GaTTGeng/HelmSharp/compare/1.0.1...1.0.2
[1.0.1]: https://github.com/GaTTGeng/HelmSharp/releases/tag/1.0.1
