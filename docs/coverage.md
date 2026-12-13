# Product test coverage

[简体中文](./zh/coverage.md)

## Reproduce the measurement

Use the solution's supported SDKs, Helm **v4.2.2** on `PATH` and Python 3.10 or newer. Run from a clean checkout. After restore, collection uses the project's existing Coverlet collector; it does not install a global tool or need a cluster.

```sh
dotnet restore HelmSharp.sln
python3 -B scripts/collect_coverage.py
```

Do not run another test process against the same checkout or shared ports. The command builds and tests `HelmSharp.Tests` once in Release on `net10.0`. MSBuild, VSTest and xUnit run serially. Testing one framework avoids crediting the same code three times. Helm CLI golden tests are included; the opt-in Kind category is not. This sample does not replace normal cross-target, API index or [Kind lifecycle tests](./testing-kind-lifecycle.md).

On success, read `artifacts/coverage/summary.md` or open `artifacts/coverage/coverage.cobertura.xml` in a Cobertura viewer. Paths are relative to the repository. Inspect a class's lines with `hits="0"` and its partial `condition-coverage` values to locate gaps. Only these two files are report outputs; do not attach the test output directory or logs. A failed command does not refresh earlier results. Run `python3 -B scripts/test_collect_coverage.py` to check the report logic with small fixtures.

## Pull request artifact

On pull requests, the normal CI job runs the report fixtures and then `python3 -B scripts/collect_coverage.py --ci` after the existing tests and packaging. This separate, serialized measurement reuses the Release build and measures only `HelmSharp.Tests` on `net10.0`. It does not combine results from multiple frameworks. Use the command above for local work; `--ci` requires a prebuilt checkout and a fresh output directory.

Open **Actions → CI → the pull request run → Artifacts → product-coverage** within three days. The artifact contains only `coverage.cobertura.xml` and `summary.md`. The collector checks the source paths and expected Cobertura fields before upload. It does not include Coverlet JSON, test logs or fixture files. If collection fails, inspect the coverage step for a test failure, missing report pair, unexpected metadata or inconsistent totals.

## Coverage floors on pull requests

After upload, **Check product coverage floors** runs the offline fixtures and checks the same two reports. A failed gate leaves the artifact available for diagnosis. Reproduce from the checkout that generated it:

```sh
python3 -B scripts/test_check_coverage.py
python3 -B scripts/check_coverage.py
```

The checker defaults to `artifacts/coverage`. To inspect a downloaded artifact, pass the directory containing only its two extracted files as the last argument. The checker does not run tests or download data.

| Scope | [PR #486 CI](https://github.com/GaTTGeng/HelmSharp/actions/runs/49168408324) lines | CI branches | Minimum lines | Minimum branches |
| --- | ---: | ---: | ---: | ---: |
| All products | 16211/18626 (87.03%) | 10906/14070 (77.51%) | 60% | 45% |
| HelmSharp.Engine | 3345/3697 (90.47%) | 3326/4146 (80.22%) | 85% | 75% |
| HelmSharp.Kube | 2052/2684 (76.45%) | 2050/2823 (72.61%) | 72% | 68% |
| HelmSharp.Release | 524/544 (96.32%) | 143/221 (64.70%) | 92% | 60% |

The aggregate starts at the [#229](https://github.com/GaTTGeng/HelmSharp/issues/229) targets. Each core floor leaves about 3–5 percentage points below the lower of the CI measurement and the earlier baseline below. This gives smaller projects room for changes in the number of executable paths. Ratchet floors up in a reviewed change after repeated measurements show a sustained gain. Do not lower them or exclude product code to make a failing run pass.

- **Exit 1:** at least one metric is below its floor or has no measured points. The checker compares integer counts, not rounded rates. It sums all projects before division and checks each core project separately. Inspect the reported project and metric in the artifact, compare missed lines and branch paths with the diff, add tests and recollect.
- **Exit 2:** the report pair is missing, duplicated, malformed or inconsistent. Check the checkout and report directory, then collect a fresh pair together. Do not combine runs or edit percentages.

## Measured baseline

Snapshot of [8b35aeb](https://github.com/GaTTGeng/HelmSharp/commit/8b35aebfa7056b59e87ce27e6c94c3772e22c533) on Linux x64, .NET SDK 10.0.405, runtime 10.0.16, Coverlet collector 10.1.1. The serialized run passed 2196 tests.

| Product assembly | Lines | Branches |
| --- | ---: | ---: |
| **All products** | 15031/17470 (86.03%) | 9914/12999 (76.26%) |
| HelmSharp.Action | 5180/5851 (88.53%) | 2511/3246 (77.35%) |
| HelmSharp.Chart | 1085/1224 (88.64%) | 667/808 (82.54%) |
| **HelmSharp.Engine** | 2908/3243 (89.67%) | 2735/3505 (78.03%) |
| **HelmSharp.Kube** | 2052/2684 (76.45%) | 2072/2855 (72.57%) |
| HelmSharp.PostRenderer | 0/0 (n/a) | 0/0 (n/a) |
| HelmSharp.Registry | 1914/2355 (81.27%) | 1130/1483 (76.19%) |
| **HelmSharp.Release** | 524/544 (96.32%) | 143/221 (64.70%) |
| HelmSharp.Repo | 1368/1569 (87.18%) | 656/881 (74.46%) |
| HelmSharp.Storage | 0/0 (n/a) | 0/0 (n/a) |

A repeat run can take a different cache path. In two serial measurements of `59546da`, only the extraction cache hit in `HelmSharp.Repo` varied: one covered line and one branch outcome. Compare counts and rerun before treating a small change as a regression.

The denominator covers the runtime projects in `src/`. Test assemblies, API index tooling, dependencies and generated files (`obj/`, `*.g.cs`, `*.g.i.cs`) are outside the product metric. Async methods and automatic properties are included. `HelmSharp.PostRenderer` and `HelmSharp.Storage` contain only interfaces. The collector reports zero executable lines in them; `n/a` is not a claim of full coverage.

Each cell shows covered / valid points. The first row sums counts before division, not the project percentages. The command counts method lines and reachable branches from the same run’s temporary Coverlet JSON. Summing XML line nodes would miss branches with no matching sequence point. It checks all four counts against the Cobertura root, truncates rates to two decimals like Coverlet, then discards the JSON. A missing or duplicate report, unexpected assembly or mismatched count fails the command.
