# HelmSharp.Registry Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net8.0`, `net9.0`, `net10.0`

## `IOciRegistryClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Registry/IOciRegistryClient.cs#L8`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/IOciRegistryClient.cs#L8) |

```csharp
public interface IOciRegistryClient
```

Client for OCI chart registries: credentials, chart push/pull, and tag listing.

### Methods

```csharp
public Task<IReadOnlyList<string>> ListTagsAsync(string repository, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/IOciRegistryClient.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/IOciRegistryClient.cs#L19)

Lists the tags published for an OCI repository.

```csharp
public Task LoginAsync(string server, string username, string password, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/IOciRegistryClient.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/IOciRegistryClient.cs#L11)

Stores credentials for an OCI registry server.

```csharp
public Task LogoutAsync(string server, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/IOciRegistryClient.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/IOciRegistryClient.cs#L13)

Removes stored credentials for an OCI registry server.

```csharp
public Task<string> PullAsync(string reference, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/IOciRegistryClient.cs#L15`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/IOciRegistryClient.cs#L15)

Pulls a chart reference and returns the local path of the downloaded archive.

```csharp
public Task PushAsync(string reference, string chartTgzPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/IOciRegistryClient.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/IOciRegistryClient.cs#L17)

Pushes a packaged chart archive (.tgz) to an OCI registry reference.

## `IRegistryCredentialProvider`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Registry/IRegistryCredentialProvider.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/IRegistryCredentialProvider.cs#L4) |

```csharp
public interface IRegistryCredentialProvider
```

Looks up credentials for a single normalized registry authority.

### Methods

```csharp
public Task<RegistryCredential?> GetAsync(string authority, CancellationToken cancellationToken)
```

Source: [`src/HelmSharp.Registry/IRegistryCredentialProvider.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/IRegistryCredentialProvider.cs#L7)

Returns the credential for the exact authority, or null when none exists.

## `IRegistryCredentialStore`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `interface` |
| Source | [`src/HelmSharp.Registry/IRegistryCredentialStore.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/IRegistryCredentialStore.cs#L4) |

```csharp
public interface IRegistryCredentialStore : IRegistryCredentialProvider
```

Stores, looks up, and removes credentials for normalized registry authorities.

### Methods

```csharp
public Task<bool> RemoveAsync(string authority, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/IRegistryCredentialStore.cs#L15`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/IRegistryCredentialStore.cs#L15)

Removes the credential for the registry authority and returns true when one was removed.

**Parameters:**

- `authority`: Registry hostname or bracketed IPv6 address, optionally with a port.
- `cancellationToken`: Cancellation token for the storage operation.

```csharp
public Task SetAsync(string authority, RegistryCredential credential, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/IRegistryCredentialStore.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/IRegistryCredentialStore.cs#L10)

Saves or replaces the credential for the registry authority.

**Parameters:**

- `authority`: Registry hostname or bracketed IPv6 address, optionally with a port.
- `credential`: Credential to persist for the normalized authority.
- `cancellationToken`: Cancellation token for the storage operation.

## `InMemoryRegistryCredentialStore`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/InMemoryRegistryCredentialStore.cs#L6`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/InMemoryRegistryCredentialStore.cs#L6) |

```csharp
public sealed class InMemoryRegistryCredentialStore : IRegistryCredentialStore
```

Stores registry credentials in process memory without writing them to disk.

### Methods

```csharp
public Task<RegistryCredential?> GetAsync(string authority, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/InMemoryRegistryCredentialStore.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/InMemoryRegistryCredentialStore.cs#L14)

Returns the stored credential for the normalized registry authority, or null when none exists.

**Parameters:**

- `authority`: Registry hostname or bracketed IPv6 address, optionally with a port.
- `cancellationToken`: Cancellation token for the lookup.

**Exceptions:**

- `System.ArgumentException`: The registry authority is invalid.

```csharp
public Task<bool> RemoveAsync(string authority, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/InMemoryRegistryCredentialStore.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/InMemoryRegistryCredentialStore.cs#L40)

Removes the credential for the normalized registry authority and returns true when one was present.

**Parameters:**

- `authority`: Registry hostname or bracketed IPv6 address, optionally with a port.
- `cancellationToken`: Cancellation token for the operation.

**Exceptions:**

- `System.ArgumentException`: The registry authority is invalid.

```csharp
public Task SetAsync(string authority, RegistryCredential credential, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/InMemoryRegistryCredentialStore.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/InMemoryRegistryCredentialStore.cs#L27)

Saves or replaces the credential for the normalized registry authority in memory.

**Parameters:**

- `authority`: Registry hostname or bracketed IPv6 address, optionally with a port.
- `credential`: Credential to associate with the normalized authority.
- `cancellationToken`: Cancellation token for the operation.

**Exceptions:**

- `System.ArgumentException`: The registry authority is invalid.
- `System.ArgumentNullException`: The credential is null.

## `OciChartPushResult`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/OciChartPushResult.cs#L6`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciChartPushResult.cs#L6) |

```csharp
public sealed class OciChartPushResult
```

Result of a validated and registry-acknowledged Helm OCI chart push.

### Constructors

```csharp
public OciChartPushResult(string reference, string digest, string resolvedReference, string chartName, string chartVersion, bool hasProvenance = false)
```

Source: [`src/HelmSharp.Registry/OciChartPushResult.cs#L9`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciChartPushResult.cs#L9)

Creates an OCI chart push result.

### Properties

```csharp
public string ChartName { get; }
```

Source: [`src/HelmSharp.Registry/OciChartPushResult.cs#L35`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciChartPushResult.cs#L35)

Chart name from Chart.yaml.

```csharp
public string ChartVersion { get; }
```

Source: [`src/HelmSharp.Registry/OciChartPushResult.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciChartPushResult.cs#L38)

Chart version from Chart.yaml.

```csharp
public string Digest { get; }
```

Source: [`src/HelmSharp.Registry/OciChartPushResult.cs#L29`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciChartPushResult.cs#L29)

SHA-256 digest of the published OCI image manifest (for example, sha256:...).

```csharp
public bool HasProvenance { get; }
```

Source: [`src/HelmSharp.Registry/OciChartPushResult.cs#L41`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciChartPushResult.cs#L41)

Indicates whether a sibling .tgz.prov provenance layer was uploaded alongside the chart archive.

```csharp
public string Reference { get; }
```

Source: [`src/HelmSharp.Registry/OciChartPushResult.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciChartPushResult.cs#L26)

Normalized tag reference published to the registry (for example, oci://registry.example/team/chart:1.0.0).

```csharp
public string ResolvedReference { get; }
```

Source: [`src/HelmSharp.Registry/OciChartPushResult.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciChartPushResult.cs#L32)

Immutable digest reference resolved from the published manifest (for example, oci://registry.example/team/chart@sha256:...).

## `OciRegistryClient`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/OciRegistryClient.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryClient.cs#L17) |

```csharp
public sealed class OciRegistryClient : IDisposable, IOciRegistryClient
```

Validated OCI chart registry client implementing HelmSharp.Registry.IOciRegistryClient on top of HelmSharp.Registry.OciRegistryTransport and HelmSharp.Registry.OciChartContentValidator.

### Constructors

```csharp
public OciRegistryClient(OciRegistryTransport transport, IRegistryCredentialStore? credentialStore = null, string? downloadDirectory = null)
```

Source: [`src/HelmSharp.Registry/OciRegistryClient.cs#L51`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryClient.cs#L51)

Creates an OCI registry client using a caller-owned HelmSharp.Registry.OciRegistryTransport.

**Parameters:**

- `transport`: Preconfigured OCI HTTP transport.
- `credentialStore`: Optional writable credential store used for HelmSharp.Registry.OciRegistryClient.LoginAsync(System.String,System.String,System.String,System.Threading.CancellationToken) and HelmSharp.Registry.OciRegistryClient.LogoutAsync(System.String,System.Threading.CancellationToken).
- `downloadDirectory`: Optional destination directory for HelmSharp.Registry.OciRegistryClient.PullAsync(System.String,System.Threading.CancellationToken). Defaults to the current working directory.

```csharp
public OciRegistryClient(OciRegistryTransportOptions? transportOptions = null, IRegistryCredentialStore? credentialStore = null, string? downloadDirectory = null)
```

Source: [`src/HelmSharp.Registry/OciRegistryClient.cs#L33`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryClient.cs#L33)

Creates an OCI registry client with an internally managed HelmSharp.Registry.OciRegistryTransport.

**Parameters:**

- `transportOptions`: Optional transport policy options (TLS, custom CA, mTLS, proxy, plain HTTP, redirects, timeouts).
- `credentialStore`: Optional writable credential store used for login/logout and credential resolution.
- `downloadDirectory`: Optional destination directory for HelmSharp.Registry.OciRegistryClient.PullAsync(System.String,System.Threading.CancellationToken). Defaults to the current working directory.

### Methods

```csharp
public void Dispose()
```

Source: [`src/HelmSharp.Registry/OciRegistryClient.cs#L1259`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryClient.cs#L1259)

Disposes the underlying transport when owned by this client.

```csharp
public Task<IReadOnlyList<string>> ListTagsAsync(string repository, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/OciRegistryClient.cs#L852`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryClient.cs#L852)

Lists all tags published for a normalized OCI repository over HelmSharp.Registry.OciRegistryTransport with bounded Link-header pagination and deterministic lexical ordering.

**Parameters:**

- `repository`: Normalized OCI repository reference (for example, oci://registry.example/team/chart) without a tag or digest.
- `cancellationToken`: Token used to cancel tag listing requests.

**Returns:** Deduplicated, ordinally sorted tags belonging to the requested repository.

```csharp
public Task LoginAsync(string server, string username, string password, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/OciRegistryClient.cs#L91`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryClient.cs#L91)

```csharp
public Task LogoutAsync(string server, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/OciRegistryClient.cs#L104`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryClient.cs#L104)

```csharp
public Task<string> PullAsync(string reference, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/OciRegistryClient.cs#L116`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryClient.cs#L116)

Pulls and validates a Helm OCI chart reference (tag or digest) and stages the verified .tgz archive atomically into the configured download directory (or current directory).

```csharp
public Task PushAsync(string reference, string chartTgzPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/OciRegistryClient.cs#L148`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryClient.cs#L148)

```csharp
public Task<OciChartPushResult> PushChartAsync(string reference, string chartTgzPath, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/OciRegistryClient.cs#L162`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryClient.cs#L162)

Uploads the Helm OCI chart config, chart archive layer (and optional sibling .tgz.prov provenance layer), and OCI image manifest, returning the registry-acknowledged manifest digest and resolved digest reference.

**Remarks:** Blob uploads are idempotent by content digest: existing blobs verified via HEAD are reused without re-uploading. Manifest publication uses PUT to the target tag, updating mutable tags on registries that permit replacement and failing explicitly on immutable-tag conflicts (for example, HTTP 409) or unacknowledged responses.

## `OciRegistryErrorKind`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L4) |

```csharp
public enum OciRegistryErrorKind
```

Classifies translated OCI registry HTTP and authentication transport failures.

### Enum members

```csharp
AuthenticationChallengeFailed = 5
```

Source: [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L22)

The registry authentication challenge or token exchange failed or is unsupported.

```csharp
Conflict = 9
```

Source: [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L34)

The registry rejected the request due to a conflict, such as an immutable or existing tag (HTTP 409).

```csharp
Forbidden = 2
```

Source: [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L13)

The registry rejected the caller as lacking permission (HTTP 403).

```csharp
NotFound = 3
```

Source: [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L16)

The requested repository, manifest, tag, or blob was not found (HTTP 404).

```csharp
RateLimited = 4
```

Source: [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L19)

The registry rate-limited the request (HTTP 429).

```csharp
RedirectFailed = 7
```

Source: [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L28)

A redirect response was invalid, downgraded TLS, or exceeded the redirect limit.

```csharp
ResponseLimitExceeded = 6
```

Source: [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L25)

The registry or token endpoint response exceeded the configured byte limit.

```csharp
ServerError = 8
```

Source: [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L31`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L31)

The registry returned a server error (HTTP 5xx).

```csharp
Unauthorized = 1
```

Source: [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L10)

The registry rejected the request as unauthenticated (HTTP 401).

```csharp
Unknown = 0
```

Source: [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L7)

An unclassified HTTP failure returned by the registry.

```csharp
UnsupportedMediaType = 10
```

Source: [`src/HelmSharp.Registry/OciRegistryErrorKind.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryErrorKind.cs#L37)

The registry rejected the manifest or artifact media type as unsupported (HTTP 415).

## `OciRegistryException`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/OciRegistryException.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryException.cs#L10) |

```csharp
public sealed class OciRegistryException : Exception
```

Thrown when an OCI registry request fails due to authentication, authorization, rate limiting, redirect policy, response size limits, or registry HTTP errors. Diagnostic messages intentionally omit credentials, tokens, and authorization headers.

### Constructors

```csharp
public OciRegistryException(OciRegistryErrorKind kind, string message, HttpStatusCode? statusCode = null, string? registryErrorCode = null, TimeSpan? retryAfter = null, Exception? innerException = null)
```

Source: [`src/HelmSharp.Registry/OciRegistryException.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryException.cs#L13)

Creates a redacted OCI registry transport exception.

### Properties

```csharp
public OciRegistryErrorKind Kind { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryException.cs#L29`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryException.cs#L29)

Structured classification of the registry failure.

```csharp
public string? RegistryErrorCode { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryException.cs#L35`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryException.cs#L35)

Sanitized OCI distribution error code (for example, UNAUTHORIZED or TOOMANYREQUESTS), when reported.

```csharp
public TimeSpan? RetryAfter { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryException.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryException.cs#L38)

Suggested retry delay parsed from a Retry-After header, when provided.

```csharp
public HttpStatusCode? StatusCode { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryException.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryException.cs#L32)

HTTP status code returned by the registry or token endpoint, when available.

## `OciRegistryRequest`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/OciRegistryRequest.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryRequest.cs#L4) |

```csharp
public sealed class OciRegistryRequest
```

Describes a single OCI Distribution Spec HTTP request scoped to a normalized registry authority.

### Constructors

```csharp
public OciRegistryRequest(HttpMethod method, string registry, string pathAndQuery)
```

Source: [`src/HelmSharp.Registry/OciRegistryRequest.cs#L12`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryRequest.cs#L12)

Creates a request targeting a normalized registry authority and relative path/query.

**Parameters:**

- `method`: HTTP method for the request.
- `registry`: Registry hostname or bracketed IPv6 address, optionally with an explicit port.
- `pathAndQuery`: Absolute-path request target starting with / (for example, /v2/org/chart/manifests/1.0.0).

**Exceptions:**

- `System.ArgumentNullException`: method is null.
- `System.ArgumentException`: registry or pathAndQuery is invalid.

### Properties

```csharp
public IReadOnlyList<string>? AcceptMediaTypes { get; init; }
```

Source: [`src/HelmSharp.Registry/OciRegistryRequest.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryRequest.cs#L40)

Optional Accept media types sent on the request.

```csharp
public IReadOnlyDictionary<string, string>? AdditionalHeaders { get; init; }
```

Source: [`src/HelmSharp.Registry/OciRegistryRequest.cs#L55`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryRequest.cs#L55)

Optional additional non-authentication request headers. Supplying Authorization is rejected so credential scoping remains enforced by the transport.

```csharp
public Func<HttpContent>? ContentFactory { get; init; }
```

Source: [`src/HelmSharp.Registry/OciRegistryRequest.cs#L43`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryRequest.cs#L43)

Optional factory that creates the request content for initial and retried requests.

```csharp
public RegistryCredential? ExplicitCredential { get; init; }
```

Source: [`src/HelmSharp.Registry/OciRegistryRequest.cs#L46`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryRequest.cs#L46)

Optional explicit credential that overrides environment, Helm config, and provider sources for this request.

```csharp
public long? MaxResponseBytes { get; init; }
```

Source: [`src/HelmSharp.Registry/OciRegistryRequest.cs#L49`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryRequest.cs#L49)

Optional per-request response byte limit overriding HelmSharp.Registry.OciRegistryTransportOptions.MaxResponseBytes.

```csharp
public HttpMethod Method { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryRequest.cs#L31`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryRequest.cs#L31)

HTTP method for the request.

```csharp
public string PathAndQuery { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryRequest.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryRequest.cs#L37)

Validated relative path and optional query string.

```csharp
public string Registry { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryRequest.cs#L34`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryRequest.cs#L34)

Normalized registry authority (host and optional explicit port).

## `OciRegistryResponse`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/OciRegistryResponse.cs#L6`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryResponse.cs#L6) |

```csharp
public sealed class OciRegistryResponse : IDisposable
```

Represents a successful OCI registry HTTP response with a byte-bounded content stream.

### Properties

```csharp
public Stream Content { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryResponse.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryResponse.cs#L53)

Byte-bounded response content stream.

```csharp
public long? ContentLength { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryResponse.cs#L39`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryResponse.cs#L39)

Reported response content length, when present.

```csharp
public string? ContentType { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryResponse.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryResponse.cs#L36)

Response media type, when present.

```csharp
public string? Digest { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryResponse.cs#L42`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryResponse.cs#L42)

Value of the Docker-Content-Digest header, when present.

```csharp
public string? Link { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryResponse.cs#L45`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryResponse.cs#L45)

Value of the Link header used for paginated tag listings, when present.

```csharp
public Uri? Location { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryResponse.cs#L50`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryResponse.cs#L50)

Value of the Location header, when present.

```csharp
public HttpStatusCode StatusCode { get; }
```

Source: [`src/HelmSharp.Registry/OciRegistryResponse.cs#L33`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryResponse.cs#L33)

HTTP status code returned by the registry.

### Methods

```csharp
public void Dispose()
```

Source: [`src/HelmSharp.Registry/OciRegistryResponse.cs#L72`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryResponse.cs#L72)

Disposes the response stream and underlying HTTP response.

```csharp
public Task<byte[]> ReadContentAsBytesAsync(CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/OciRegistryResponse.cs#L63`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryResponse.cs#L63)

Reads the remaining bounded response content into a byte array.

## `OciRegistryTransport`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/OciRegistryTransport.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransport.cs#L17) |

```csharp
public sealed class OciRegistryTransport : IDisposable
```

Cancellable OCI Distribution Spec HTTP transport with scoped credential resolution, Bearer/Basic challenge authentication, cross-host redirect credential isolation, TLS/custom CA/mTLS/proxy policy, response byte limits, and redacted error translation.

### Constructors

```csharp
public OciRegistryTransport(HttpMessageHandler httpMessageHandler, RegistryCredentialResolver? credentialResolver = null, OciRegistryTransportOptions? options = null, bool disposeHandler = false)
```

Source: [`src/HelmSharp.Registry/OciRegistryTransport.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransport.cs#L44)

Creates a transport using a caller-supplied System.Net.Http.HttpMessageHandler.

**Parameters:**

- `httpMessageHandler`: Injected HTTP message handler (for example, from IHttpClientFactory or a fake test handler). Standard handlers must disable automatic redirects (AllowAutoRedirect = false).
- `credentialResolver`: Optional credential resolver. Defaults to a resolver without an external provider.
- `options`: Optional transport policy options.
- `disposeHandler`: Whether disposing this transport also disposes httpMessageHandler.

```csharp
public OciRegistryTransport(RegistryCredentialResolver? credentialResolver = null, OciRegistryTransportOptions? options = null)
```

Source: [`src/HelmSharp.Registry/OciRegistryTransport.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransport.cs#L28)

Creates a transport using an internally configured System.Net.Http.SocketsHttpHandler.

### Methods

```csharp
public void Dispose()
```

Source: [`src/HelmSharp.Registry/OciRegistryTransport.cs#L177`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransport.cs#L177)

Disposes the underlying HTTP client.

```csharp
public Task<OciRegistryResponse> SendAsync(OciRegistryRequest request, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/OciRegistryTransport.cs#L68`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransport.cs#L68)

Sends an OCI registry request, handling supported authentication challenges, safe redirects, response byte limits, cancellation, and redacted error translation.

## `OciRegistryTransportOptions`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L7) |

```csharp
public sealed class OciRegistryTransportOptions
```

Configures TLS, custom CA, client certificates, proxy, redirect, and size-limit policies for HelmSharp.Registry.OciRegistryTransport.

### Constants

```csharp
public const int DefaultMaxErrorBodyBytes = 65536
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L19)

Default maximum error response body size in bytes inspected for OCI error codes (64 KiB).

```csharp
public const int DefaultMaxMetadataResponseBytes = 1048576
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L16)

Default maximum metadata and token response size in bytes (1 MiB).

```csharp
public const int DefaultMaxRedirects = 10
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L10)

Default maximum number of HTTP redirects followed per request.

```csharp
public const long DefaultMaxResponseBytes = 104857600L
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L13)

Default maximum response body size in bytes (100 MiB).

```csharp
public const string DefaultUserAgent = "HelmSharp"
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L22`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L22)

Default User-Agent header sent on OCI registry requests.

### Fields

```csharp
public static readonly TimeSpan DefaultRequestTimeout
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L25)

Default per-request timeout.

### Properties

```csharp
public bool AllowPlainHttp { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L31`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L31)

Allows plain HTTP (http://) requests instead of HTTPS. Defaults to false so registry traffic requires TLS unless explicitly opted in for local or development registries.

```csharp
public string? CaFilePath { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L40`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L40)

Optional path to a PEM or DER file containing custom trusted root CA certificates.

```csharp
public X509Certificate2? ClientCertificate { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L52`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L52)

Optional in-memory client certificate for mutual TLS.

```csharp
public string? ClientCertificateFilePath { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L46`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L46)

Optional path to a PEM or PKCS#12 client certificate file for mutual TLS.

```csharp
public string? ClientKeyFilePath { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L49`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L49)

Optional path to a PEM private key file paired with HelmSharp.Registry.OciRegistryTransportOptions.ClientCertificateFilePath.

```csharp
public X509Certificate2Collection? CustomTrustedRoots { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L43`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L43)

Optional in-memory collection of custom trusted root CA certificates.

```csharp
public string? HelmRegistryConfigPath { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L76`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L76)

Optional Helm registry config file path passed to HelmSharp.Registry.RegistryCredentialResolver.

```csharp
public bool InsecureSkipTlsVerify { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L37`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L37)

Explicitly disables TLS server certificate validation. Defaults to false and cannot be combined with custom CA settings.

```csharp
public int MaxErrorBodyBytes { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L73`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L73)

Maximum byte size read from non-success responses when extracting OCI error codes. Defaults to HelmSharp.Registry.OciRegistryTransportOptions.DefaultMaxErrorBodyBytes.

```csharp
public int MaxMetadataResponseBytes { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L70`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L70)

Maximum byte size accepted for authentication token responses. Defaults to HelmSharp.Registry.OciRegistryTransportOptions.DefaultMaxMetadataResponseBytes.

```csharp
public int MaxRedirects { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L64`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L64)

Maximum number of HTTP redirects followed per request. Defaults to HelmSharp.Registry.OciRegistryTransportOptions.DefaultMaxRedirects.

```csharp
public long MaxResponseBytes { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L67`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L67)

Default maximum response payload size in bytes. Defaults to HelmSharp.Registry.OciRegistryTransportOptions.DefaultMaxResponseBytes.

```csharp
public IWebProxy? Proxy { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L61`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L61)

Optional explicit proxy used when HelmSharp.Registry.OciRegistryTransportOptions.UseProxy is true.

```csharp
public TimeSpan RequestTimeout { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L82`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L82)

Per-request timeout when not canceled earlier by the caller. Defaults to HelmSharp.Registry.OciRegistryTransportOptions.DefaultRequestTimeout.

```csharp
public bool UseProxy { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L58`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L58)

Controls whether the internally created HTTP handler uses a proxy (either HelmSharp.Registry.OciRegistryTransportOptions.Proxy or system/environment proxy settings). Defaults to true.

```csharp
public string UserAgent { get; set; }
```

Source: [`src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L79`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/OciRegistryTransportOptions.cs#L79)

Value sent in the User-Agent request header. Defaults to HelmSharp.Registry.OciRegistryTransportOptions.DefaultUserAgent.

## `RegistryCredential`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/RegistryCredential.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/RegistryCredential.cs#L4) |

```csharp
public sealed class RegistryCredential
```

Username and password or access token for one registry.

### Constructors

```csharp
public RegistryCredential(string username, string password)
```

Source: [`src/HelmSharp.Registry/RegistryCredential.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/RegistryCredential.cs#L7)

Creates an in-memory credential without persisting it.

### Properties

```csharp
public string Password { get; }
```

Source: [`src/HelmSharp.Registry/RegistryCredential.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/RegistryCredential.cs#L19)

Secret used for registry authentication.

```csharp
public string Username { get; }
```

Source: [`src/HelmSharp.Registry/RegistryCredential.cs#L16`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/RegistryCredential.cs#L16)

## `RegistryCredentialResolver`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/RegistryCredentialResolver.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/RegistryCredentialResolver.cs#L7) |

```csharp
public sealed class RegistryCredentialResolver
```

Resolves credentials for a registry from explicit input, the environment, Helm config, or a provider.

### Constructors

```csharp
public RegistryCredentialResolver(IRegistryCredentialProvider? provider = null)
```

Source: [`src/HelmSharp.Registry/RegistryCredentialResolver.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/RegistryCredentialResolver.cs#L14)

Creates a resolver with an optional host-scoped provider as the last source.

### Methods

```csharp
public Task<RegistryCredential?> ResolveAsync(string registry, RegistryCredential? explicitCredential = null, string? helmConfigPath = null, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/RegistryCredentialResolver.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/RegistryCredentialResolver.cs#L32)

Returns the first credential for the registry, or null when no source has a match.

**Parameters:**

- `registry`: Registry hostname or IP address, optionally with a port.
- `explicitCredential`: Credential explicitly supplied for this registry operation.
- `helmConfigPath`: Optional Helm config path. Defaults to the value of HELM_REGISTRY_CONFIG when omitted.
- `cancellationToken`: Cancellation token for config reads and provider lookups.

**Exceptions:**

- `System.ArgumentException`: The registry authority is invalid.
- `System.IO.InvalidDataException`: The applicable credential source is invalid or uses unsupported settings.

## `RegistryCredentialStoreException`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/RegistryCredentialStoreException.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/RegistryCredentialStoreException.cs#L4) |

```csharp
public sealed class RegistryCredentialStoreException : Exception
```

Thrown when a registry credential store cannot securely access, store, or remove credentials.

### Constructors

```csharp
public RegistryCredentialStoreException(string message)
```

Source: [`src/HelmSharp.Registry/RegistryCredentialStoreException.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/RegistryCredentialStoreException.cs#L7)

Creates a credential store exception with a redacted diagnostic message.

```csharp
public RegistryCredentialStoreException(string message, Exception? innerException)
```

Source: [`src/HelmSharp.Registry/RegistryCredentialStoreException.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/RegistryCredentialStoreException.cs#L13)

Creates a credential store exception with a redacted diagnostic message and inner cause.

## `SecureRegistryCredentialStore`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/SecureRegistryCredentialStore.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/SecureRegistryCredentialStore.cs#L7) |

```csharp
public sealed class SecureRegistryCredentialStore : IRegistryCredentialStore
```

Stores registry credentials in an OS-backed secure credential store and fails closed when no secure store is available, unless insecure plaintext fallback is explicitly enabled.

### Constructors

```csharp
public SecureRegistryCredentialStore(SecureRegistryCredentialStoreOptions? options = null)
```

Source: [`src/HelmSharp.Registry/SecureRegistryCredentialStore.cs#L18`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/SecureRegistryCredentialStore.cs#L18)

Creates a credential store backed by the current operating system's secure secret store.

**Parameters:**

- `options`: Optional configuration for service scoping, storage directory, and explicit insecure fallback.

### Methods

```csharp
public Task<RegistryCredential?> GetAsync(string authority, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/SecureRegistryCredentialStore.cs#L41`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/SecureRegistryCredentialStore.cs#L41)

Returns the credential stored for the normalized registry authority, or null when none exists.

**Parameters:**

- `authority`: Registry hostname or bracketed IPv6 address, optionally with a port.
- `cancellationToken`: Cancellation token for the storage lookup.

**Exceptions:**

- `System.ArgumentException`: The registry authority is invalid.
- `HelmSharp.Registry.RegistryCredentialStoreException`: No secure OS credential store is available or the stored entry cannot be read.

```csharp
public Task<bool> RemoveAsync(string authority, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/SecureRegistryCredentialStore.cs#L102`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/SecureRegistryCredentialStore.cs#L102)

Removes the credential for the normalized registry authority and returns true when one was removed.

**Parameters:**

- `authority`: Registry hostname or bracketed IPv6 address, optionally with a port.
- `cancellationToken`: Cancellation token for the storage deletion.

**Exceptions:**

- `System.ArgumentException`: The registry authority is invalid.
- `HelmSharp.Registry.RegistryCredentialStoreException`: No secure OS credential store is available or the credential cannot be removed.

```csharp
public Task SetAsync(string authority, RegistryCredential credential, CancellationToken cancellationToken = default)
```

Source: [`src/HelmSharp.Registry/SecureRegistryCredentialStore.cs#L75`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/SecureRegistryCredentialStore.cs#L75)

Saves or replaces the credential for the normalized registry authority.

**Parameters:**

- `authority`: Registry hostname or bracketed IPv6 address, optionally with a port.
- `credential`: Credential to store for the normalized authority.
- `cancellationToken`: Cancellation token for the storage write.

**Exceptions:**

- `System.ArgumentException`: The registry authority is invalid.
- `System.ArgumentNullException`: The credential is null.
- `HelmSharp.Registry.RegistryCredentialStoreException`: No secure OS credential store is available or the credential cannot be persisted.

## `SecureRegistryCredentialStoreOptions`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Registry` |
| Kind | `class` |
| Source | [`src/HelmSharp.Registry/SecureRegistryCredentialStoreOptions.cs#L4`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/SecureRegistryCredentialStoreOptions.cs#L4) |

```csharp
public sealed class SecureRegistryCredentialStoreOptions
```

Configures OS-backed secure registry credential storage and optional insecure fallback behavior.

### Constants

```csharp
public const string DefaultServiceName = "HelmSharp.Registry"
```

Source: [`src/HelmSharp.Registry/SecureRegistryCredentialStoreOptions.cs#L7`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/SecureRegistryCredentialStoreOptions.cs#L7)

Default service identifier used to scope entries in the OS credential store.

### Properties

```csharp
public bool AllowInsecurePlaintextFallback { get; set; }
```

Source: [`src/HelmSharp.Registry/SecureRegistryCredentialStoreOptions.cs#L25`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/SecureRegistryCredentialStoreOptions.cs#L25)

Explicitly opts in to an unencrypted file fallback when no secure OS credential store is available. Defaults to false so unsupported hosts fail closed without writing plaintext secrets.

```csharp
public string ServiceName { get; set; }
```

Source: [`src/HelmSharp.Registry/SecureRegistryCredentialStoreOptions.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/SecureRegistryCredentialStoreOptions.cs#L13)

Service identifier used to scope entries in the OS credential store. Allowed characters are ASCII letters, digits, '.', '-', '_', and ':'.

```csharp
public string? StorageDirectory { get; set; }
```

Source: [`src/HelmSharp.Registry/SecureRegistryCredentialStoreOptions.cs#L19`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Registry/SecureRegistryCredentialStoreOptions.cs#L19)

Optional directory for encrypted Windows DPAPI credential blobs or explicit insecure fallback storage. Defaults to a user-local HelmSharp registry directory when omitted.
