# HelmSharp.Repo

`HelmSharp.Repo` manages traditional HTTP chart repositories: local repository definitions, cached indexes, search, digest-checked pull, and `index.yaml` generation.

```powershell
dotnet add package HelmSharp.Repo --version 2.1.0
```

`HelmChartRepository` is the primary API. Give long-running services explicit `HelmRepositoryOptions` paths so repositories, credentials, and cached indexes are not shared between tenants or concurrent jobs. The keyword-only `SearchRepoAsync` overload reads configured cached indexes and does not access the network. The overload that accepts a repository URL fetches and caches that repository index before searching.

`HelmRepoIndexer` writes repository metadata, while `HelmPullRequest` describes a pull and optional safe extraction. For a chart resolved through a repository index that publishes a digest, `VerifyDigest` validates the downloaded archive by default. A direct `.tgz` URL has no index-provided digest, so pin and validate its content separately. Traditional HTTP repositories, local dependencies, and semantic-version selection are in scope. OCI authentication and provenance verification are not.

See [Chart delivery](../guide/chart-distribution.md) for complete flows and the [generated Repo API](../api/generated/repo.md) for members.

## Chart version traces (unreleased)

Subscribe to the `HelmSharp.Repo` activity source with a .NET `ActivityListener` or your OpenTelemetry configuration. HelmSharp does not install a listener or exporter. With no subscriber, no span is created.

A sampled lookup during a chart pull emits one internal `helmsharp.chart.version.resolve` span. It measures the choice of a single chart version from an already loaded index, whether by exact version, constraint or latest stable version. It does not cover fetching the index, downloading the archive, direct archive or OCI pulls, or repository searches.

The span follows the current trace. When all data is requested, HelmSharp sets only the status (`Ok` or `Error`). It adds no status description, tags, events, links or baggage. Chart names, versions, URLs, paths, credentials and exception details are not attached. Callers still receive the original result or exception.
