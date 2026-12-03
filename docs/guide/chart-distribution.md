# Package charts and manage dependencies

HelmSharp supports the traditional HTTP chart-repository workflow in managed code: package a chart, produce `index.yaml`, manage isolated repository state, pull an archive, and resolve dependencies. It does not require the Helm CLI at runtime.

::: warning Scope of this guide
This guide covers traditional HTTP chart repositories. For OCI registry authentication, validated OCI push/pull, and scoped tag listing, see [HelmSharp.Registry](../packages/registry.md) and the [OCI compatibility contract](../helm-compatibility.md#oci-registry-push-pull-tag-listing-and-interoperability-contract). For chart signing and signature verification, see [Chart provenance and signing](chart-provenance.md).
:::

## Package a chart

Use the request overload when the build needs metadata overrides or a dependency refresh:

<<< @/snippets/HelmSharp.DocsSnippets/Snippets.cs#package-chart{csharp}

`Version` and `AppVersion` change the packaged `Chart.yaml`, not the source file. The archive is named `<chart-name>-<version>.tgz`, has one chart root, includes nested charts and CRDs, and skips symbolic links. `.helmignore` supports file, directory, `*`, `?`, character-class, rooted, and `!` negation patterns; `**` is rejected explicitly.

## Produce repository metadata

Place the chart archives in a directory and create its index:

<<< @/snippets/HelmSharp.DocsSnippets/Snippets.cs#repository-index{csharp}

`Url` is the package base URL. `MergeIndexPath` retains historical entries that are no longer in the directory. Set `FailOnInvalidPackage` when an invalid archive must stop a publish; otherwise inspect diagnostics for skipped packages. `OutputPath` defaults to `index.yaml` under `DirectoryPath`.

## Isolate repository state in a service

Do not let tenants, tests, or concurrent jobs share repository config and cache directories.

```csharp
using var repository = new HelmChartRepository(new HelmRepositoryOptions
{
    RepositoryConfigPath = Path.Combine(tenantRoot, "repositories.yaml"),
    CacheDirectory = Path.Combine(tenantRoot, "cache")
});
```

The repository config stores definitions; cached indexes use `<repository-name>-index.yaml`. If paths are omitted, Helm-compatible environment variables and platform defaults are used. The keyword-only `SearchRepoAsync` overload searches those configured caches without a network request. The overload that accepts a repository URL fetches and caches that repository index before searching.

## Pull a chart safely

<<< @/snippets/HelmSharp.DocsSnippets/Snippets.cs#pull-chart{csharp}

The pull request accepts `repo/chart`, a chart name plus `RepositoryUrl`, or a direct `https://…tgz` URL. The downloaded archive is stored under `Destination`. When `Untar` is enabled, `UntarDirectory` selects the extraction root; otherwise `Destination` is the extraction root. Extraction rejects entries that escape the selected root. Credentials stay on the repository origin by default. Enable `PassCredentialsAll` only when a trusted repository intentionally redirects archives to another authenticated origin.

Chart archives are also bounded by decompression resource limits (`HelmChartArchiveLimits`): compressed input size, total decompressed bytes (tar headers and payloads alike), per-entry bytes, entry count, decompression ratio, and packaged dependency depth. Downloads abort as soon as the compressed-input limit is crossed instead of buffering an oversized response, and pull extraction applies the budgets before any archive traversal. The defaults fit real-world public charts; raise them through `HelmRepositoryOptions.ArchiveLimits` or `HelmChartLoader.LoadAsync` overloads only for trusted chart sources. A budget violation throws `ChartArchiveLimitExceededException` and extraction output is cleaned up on failure.

## Make dependency builds reproducible

Declare aliases and local references in `Chart.yaml` as usual:

```yaml
dependencies:
  - name: redis
    alias: cache
    version: ~18.0.0
    repository: "@stable"
  - name: shared-templates
    version: 1.2.3
    repository: file://../shared-templates
```

An alias changes both the subchart identity and its values key, so the first dependency receives values under `cache:`, not `redis:`. `DependencyUpdateAsync` resolves constraints, refreshes dependencies, and writes `Chart.lock`. `DependencyBuildAsync` is the CI path: it verifies the lock against `Chart.yaml`, restores the exact locked versions, and does not rewrite the lock.

<<< @/snippets/HelmSharp.DocsSnippets/Snippets.cs#dependency-update{csharp}

<<< @/snippets/HelmSharp.DocsSnippets/Snippets.cs#dependency-build{csharp}

Run `DependencyListAsync` before packaging when you need to surface missing, wrong-version, unpacked, or inconsistent dependencies to a user. High-level client methods return `CommandResult`; lower-level repository methods throw exceptions. [Troubleshoot failures](error-handling.md) explains how to preserve both kinds of diagnostics.
