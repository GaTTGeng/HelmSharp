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

The workflow uses a commit-pinned `NuGet/login` action, so `.github/workflows/release-nuget.yml` must keep the `id-token: write` permission.

## GitHub setup

If the NuGet.org username differs from the GitHub repository owner, create a repository variable named `NUGET_USER` with the NuGet.org username. If it is not set, the workflow uses the GitHub repository owner.

No `NUGET_API_KEY` repository secret is required.

For branch protection, require the `CI / Build, test, and pack` status check before merging to `master`. Keep conversation resolution required.

## Review action updates

[Dependabot](https://github.com/GaTTGeng/HelmSharp/blob/master/.github/dependabot.yml) is configured to check GitHub Actions weekly. Treat an update PR as a proposal, not approval. Apply the same checks to a manual update. Prefer GitHub-owned actions or verified Marketplace publishers; still review each release.

1. Verify the owner and release in the action’s official repository. For an annotated tag, use the commit on the `^{}` line, not the tag object. Compare it with the proposed 40-character SHA and check the adjacent version comment. For example, to verify a checkout release:
   ```bash
   git ls-remote https://github.com/actions/checkout.git 'refs/tags/v7.0.1' 'refs/tags/v7.0.1^{}'
   ```
2. Review the upstream changes between commits, including bundled code, runtime requirements and permissions. Check every affected workflow. Keep changes to inputs, triggers or permissions out of a pin-only update.
3. For `release-nuget.yml`, review every step that can affect package contents, artifacts or publishing. Confirm the tag and manual publication conditions, `contents: read`, `id-token: write`, Trusted Publishing identity and NuGet destination are unchanged. Validate the proposed diff through ordinary PR checks without tagging, requesting credentials or publishing.

After restoring the solution, run the same offline test that is included in the normal CI test suite:

```bash
dotnet test tests/HelmSharp.Tests --no-restore --filter FullyQualifiedName~WorkflowActionPinTests
```

The test checks job-level reusable workflows and step-level actions in `.github/workflows`. Repository references require a full commit SHA. Local `./` references use the checkout; `docker://` steps require an image digest (`@sha256:` and 64 lowercase hexadecimal digits). The test checks syntax, not provenance. Follow [GitHub’s guidance on verifying action pins](https://docs.github.com/en/actions/reference/security/secure-use#using-third-party-actions).

## Compatibility review

**Do not publish `net10.0`-only builds as 2.x.** Preserve all three targets for 2.x maintenance. Check the [migration notice and deprecation window](target-framework-decision.md) before considering this removal for a future major release.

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

## Validate the prepared artifacts and their checksums

After the inventory check, use the same version, restore evidence and **already packed bytes**. Keep only the release's matching `.nupkg` and `.snupkg` files in `artifacts/packages` and the generated inventories in `artifacts/sbom`. Each package needs one symbol archive with matching ID, version and dependency groups, a portable PDB header for each target, and one inventory per target. The check rejects unexpected, missing, linked or duplicate entries and invalid ZIP checksums. It does not verify that a PDB was built with a particular DLL.

```bash
python3 -B -m unittest discover -s scripts -p 'test_release_*.py'
python3 -B scripts/release_checksums.py --version 2.2.0-preview.1
python3 -B scripts/release_checksums.py --version 2.2.0-preview.1 --check
```

The first checksum run creates `artifacts/SHA256SUMS` without overwriting an existing file. It lists SHA-256 digests in GNU binary mode, sorted by relative path. `--check` validates the whole set again and compares the exact manifest bytes. Do not repack or edit the files afterwards. If any input changes, prepare a fresh set in a new directory and repeat all checks. Use `--artifacts` to select a different root containing `packages/` and `sbom/`.

For a byte-only check against a **trusted** manifest, run `sha256sum --strict --check SHA256SUMS` from the artifact directory. This does not detect extra files or authenticate the publisher. The local commands neither publish nor change the release workflow.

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
