# HelmSharp.Registry

`HelmSharp.Registry` contains extension contracts for OCI registry work. Most applications should not install it directly; it is already referenced by the higher-level packages.

```powershell
dotnet add package HelmSharp.Registry --version 2.0.1
```

`OciRegistryClient` implements `IOciRegistryClient` for credential login/logout, validated OCI chart pulls (`PullAsync`), OCI chart uploads (`PushAsync` / `PushChartAsync`), and scoped OCI tag listing (`ListTagsAsync`). Check the [compatibility boundary](../helm-compatibility.md) and the [generated Registry API](../api/generated/registry.md) before building an integration.

OCI chart pull validates references before sending any registry request: it accepts `oci://host[:port]/repository/chart` with an optional OCI tag or lowercase `sha256`/`sha512` digest (tags and digests cannot be combined). Repository components must be lowercase; tags use OCI tag characters. A separate version converts SemVer build metadata's `+` to `_`; if a tag is already present in the reference, the version must match it literally, and a version cannot be combined with a digest reference.

## OCI chart pull

`OciRegistryClient.PullAsync`, `HelmChartRepository.PullChartAsync`, and `HelmClient.PullAsync` / `TemplateAsync` / `UpgradeInstallAsync` share the validated OCI pull pipeline:

- **Supported artifacts**: OCI Image Manifest v1 (`schemaVersion: 2`, `mediaType: application/vnd.oci.image.manifest.v1+json`) with a Helm chart config (`application/vnd.cncf.helm.config.v1+json` containing non-empty `name` and `version`), exactly one chart layer (`application/vnd.cncf.helm.chart.content.v1.tar+gzip`), and an optional provenance layer (`application/vnd.cncf.helm.chart.provenance.v1.prov`). Both tag pulls and digest pulls (`@sha256:...` / `@sha512:...`) are verified by exact content length and digest before writing output.
- **Atomic staging and archive safety**: Metadata filenames derived from chart config are validated against path traversal before the chart layer is downloaded. `OciRegistryClient.PullAsync` stages `.tgz` (and `.tgz.prov` when present) via temporary files and cleans up partial output on failure or cancellation. `HelmChartRepository` and `HelmClient` additionally enforce `HelmChartArchiveLimits` (compressed size before download, decompressed size, per-entry size, entry count, and compression ratio) and `HelmArchivePath` zip-slip checks before committing `.tgz` archives or `--untar` extractions.
- **Unsupported pull cases**: OCI Image Index / multi-artifact manifests, Docker v2 schema 2 manifests, unknown or duplicate layers, and missing/invalid config metadata are rejected explicitly.

## OCI chart push

`OciRegistryClient.PushAsync`, `OciRegistryClient.PushChartAsync`, and `HelmClient.PushAsync` upload Helm OCI chart artifacts over `OciRegistryTransport`:

- **Upload format and acknowledgement**: Validates the destination `oci://` reference (rejecting digest targets, malformed references, and invalid archives before network I/O), uploads the Helm chart config blob (`application/vnd.cncf.helm.config.v1+json`), chart archive layer (`application/vnd.cncf.helm.chart.content.v1.tar+gzip`), and optional sibling `.tgz.prov` provenance layer (`application/vnd.cncf.helm.chart.provenance.v1.prov`), and publishes the OCI Image Manifest v1 (`application/vnd.oci.image.manifest.v1+json`). Push succeeds only after the registry acknowledges manifest publication (`201 Created` or `200 OK`) with a matching `Docker-Content-Digest` when reported, returning `OciChartPushResult` with the published tag reference, manifest digest, and immutable resolved digest reference (`oci://host/repo@sha256:...`). `HelmClient.PushAsync` packages chart directories into a temporary directory that is always cleaned up and never reports success after local-only packaging.
- **Idempotency and tag replacement policy**: Blob uploads are idempotent by SHA-256 digest (`HEAD /v2/{repo}/blobs/{digest}` reuses already-present blobs without re-uploading). Manifest `PUT` follows Helm CLI and OCI Distribution Spec semantics: mutable tags are updated in place when the registry allows replacement, while immutable-tag conflicts (`409 Conflict` → `OciRegistryErrorKind.Conflict`), unsupported media types (`415 Unsupported Media Type` → `OciRegistryErrorKind.UnsupportedMediaType`), rate limits (`429`), authentication failures (`401`/`403`), partial upload failures, foreign upload `Location` headers, and cancellations fail explicitly with redacted diagnostics.

## OCI tag listing

`OciRegistryClient.ListTagsAsync` lists tags for a normalized `oci://host[:port]/repository` reference (without a tag or digest) over `OciRegistryTransport`:

