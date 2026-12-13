# Maintainer Release Guide

This repository publishes NuGet packages with NuGet Trusted Publishing from GitHub Actions. Do not create or store a long-lived NuGet API key in GitHub secrets for normal releases.

For a non-publishing handoff exercise, use the [backup maintainer checklist](./backup-maintainer.md). It requires no release access.

## One-time NuGet.org setup

Create a trusted publishing policy on NuGet.org for this repository:

- Package Owner: the NuGet.org account that owns the HelmSharp packages.
- Repository Owner: `GaTTGeng`
- Repository: `HelmSharp`
- Workflow File: `release-nuget.yml`
- Environment: leave empty unless the workflow is later changed to use a GitHub environment.

The workflow uses `NuGet/login@v1`, so `.github/workflows/release-nuget.yml` must keep the `id-token: write` permission.

## GitHub setup

If the NuGet.org username differs from the GitHub repository owner, create a repository variable named `NUGET_USER` with the NuGet.org username. If it is not set, the workflow uses the GitHub repository owner.

No `NUGET_API_KEY` repository secret is required.

For branch protection, require the `CI / Build, test, and pack` status check before merging to `master`. Keep conversation resolution required.

For Actions hardening, prefer allowing only GitHub-owned and verified Marketplace actions. If stricter supply-chain controls are required, pin third-party actions by full commit SHA and enable SHA pinning at the repository or organization level.

## Compatibility review

Complete this checklist before tagging a release or publishing manually:

- [ ] Compare the public API with the previous stable packages. Check source and binary compatibility for callers and implementers, including new overloads and interface members. Verify experimental opt-ins and deprecation windows against the [2.x versioning policy](versioning.md).
- [ ] Review changes to defaults, errors, side effects and Helm compatibility. Record the Helm version and cases tested for parity changes. For persisted release changes, test old and new readers against both formats and document any downgrade limits.
- [ ] Confirm that the proposed patch, minor or major version fits the policy. Record every observable behavior change in the [changelog](https://github.com/GaTTGeng/HelmSharp/blob/master/CHANGELOG.md) and release notes, even when signatures stay the same. Explain what changed, who is affected, how to migrate and whether a security exception applies.

## Check the release dependency inventory locally

Use the `.nupkg` files in `artifacts/packages` and `src/*/obj/project.assets.json` from **the same restore, build and pack**. This is a local check, not part of the publishing workflow. Prepare the validator once in an isolated Python 3.12 environment from the repository root:

```bash
mkdir -p artifacts
python3 -m pip --isolated install --index-url https://pypi.org/simple jsonschema==4.26.0 referencing==0.37.0
curl -fsSL https://raw.githubusercontent.com/CycloneDX/specification/e833d732337dd33aceb45ff1991f896796f1e5e7/schema/bom-1.6.schema.json -o artifacts/bom-1.6.schema.json
```

Replace the example version with the normalized `PackageVersion` used for pack. These commands run offline. The script checks the pinned schema digest before validating each [CycloneDX 1.6](https://cyclonedx.org/docs/1.6/json/) document.

```bash
python3 -B scripts/test_release_sbom.py
python3 -B scripts/release_sbom.py --version 2.2.0-preview.1
python3 -B scripts/release_sbom.py --version 2.2.0-preview.1 --check
```

Generation requires a new output directory. Use `--output` for a different destination. Each `artifacts/sbom/<id>.<version>.<tfm>.cdx.json` identifies the packed library in `metadata.component`, with package URLs for every reachable dependency and direct edges for every node, including leaves. `--check` regenerates in memory and compares the file set and bytes without writing. A mismatch, missing input or unsupported graph exits nonzero.

The script checks each manifest against the matching restore target. It substitutes the packed version for project references and omits private build-only branches. It supports the repository's SDK layout and plain minimum dependencies that resolve at that minimum; it rejects other ranges, divergent resolutions and runtime-specific targets rather than guessing. The inventory describes this build, not every possible consumer resolution, package integrity or provenance.

## Release a version

Use NuGet SemVer tags without a leading `v`:

```powershell
git tag 1.0.1
git push origin 1.0.1
```

The release workflow rejects tags with a leading `v`. A release tag must point to a commit reachable from `origin/master`.

To run a manual release, open the `Release NuGet` workflow, enter the package version, and enable publishing. Manual prerelease package versions such as `1.0.1-preview.1` are supported; the workflow derives stable `AssemblyVersion` and `FileVersion` values from the numeric version core.

## Re-run a failed release

After fixing workflow configuration, re-run the failed workflow from GitHub Actions or with:

```powershell
gh run rerun <run-id> --repo GaTTGeng/HelmSharp
```

For the failed `1.0.1` release created before Trusted Publishing was configured, updating the `1.0.1` tag to a commit that contains the Trusted Publishing workflow will start a new release run.
