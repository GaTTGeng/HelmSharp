# Public API index

Use this index to look up a type or member after choosing a workflow. Roslyn inspects the supported projects across their target frameworks. The generated pages show namespaces, type kinds, full C# signatures, source links and available XML comments. The index is not complete reference documentation: a declaration without a comment has no generated explanation.

The index is generated from the current source branch and can differ from a published NuGet package. For a version-pinned application, use that package version's release notes and source. The [2.x stability inventory](stability.md) lists each package’s classification, extension interfaces and release-specific evidence.

## Start with the package guide

| Package | Curated guide | Generated index |
| --- | --- | --- |
| `HelmSharp.Action` | [Package guide](../packages/action.md) | [API](generated/action.md) |
| `HelmSharp.Chart` | [Package guide](../packages/chart.md) | [API](generated/chart.md) |
| `HelmSharp.Engine` | [Package guide](../packages/engine.md) | [API](generated/engine.md) |
| `HelmSharp.Kube` | [Package guide](../packages/kube.md) | [API](generated/kube.md) |
| `HelmSharp.Release` | [Package guide](../packages/release.md) | [API](generated/release.md) |
| `HelmSharp.Repo` | [Package guide](../packages/repo.md) | [API](generated/repo.md) |
| `HelmSharp.Registry` | [Package guide](../packages/registry.md) | [API](generated/registry.md) |
| `HelmSharp.Storage` | [Package guide](../packages/storage.md) | [API](generated/storage.md) |
| `HelmSharp.PostRenderer` | [Package guide](../packages/post-renderer.md) | [API](generated/postrenderer.md) |

## Read a page in this order

1. Start with a [package guide](../api-overview.md) to confirm the abstraction belongs in your application.
2. Match the signature and target framework to your code. Follow the source link for implementation details.
3. Return to a guide or example when a member changes cluster state, values precedence, or compatibility behavior.

## Template function APIs

For chart rendering, start with `HelmTemplateRenderer` in the [Engine index](generated/engine.md). Internal helpers that implement Helm and Sprig template functions are not public entry points.

## Regenerate after public API changes

From the repository root, restore the solution with the .NET 8, 9 and 10 SDKs installed. Use Python 3 for the read-only check and PowerShell 7 for regeneration.

```powershell
dotnet restore HelmSharp.sln
dotnet test tests/HelmSharp.ApiIndex.Tests --configuration Release --no-restore
python3 scripts/check_api_index.py
```

The check runs `tools/HelmSharp.ApiIndex` in Release mode with temporary output directories. It compares the Markdown files byte for byte, including source line numbers. Exit code 0 means both languages match, 1 reports changed, missing or obsolete pages, and 2 means the check could not finish. This is a local check, not a required CI step.

Even a change that only moves a declaration can make a source link stale. To refresh both languages, run:

```powershell
pwsh docs/scripts/generate-api-reference.ps1
python3 scripts/check_api_index.py
git status --short -- docs/api/generated docs/zh/api/generated
```

Review and commit both sets of changes, including new and removed pages. A full run prunes obsolete Markdown files. Use `-Project HelmSharp.Action` for a single package while iterating, not for the final check.