- **Scoped pagination and deterministic output**: Requests `GET /v2/{repository}/tags/list`, validates that every page's JSON `"name"` matches the requested repository and contains valid OCI tag names (accepting empty `[]` and `null` tag lists), follows RFC 8288 `Link` headers with `rel="next"` constrained to the exact same origin, scheme, and repository path, and returns deduplicated tags in deterministic ordinal order.
- **Safety bounds and error handling**: Rejects malformed references before network I/O, rejects malformed or cross-origin/cross-repository `Link` headers, detects repeated page URLs and repeated `last` cursors, bounds total pages, tag count, and per-page byte size, and propagates `OciRegistryException` (`401`/`403`/`404`/`429` with `RetryAfter`) and caller `CancellationToken` cancellations safely.

## Helm CLI interoperability and delivery boundaries

Cross-tool interoperability is verified in CI against Helm CLI `v4.2.2` over a local OCI Distribution Spec v1.1 registry (`OciPushPullInteropTests`):

- **Verified flows**: HelmSharp push → `helm pull` (including `--prov`), `helm push` → HelmSharp pull (by tag and immutable `@sha256:` digest), Bearer-authenticated push/pull with SemVer build-metadata tag normalization (`+` → `_`), and HelmSharp push/pull/tag-list round-trips with mutable tag overwrite and immutable-tag `409 Conflict` handling. Archive bytes, `.tgz.prov` bytes, chart metadata, and registry manifest SHA-256 digests match across tools.
- **Declared limitations**: Supported artifacts are single-artifact OCI Image Manifest v1 charts (`application/vnd.oci.image.manifest.v1+json`, `application/vnd.cncf.helm.config.v1+json`, `application/vnd.cncf.helm.chart.content.v1.tar+gzip`, and optional `application/vnd.cncf.helm.chart.provenance.v1.prov`). OCI Image Index / multi-artifact manifests, Docker v2 schema 2 manifests, Docker `credHelpers`/`credsStore`, `Digest`/`Negotiate`/`NTLM` challenges, and cloud-provider native SDK auth exchanges remain outside the supported boundary. See the [OCI compatibility contract](../helm-compatibility.md#oci-registry-push-pull-tag-listing-and-interoperability-contract) for the full matrix.

## Registry credential resolution

Use `RegistryCredentialResolver.ResolveAsync` with a hostname or bracketed IPv6 address and an optional port. The resolver lowercases DNS names, uses their ASCII IDN representation, and normalizes IP addresses. Explicit ports remain part of the scope, including port 443. Schemes, repository paths, user info, queries, and fragments are invalid as registry arguments.

The resolver selects the first applicable source in this order.

1. A `RegistryCredential` explicitly supplied for the operation.
2. `HELMSHARP_REGISTRY_USERNAME` and `HELMSHARP_REGISTRY_PASSWORD` when `HELMSHARP_REGISTRY_HOST` matches the registry. Both values are required for that host. Credentials without a host binding are ignored.
3. An explicitly selected Helm config file, or the file named by `HELM_REGISTRY_CONFIG` when no path is supplied. The supported subset is `auths` with base64-encoded UTF-8 `username:password` values in `auth`. Keys may be authorities or HTTPS URLs with a root path. Duplicate keys for the same normalized registry are rejected.
4. The optional `IRegistryCredentialProvider`, which receives the exact normalized authority and returns a credential for that authority or null.

A missing file or entry allows the next source to run. An applicable `credHelpers` entry or a configured `credsStore` fails explicitly. Token fields and username/password fields without `auth` are unsupported. The resolver reads credentials and never writes them. Its diagnostics omit input values and paths. Custom providers should redact secrets in their own diagnostics.

TLS validation, custom CAs, client certificates, and proxy settings belong to the registry transport. Logout removes the exact authority from the writable store and leaves explicit, environment, and read-only Helm config credentials available.

## Secure credential storage

`IRegistryCredentialStore` extends `IRegistryCredentialProvider` with `SetAsync` and `RemoveAsync` for normalized registry authorities.

- `SecureRegistryCredentialStore` stores credentials using Windows DPAPI (per-user encrypted blobs), macOS Keychain (`/usr/bin/security` via stdin), or Linux Secret Service (`secret-tool` over D-Bus via stdin). Default persistent paths never write reusable plaintext passwords or reversible base64 `auth` values to disk.
- When no secure OS credential store is available on the host (for example, headless Linux containers or CI runners without D-Bus Secret Service), `SecureRegistryCredentialStore` fails closed with `RegistryCredentialStoreException` and omits secrets, input values, and storage paths from diagnostics.
- Callers that explicitly accept unencrypted disk storage on unsupported hosts can opt in with `SecureRegistryCredentialStoreOptions.AllowInsecurePlaintextFallback = true`. Fallback is used only when the OS store is unavailable and never on a secure-store error; fallback files are written atomically with restrictive Unix permissions (`0600`).
- `InMemoryRegistryCredentialStore` provides a thread-safe, non-persistent `IRegistryCredentialStore` for tests, CI, containers, and custom hosts.

`HelmClient.RegistryLoginAsync` and `HelmClient.RegistryLogoutAsync` use `HelmExecutionOptions.RegistryCredentialStore` (defaulting to `SecureRegistryCredentialStore`) and atomically update secret-free registry metadata in `HelmExecutionOptions.RegistryConfigPath` (defaulting to `~/.helmsharp/registry/config.json`, `0600` on Unix) while preserving unrelated registries and top-level metadata. Malformed config files fail closed without mutating stored credentials.

## OCI registry HTTP transport

`OciRegistryTransport` provides a cancellable OCI Distribution Spec HTTP transport built on `RegistryCredentialResolver` and an injectable `HttpMessageHandler` (or an internally configured `SocketsHttpHandler`).

### Supported authentication and provider boundaries

- **Initial requests**: Requests are sent without preemptive `Authorization` headers. Credentials are only resolved after an HTTP `401 Unauthorized` response from the target registry origin.
- **Bearer token exchange (`WWW-Authenticate: Bearer`)**: Supported when `realm` is a valid HTTPS URI without userinfo (or plain HTTP only when both `OciRegistryTransportOptions.AllowPlainHttp` is enabled and the registry request uses HTTP). When `RegistryCredentialResolver` returns a credential for the normalized registry authority, it is sent via HTTP `Basic` to the token endpoint; when no credential is configured, an anonymous token request is sent (supporting public registries such as GHCR and Docker Hub). Both `token` and `access_token` JSON fields are accepted.
- **HTTP Basic (`WWW-Authenticate: Basic`)**: Supported when a credential is resolved for the normalized registry authority.
- **Unsupported or rejected challenges**: `Digest`, `Negotiate`, `NTLM`, malformed `WWW-Authenticate` headers, missing or downgraded token `realm` URIs, and invalid token payloads fail explicitly with `OciRegistryException` (`OciRegistryErrorKind.AuthenticationChallengeFailed`). Cloud-provider native SDK credential exchanges (AWS STS/ECR, GCP IAM, Azure Managed Identity) and external Docker credential helpers remain outside the transport boundary; integrate those via `IRegistryCredentialProvider` or `RegistryCredential`.

### Redirect scoping, TLS, proxy, limits, and diagnostics

- **Cross-host redirect isolation**: Auto-redirect is disabled on internally created handlers, and injected `SocketsHttpHandler` or `HttpClientHandler` instances (including those wrapped in `DelegatingHandler`) must also set `AllowAutoRedirect = false`. Redirects are followed manually up to `MaxRedirects`, reject `https://` to `http://` downgrades, and strip `Authorization` and custom registry headers whenever the target scheme, normalized IDN host, or port differs from the approved origin. Foreign redirect targets returning `401` never trigger registry authentication.
- **TLS, custom CA, mTLS, and proxy**: HTTPS is enforced by default (`AllowPlainHttp = false`). `OciRegistryTransportOptions` supports custom trusted CA roots (`CaFilePath`, `CustomTrustedRoots`), mutual TLS client certificates (`ClientCertificate`, `ClientCertificateFilePath`/`ClientKeyFilePath`), explicit `InsecureSkipTlsVerify` (mutually exclusive with custom CAs), and explicit or system proxy policy (`UseProxy`, `Proxy`).
- **Cancellation, timeouts, and response limits**: All calls honor caller `CancellationToken` and `RequestTimeout`. Both `Content-Length` headers and streamed/chunked payloads are bounded by `MaxResponseBytes` (and `MaxMetadataResponseBytes` for token exchanges), failing with `OciRegistryErrorKind.ResponseLimitExceeded` if exceeded.
- **Redacted error translation**: Non-success responses are translated to `OciRegistryException` with typed `OciRegistryErrorKind`, `StatusCode`, sanitized OCI error code (`RegistryErrorCode`), and parsed `RetryAfter` for rate-limited (`429`) or unavailable (`503`) responses. Passwords, bearer tokens, `Authorization` headers, and untrusted server error bodies never enter exception diagnostics.
