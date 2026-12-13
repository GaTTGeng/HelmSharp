# Backup maintainer checklist

[简体中文](./zh/backup-maintainer.md) · [Project governance](./governance.md) · [Continuity inventory](./maintainer-continuity.md)

**No backup is currently documented.** Use this checklist for one responsibility at a time. A completed exercise or a merged checklist does not appoint anyone or grant access.

## Onboarding

- [ ] Use a governance proposal to record the candidate's consent, prior reviews and release preparation. See [Contributing](https://github.com/GaTTGeng/HelmSharp/blob/master/CONTRIBUTING.md). Specify the duty, its limits, who would take it back and when. Review, merge, publishing and advisory work are separate decisions.
- [ ] For each service in scope, identify the least privilege needed. If no suitable role exists, leave that task with its authorized owner. Do not request broader access just to complete a drill.
- [ ] The candidate confirms two-factor authentication (2FA) on their own accounts and a recovery option independent of their everyday device. Record only readiness, never credentials, recovery codes or private contact details.

## Tabletop exercises

Use fictional records only. Do not create tags, start workflows, publish packages, file advisories or change accounts.

- [ ] **Release dry run.** For `Example.Drill` version `0.0.0-drill.1`, assume commit `C1` passed build and tests. Use the [release checklist](./maintainer-release.md) to compare the mock package ID, version, commit and README against the release candidate. If the package says `C2`, stop and request a matching build in the exercise. If all four match, stop at the approval step.
- [ ] **Private security handoff.** For fictional `Case B`, use [SECURITY.md](https://github.com/GaTTGeng/HelmSharp/blob/master/SECURITY.md) to identify the private route. Assume a response is due at the next review. Ask the receiving role to confirm who owns that response and when to follow up. Unless that role has both advisory authority and access, leave the handoff pending. Do not copy case details to the public tracker.
- [ ] **Recovery drill.** Assume the primary maintainer and their workstation are unavailable. Use the inventory to identify which duties a delegate could perform independently, the recovery route for each blocked service and what must wait. Identifying when to pause can satisfy the drill without resolving the risk.

## Record the decision and review coverage

- [ ] The primary maintainer records acceptance, deferral or rejection with reasons. If accepted, record the scope and effective date. After explicit approval, an authorized administrator independently checks actual access against the agreed scope and expiry. Do not count a duty as covered until authority and independent access are both confirmed.
- [ ] Start with the [inventory review date](./maintainer-continuity.md). At least quarterly thereafter, and before affected releases or role changes, the primary maintainer revisits each single-person dependency and repeats the drills. Record the duty, outcome, missing prerequisite, responsible role and next review date. Keep sensitive evidence restricted. Use only a non-sensitive summary in the [continuity tracker](https://github.com/GaTTGeng/HelmSharp/issues/242).

## Offboarding or reducing duties

- [ ] Record the effective date and transfer pending decisions to an authorized successor in the appropriate channel. If none exists, mark the duty vacant, pause it and set the next review date.
- [ ] Have the authorized administrator remove unneeded access for each service and verify what remains. Update the inventory and handoff record, then repeat the recovery drill for any remaining gaps.
