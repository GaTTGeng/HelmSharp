![HelmSharp](https://raw.githubusercontent.com/GaTTGeng/HelmSharp/master/docs/public/wordmark.svg)

[![CI](https://github.com/GaTTGeng/HelmSharp/actions/workflows/ci.yml/badge.svg)](https://github.com/GaTTGeng/HelmSharp/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/HelmSharp.Action.svg)](https://www.nuget.org/packages/HelmSharp.Action)
[![NuGet Downloads](https://img.shields.io/nuget/dt/HelmSharp.Action.svg)](https://www.nuget.org/packages/HelmSharp.Action)
[![License](https://img.shields.io/github/license/GaTTGeng/HelmSharp.svg)](LICENSE)

[简体中文](README.zh-CN.md)

HelmSharp is a managed .NET library for rendering Helm-style charts and driving Kubernetes release workflows without invoking the `helm` executable. It is intended for applications that need Helm-like behavior inside a .NET process: template rendering, values merging, chart packaging, repository operations, and release lifecycle operations against Kubernetes.

The project is under active development. M1 (Helm template parity), M2 (chart packaging and repository parity), M3 (release lifecycle parity), and M4 (Kubernetes apply, wait, and cleanup semantics) are verified with focused fixtures, controlled Kubernetes API tests, a disposable kind lifecycle lane, and selected public Helm charts. Later milestones expand OCI registry support, public SDK hardening, and Sprig/renderer compatibility.

The examples target HelmSharp **2.3.0**. Use the same version for all HelmSharp packages. Before upgrading, review the [plugin source, Kubernetes version and rendering changes](https://github.com/GaTTGeng/HelmSharp/blob/2.2.0/CHANGELOG.md#220---2026-12-14).

Documentation site: [https://gattgeng.github.io/HelmSharp/](https://gattgeng.github.io/HelmSharp/)

The documentation now includes workflow guides, realistic integration examples, package-by-package guidance, and generated API reference pages for public types and members.

## .NET 8 and .NET 9 deprecation notice

HelmSharp 2.3.0 retains `net8.0`, `net9.0`, and `net10.0`. The .NET 8 and .NET 9 assets are planned for removal in a subsequent major release. Under the [.NET 8/9 retirement policy](docs/target-framework-decision.md#net-8-and-net-9-retirement), a stable minor release must first carry this prominent notice and retain these assets. A subsequent major may remove them only at least 14 days after publication of the immediately preceding stable release, with no known blocking regression outstanding.

To migrate, install the latest supported .NET 10 SDK, change the application target to `net10.0`, update CI and runtime/container images, and restore, rebuild, and test the application. If you cannot retarget yet, keep all HelmSharp packages pinned to a compatible 2.x release. Microsoft support for .NET 8 and 9 has ended; the presence of compatible packages does not extend runtime servicing.

## Packages

This repository is organized as several NuGet packages:

| Package | Purpose |
| --- | --- |
| [`HelmSharp.Action`](https://www.nuget.org/packages/HelmSharp.Action) | High-level Helm client API and release operations. |
| [`HelmSharp.Chart`](https://www.nuget.org/packages/HelmSharp.Chart) | Chart loading, values merging, YAML helpers, chart metadata. |
| [`HelmSharp.Engine`](https://www.nuget.org/packages/HelmSharp.Engine) | Helm-style template rendering. |
| [`HelmSharp.Kube`](https://www.nuget.org/packages/HelmSharp.Kube) | Kubernetes manifest apply/delete/wait helpers. |
| [`HelmSharp.Release`](https://www.nuget.org/packages/HelmSharp.Release) | Helm release storage records backed by Kubernetes Secrets. |
| [`HelmSharp.Repo`](https://www.nuget.org/packages/HelmSharp.Repo) | Chart repository, index, pull, and search helpers. |
| [`HelmSharp.Registry`](https://www.nuget.org/packages/HelmSharp.Registry) | Registry-related extension point package. |
| [`HelmSharp.Storage`](https://www.nuget.org/packages/HelmSharp.Storage) | Storage extension point package. |
| [`HelmSharp.PostRenderer`](https://www.nuget.org/packages/HelmSharp.PostRenderer) | Post-renderer extension point package. |

For most applications, start with `HelmSharp.Action`.

## Requirements

- .NET 8, .NET 9, and .NET 10 SDKs for building all target frameworks locally.
- A Kubernetes cluster and kubeconfig for release install, upgrade, rollback, uninstall, and status operations.
- No `helm` binary is required.
- Supported package target frameworks: `net8.0`, `net9.0`, and `net10.0`.
- .NET Framework is not supported unless a future release adds a `netstandard` target.

## Installation

```powershell
dotnet add package HelmSharp.Action
```

For lower-level use cases:

```powershell
dotnet add package HelmSharp.Chart
dotnet add package HelmSharp.Engine
```

## Quick Start

Render a local chart:

```csharp
using HelmSharp.Action;

var client = new HelmClient(new StaticHelmOptionsProvider());

var result = await client.TemplateAsync(new HelmTemplateRequest
{
    ReleaseName = "demo",
    Namespace = "default",
    Chart = @"C:\charts\my-chart",
    SetValues = new Dictionary<string, string>
    {
        ["image.tag"] = "1.2.3",
        ["replicaCount"] = "2"
    }
});

Console.WriteLine(result.StandardOutput);

sealed class StaticHelmOptionsProvider : IHelmOptionsProvider
{
    public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult(new HelmExecutionOptions
        {
            DefaultNamespace = "default",
            FieldManager = "helmsharp"
        });
}
```

More complete examples are available in [examples](examples/README.md).

Install or upgrade a release:

```csharp
var result = await client.UpgradeInstallAsync(new HelmUpgradeInstallRequest
{
    ReleaseName = "demo",
    Namespace = "default",
    Chart = @"C:\charts\my-chart",
    CreateNamespace = true,
    Wait = true,
    TimeoutSeconds = 300
});

if (result.ExitCode != 0)
{
    Console.Error.WriteLine(result.StandardError);
}
else
{
    Console.WriteLine(result.StandardOutput);
}
```

Run a dry run without mutating the cluster:

```csharp
await foreach (var line in client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
{
    ReleaseName = "demo",
    Namespace = "default",
    Chart = @"C:\charts\my-chart",
    DryRun = true
}))
{
    Console.WriteLine(line);
}
```

## Supported Capabilities

The list below describes the current `master` branch. See the version note above before using M2 APIs from NuGet.

- Chart loading from directories and `.tgz` archives.
- `values.yaml`, inline values, `--set`, `--set-string`, `--set-json`, and `--set-file`-style value overrides.
- Helm-style template rendering for common control flow and functions.
- Helm-compatible chart packaging with `.helmignore`, version/appVersion overrides, dependencies, and safe archive layout.
- Traditional HTTP repository config/cache management, index generation/merge, offline search, semantic-version pull, digest verification, and safe extraction.
- Dependency list/update/build with Helm-compatible `Chart.lock`, repository aliases, chart aliases, and local `file://` dependencies.
- Managed Kubernetes apply/delete/wait operations for common Kubernetes resources.
- Helm v3-compatible release history stored in Kubernetes Secrets, including failed and retained-uninstall revisions.
- Install, upgrade, uninstall, rollback, status, history, manifest, values, hooks, notes, and test-oriented APIs with revision-aware inspection, lifecycle timeouts, atomic recovery, and deterministic hook execution.

See the [chart packaging and repository workflow guide](docs/guide/chart-distribution.md) for complete examples. For OpenPGP signing and verification, see the [chart provenance guide](docs/guide/chart-provenance.md). OCI registry parity remains planned.

## Compatibility Validation

HelmSharp uses focused fixture charts and selected public charts to compare managed rendering with `helm template`. These tests prevent regressions in the behaviors they exercise; they do not certify every Helm chart or every Sprig function.

The maintained [template-function compatibility matrix](docs/template-function-compatibility.md) records the exact Helm/Sprig baseline and the status of every exposed function.

For supported behavior, known boundaries, and guidance for validating a production chart, see [Helm Compatibility](docs/helm-compatibility.md).

## Known Scope

HelmSharp is not a full Helm CLI clone. An unimplemented template function produces a path-aware rendering diagnostic; it is not silently substituted. Kubernetes apply/delete discovers resource kinds from the target cluster for kinds outside the typed client surface, while readiness handling remains selective. Advanced Helm behaviors, plugins, some provenance interoperability scenarios, and OCI authentication flows may need additional implementation.

## Documentation

- [Documentation site](https://gattgeng.github.io/HelmSharp/)
- [Getting started](docs/getting-started.md)
- [Guide: installation and rendering](docs/guide/installation.md)
- [Guide: release workflows](docs/guide/release-workflows.md)
- [Examples: render preview API](docs/examples/render-preview-api.md)
- [Package guide: HelmSharp.Action](docs/packages/action.md)
- [Generated API reference](docs/api/index.md)
- [API overview](docs/api-overview.md)
- [Versioning and compatibility policy](docs/versioning.md)
- [Helm compatibility and validation](docs/helm-compatibility.md)
- [Roadmap](docs/roadmap.md)
- [Support](SUPPORT.md)
- [GitHub releases](https://github.com/GaTTGeng/HelmSharp/releases)

## Build

```powershell
dotnet restore HelmSharp.sln
dotnet build HelmSharp.sln --configuration Release --no-restore
dotnet test HelmSharp.sln --configuration Release --no-build --no-restore
```

## Pack

```powershell
dotnet pack HelmSharp.sln --configuration Release --no-build --output artifacts/packages
```

The NuGet package metadata is defined in `src/Directory.Build.props`. The package README is packed from this file.

## Continuous Integration and Release

This repository includes GitHub Actions workflows:

- `.github/workflows/ci.yml` restores, builds, tests, packs, and uploads package artifacts on pushes and pull requests.
- `.github/workflows/deploy-docs.yml` builds the VitePress documentation site and deploys it to GitHub Pages on pushes to `master`.
- `.github/workflows/release-nuget.yml` packs release packages and can publish them to NuGet.org.

NuGet.org publishing is handled by maintainers through the release workflow.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for development steps and [project governance](docs/governance.md) for review, release and maintainer responsibilities. The [backup maintainer checklist](docs/backup-maintainer.md) covers handoff drills and periodic reviews.

## Security

Please report security issues privately. See [SECURITY.md](SECURITY.md).

## License

HelmSharp is licensed under the [MIT License](LICENSE).
