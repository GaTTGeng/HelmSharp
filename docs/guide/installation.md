# Install HelmSharp

HelmSharp targets `net8.0`, `net9.0`, and `net10.0`. Every package in an application should use the same HelmSharp version; the examples below use `2.3.0`.

## .NET 8 and .NET 9 deprecation notice

HelmSharp 2.3.0 retains `net8.0`, `net9.0`, and `net10.0`. The .NET 8 and .NET 9 assets are planned for removal in a subsequent major release. Under the [.NET 8/9 retirement policy](../target-framework-decision.md#net-8-and-net-9-retirement), a stable minor release must first carry this prominent notice and retain these assets. A subsequent major may remove them only at least 14 days after publication of the immediately preceding stable release, with no known blocking regression outstanding.

To migrate, install the latest supported .NET 10 SDK, change the application target to `net10.0`, update CI and runtime/container images, and restore, rebuild, and test the application. If you cannot retarget yet, keep all HelmSharp packages pinned to a compatible 2.x release. Microsoft support for .NET 8 and 9 has ended; the presence of compatible packages does not extend runtime servicing.

## Pick the smallest package for the job

| You need to… | Install | What it owns |
| --- | --- | --- |
| Load a chart, merge values, and render YAML | `HelmSharp.Chart` and `HelmSharp.Engine` | Chart files, values, and template rendering. |
| Run template, install, upgrade, rollback, or history operations | `HelmSharp.Action` | The high-level client and its dependent packages. |
| Apply YAML that is already rendered | `HelmSharp.Kube` | Kubernetes apply, delete, identity, and readiness helpers. |
| Search, pull, or index traditional HTTP chart repositories | `HelmSharp.Repo` | Repository configuration, cache, search, and pull operations. |

Most services that own a deployment start with `HelmSharp.Action`:

```powershell
dotnet add package HelmSharp.Action --version 2.3.0
```

A preview tool should depend on the smaller rendering pair instead:

```powershell
dotnet add package HelmSharp.Chart --version 2.3.0
dotnet add package HelmSharp.Engine --version 2.3.0
```

`HelmSharp.Action` already references the rendering, Kubernetes, release, repository, storage, registry, and post-renderer packages. Do not add those packages separately unless your code needs their lower-level APIs.

## What HelmSharp needs at runtime

Rendering needs a readable chart directory or `.tgz` archive. It does not invoke, bundle, or require the `helm` executable.

Cluster-changing operations need the same prerequisites as any Kubernetes .NET client: a reachable API server, credentials, and RBAC permissions for the resources and release Secrets they manage. Supply these through your application's `IHelmOptionsProvider` and request objects; do not make a web request choose arbitrary local kubeconfig paths.

## Verify the installation

Follow [Render a chart](first-render.md) for a program that reads a local chart and writes manifests to standard output. If the application will deploy, continue with [Install and upgrade releases](release-workflows.md) to put dry-run and result handling around that operation.

## Direct-use packages

These packages are usually extension points, not first choices for an application:

| Package | Use it directly when… |
| --- | --- |
| `HelmSharp.Release` | You need the release model or store independently of `HelmClient`. |
| `HelmSharp.Storage` | You are implementing a custom `IHelmReleaseStore`. |
| `HelmSharp.PostRenderer` | You are implementing a deterministic manifest transformation. |
| `HelmSharp.Registry` | You need the [OCI client](../packages/registry.md) to pull or push charts or list tags. |

Under the [2.x versioning policy](../versioning.md), public members of stable packages are stable by default, including lower-level APIs. Experimental APIs must be explicitly marked and require opt-in. See the [Helm compatibility guide](../helm-compatibility.md) for supported behavior and limitations.
