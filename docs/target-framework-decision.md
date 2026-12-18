# Target framework decision record

## .NET 8 and .NET 9 retirement

HelmSharp 2.3.0 retains `net8.0`, `net9.0`, and `net10.0`. The .NET 8 and .NET 9 assets are planned for removal in a subsequent major release. Under the [target-specific retirement policy](versioning.md#deprecation-and-migration), a stable minor release must first carry this prominent notice and retain these assets. A subsequent major may remove them only at least 14 days after publication of the immediately preceding stable release, with no known blocking regression outstanding.

To migrate, install the latest supported .NET 10 SDK, change the application target to `net10.0`, update CI and runtime/container images, and restore, rebuild, and test the application. If you cannot retarget yet, keep all HelmSharp packages pinned to a compatible 2.x release. Microsoft support for .NET 8 and 9 has ended; the presence of compatible packages does not extend runtime servicing.

## Historical research proposal

The research below predates the retirement notice and does not set its current timing.

**Proposed for review · 2026-12-13 · [M7 research #395](https://github.com/GaTTGeng/HelmSharp/issues/395)**

Keep the [current 2.x package targets](guide/installation.md) unchanged. Recommend .NET 10 LTS for new deployments. Test .NET 11 as a **consumer** before adding another library target: the existing packages already render the sample chart on that host. Do not commit to a legacy port without a concrete host and a maintained dependency path. No support, deprecation or release decision has been made.

[Microsoft’s lifecycle table](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) puts the end of servicing for both .NET 8 and 9 on 2026-11-10. .NET 10 LTS and 11 STS both run to 2028-11-14. Retaining a NuGet asset does not extend runtime security servicing.

## What changes for consumers?

These are scenarios inferred from [the examples](https://github.com/GaTTGeng/HelmSharp/tree/3b91221ce8653cff64af71b8968c64d0218b3327/examples) and package boundaries, **not a consumer survey**.

| Host | Requirement and evidence |
| --- | --- |
| Preview service or build tool | `Chart` + `Engine` render without a cluster. In a fresh `net11.0` console project, reference only `HelmSharp.Action` version `[2.1.0]`, copy `examples/RenderChart/Program.cs` and pass the absolute path to `examples/sample-chart`. All nine HelmSharp packages selected `lib/net10.0` in `obj/project.assets.json`; the output contained the `my-release-sample` Deployment. This tests fallback, not native .NET 11 packaging. |
| Deployment service or operator | `Action` brings the full graph. Check Kubernetes apply/wait, persisted releases and provenance before claiming another supported host. The existing [kind job](https://github.com/GaTTGeng/HelmSharp/blob/3b91221ce8653cff64af71b8968c64d0218b3327/.github/workflows/kind-lifecycle.yml) runs on `net8.0` only. Both example projects also target 8. |
| Desktop add-in on .NET Framework | Loading the current packages in-process is blocked. First establish whether the host can run a supported .NET worker out of process or needs an in-process, render-only subset. No Windows runtime validation is claimed. |

### Candidate effects

For each set below, the SDK 11.0.101 copy of `NuGet.Frameworks` was queried with `FrameworkReducer.GetNearest` on the host and available library TFMs parsed by `NuGetFramework.ParseFolder`. This models asset selection, not binary or behavioral compatibility.

| Library targets | .NET 8 host | .NET 9 host | .NET 11 host | Library builds / main test runs |
| --- | --- | --- | --- | --- |
| 8, 9, 10 today | 8 | 9 | 10 | 27 / 3 |
| 9, 10 | none | 9 | 10 | 18 / 2 |
| 8, 10 | 8 | 8 | 10 | 18 / 2 |
| 10 only | none | none | 10 | 9 / 1 |
| 8, 9, 10, 11 | 8 | 9 | 11 | 36 / 4 |

A .NET 10 host selects 10 throughout; `net48` selects nothing. **Treat withdrawal of a documented target as major-only, not a minor update**, even where NuGet falls back. This is a conservative application of the [2.x compatibility policy](versioning.md) ([#292](https://github.com/GaTTGeng/HelmSharp/issues/292)), not an explicit TFM clause. End of servicing alone is not the security exception. If maintainers accept a future withdrawal, propose equivalent prominent migration notices for at least one stable minor and six months before the next eligible major. An additive asset is a minor candidate only if existing contracts and asset selection behavior remain compatible.

## Dependency and prototype evidence

Trials used Linux x64, SDK 11.0.101 and disposable copies of [3b91221](https://github.com/GaTTGeng/HelmSharp/tree/3b91221ce8653cff64af71b8968c64d0218b3327). No project files were retargeted.

- [KubernetesClient 21.0.41](https://www.nuget.org/packages/KubernetesClient/21.0.41) ships only 8, 9 and 10 assets. Kube, Release and Storage reference it directly; Action depends on all three. The native 11 prototype selected its 10 assembly.
- [YamlDotNet 18.1.0](https://www.nuget.org/packages/YamlDotNet/18.1.0) (Chart, Engine, Registry, Repo) and [BouncyCastle.Cryptography 2.7.0](https://www.nuget.org/packages/BouncyCastle.Cryptography/2.7.0) (Action) selected `net10.0` and `net6.0` respectively on 11. Both ship `netstandard2.0` and Framework assets (`net47` and `net461` respectively); neither resolves the Kubernetes blocker.
- For **each** of `netstandard2.0` and `net48`, `dotnet restore src/HelmSharp.Action -p:TargetFrameworks=<tfm>` returned NU1202 for KubernetesClient. Independently, `dotnet build src/HelmSharp.Chart -p:TargetFrameworks=<tfm> -p:LangVersion=latest` still fails: the current references lack `System.Formats.Tar` (CS0234), `IsExternalInit` for init accessors (CS0518) and overridable span/memory stream reads (CS0115). A compiler upgrade alone cannot port the gzip/tar reader or archive guards. Also audit generated regexes, async streams and `Process.WaitForExitAsync` before estimating a wider port.

~~~bash
# In a disposable archive of 3b91221, with SDK 11.0.101
p=tests/HelmSharp.Tests/HelmSharp.Tests.csproj
opts=(-p:TargetFrameworks=net11.0 -m:1 -p:UseSharedCompilation=false)
dotnet restore "$p" "${opts[@]}"
dotnet build "$p" "${opts[@]}" -c Release --no-restore
dotnet test "$p" "${opts[@]}" -c Release --no-build --no-restore \
  --filter 'FullyQualifiedName~HelmChartLoaderTests|FullyQualifiedName~HelmProvenanceTests|FullyQualifiedName~HelmV3ReleaseStorageTests|FullyQualifiedName~TemplateParserTests'
for lib in src/*/*.csproj; do
  dotnet pack "$lib" "${opts[@]}" -c Release --no-build --no-restore -o "$PWD/out"
done
~~~

Native 11: all nine libraries and the test project built. **294 passed, 8 skipped** in the focused run without the Helm CLI; no kind or full parity claim. One local run with two logical processors exposed to .NET took 54 s to build and 213 s to test; do not add these serial wall times to a hosted job. This does not test the full solution or API-index tool on SDK 11.

## Cost and next decision

[Hosted CI at the same commit](https://github.com/GaTTGeng/HelmSharp/actions/runs/49142698868/job/151171068009) took 246 s (restore 7, build 31, test 179, pack 3; remainder setup and reporting). The main tests passed 1,502 and skipped 8 per target; durations were 171/168/174 s for 8/9/10. The separate .NET 10 API-index run passed 46 in 86 s. These ran concurrently: adding or removing one main test run does **not** add or save its whole duration in wall time.

The nine [2.1.0 packages](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.1.0) total 1,804,851 bytes. Sum ZIP `compress_size` for `lib/<tfm>/` entries across the nine `.nupkg` files (DLL and XML only, no symbol packages). Removing 8 or 9 would remove **542,192** or **542,631** compressed payload bytes; the 10 payload is **542,592**. The separate 11 prototype adds an estimated **542,038** payload bytes by the same method. These are not exact repacked file deltas: metadata, compression and source revisions differ.

Before voting, collect actual host TFMs, upgrade deadlines and in-process constraints. If an 11-specific API, performance need or compatibility failure is demonstrated, compare full CI, package restore, API and kind results with and without a native 11 asset. File implementation work only after acceptance; [#395](https://github.com/GaTTGeng/HelmSharp/issues/395) remains open for that decision.
