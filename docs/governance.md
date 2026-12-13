# Maintainers and project decisions

[简体中文](./zh/governance.md) · [Contributing](https://github.com/GaTTGeng/HelmSharp/blob/master/CONTRIBUTING.md)

## Current coverage

HelmSharp relies on one primary maintainer. [CODEOWNERS](https://github.com/GaTTGeng/HelmSharp/blob/master/.github/CODEOWNERS) names one repository-wide reviewer. It describes review routing, not who holds administrative, publishing or advisory access. **No backup maintainer is documented.** If the primary maintainer is unavailable, reviews can continue, but a decision that needs an authorized maintainer may have to wait. Silence does not delegate authority.

## Decision policy

| Decision | Responsibility |
| --- | --- |
| Review | Anyone can reproduce a report, review a patch or suggest changes. Check tests, compatibility and documentation, and distinguish blocking concerns from suggestions. |
| Merge | Only a maintainer with merge authority for the affected area may merge. Verify the latest revision, required checks and resolution of blocking concerns first. A review alone does not authorize a merge. |
| Publish | Only a maintainer explicitly authorized for releases may approve a version and trigger publication. Follow the [release guide](./maintainer-release.md) and [compatibility policy](./versioning.md). Merge authority alone is insufficient. |
| Security | Report suspected vulnerabilities privately through [SECURITY.md](https://github.com/GaTTGeng/HelmSharp/blob/master/SECURITY.md). Only maintainers authorized to handle advisories coordinate triage, fixes and disclosure. Keep nonpublic details out of issues and PRs. |
| Policy | Anyone can propose a change in a PR. The primary maintainer decides after discussion, records the rationale and keeps both language versions aligned. |

For a disputed change, describe the alternatives, compatibility impact and evidence in the PR. Ask for an independent review when available, especially on a maintainer's own change. If reviewers disagree, the responsible maintainer explains the decision or defers it. Escalate unresolved scope or policy questions to the primary maintainer. Keep security decisions in the private advisory until disclosure.

## From contributor to maintainer

1. **Contribute.** Reproduce a bug or explain a proposed change, submit a focused patch with tests or documentation, and follow up on review feedback.
2. **Review other people's work.** Show a track record across several PRs. For example, reproduce a failed test, identify a compatibility risk and verify the revised fix. Link to reviews that show how you resolved disagreements.
3. **Help prepare a release.** Under maintainer supervision, compare API and behavior changes with the previous release, check the proposed version and migration notes, and verify a local package or non-publishing dry run. Report failures and follow them through to resolution. This does not require publishing rights.

## Adding, changing or ending a role

Contributors can nominate themselves or a willing peer in a governance PR. State the proposed area and duties, link review and release-preparation evidence, and record the candidate's consent. The primary maintainer considers feedback and records acceptance, deferral or rejection with reasons. On acceptance, document the scope and effective date. Review, merge, publishing and advisory responsibilities are separate; a nomination or merged document does not grant access.

Maintainers may step down or request narrower duties. Report prolonged inactivity, unfulfilled duties or breaches of trust to the primary maintainer, privately when sensitive. Give the affected person an opportunity to respond when safe. The primary maintainer records the decision, effective date and handoff or vacancy without exposing private details. An authorized administrator handles any access changes separately. A change of primary maintainer requires an explicit handoff, not self-appointment.

See [Release and security continuity](./maintainer-continuity.md) for the ownership inventory, backup gaps and recovery paths. The [continuity tracker](https://github.com/GaTTGeng/HelmSharp/issues/242) records outstanding work.
