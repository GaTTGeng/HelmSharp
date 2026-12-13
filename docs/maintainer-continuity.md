# Release and security continuity

[简体中文](./zh/maintainer-continuity.md) · [Who can make decisions](./governance.md) · [Backup maintainer checklist](./backup-maintainer.md)

## Current risk and review date

As of **2026-12-13**, the project documents one primary maintainer. **Every area below has an unassigned backup in the project records and remains an open risk.** This inventory describes public evidence and the authority needed to continue work. It does not establish who has access to a service or grant access.

**Proposed review for every area: 2027-01-15**, or before the next affected release or ownership change, whichever comes first. The primary maintainer should record whether a willing delegate has the required scope and independent access. If either is missing, leave the risk open and record the next review date in the [continuity tracker](https://github.com/GaTTGeng/HelmSharp/issues/242).

## If the primary maintainer is unavailable

Start from the hosted project and provider records, not a maintainer's workstation. A delegate needs both documented authority and access through their own account. For a temporary handoff, the authorized owner records the scope, expiry and return of responsibility in a restricted project record. If no one can verify authority, **pause the affected operation**. Do not share accounts, relax controls or infer permission from inactivity.

### Repository administration

This is a [personal GitHub repository](https://github.com/GaTTGeng/HelmSharp), not an organization-owned repository. A collaborator cannot assume [owner-only permissions](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/repository-access-and-collaboration/permission-levels-for-a-personal-account-repository). A backup needs explicit responsibility and a service-supported role for the task. Continue only work allowed by existing access. Owner-only changes wait for the owner's return, account recovery or a valid [ownership handoff](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/repository-access-and-collaboration/maintaining-ownership-continuity-of-your-personal-accounts-repositories). No successor is assumed.

### Branch protection and rulesets

[CODEOWNERS](https://github.com/GaTTGeng/HelmSharp/blob/master/.github/CODEOWNERS) routes reviews; it does not establish active protections. A rules administrator needs authority to review the effective GitHub settings and an approved record of the intended rules. Compare both before resuming a blocked change. If either is unavailable, keep the change pending and use the repository ownership path above.

### NuGet packages and Trusted Publishing

Package ownership and release approval are separate. Continuity requires a verified alternate owner for each package ID and an authorized release maintainer following the [release guide](./maintainer-release.md). An existing owner can verify or delegate package ownership on NuGet.org. If none is available, a rightful owner can request [NuGet ownership assistance](https://learn.microsoft.com/en-us/nuget/nuget-org/publish-a-package).

Before resuming publication, check the owner's [Trusted Publishing policy](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) against the repository and [release workflow](https://github.com/GaTTGeng/HelmSharp/blob/master/.github/workflows/release-nuget.yml). Reconcile published package versions with the approved commit and hosted run history. If ownership, policy or release approval is uncertain, stop at a non-publishing build.

### Private advisories

Use [SECURITY.md](https://github.com/GaTTGeng/HelmSharp/blob/master/SECURITY.md) for private reports. A backup needs a security mandate and the appropriate [advisory permissions](https://docs.github.com/en/code-security/reference/permissions/repository-security-advisory). An authorized advisory administrator can delegate within the private record. Review the open decisions there before continuing. Without an authorized responder, keep the report private and pursue account recovery. Do not move details to a public issue.

### Documentation and domains

The [README](https://github.com/GaTTGeng/HelmSharp/blob/master/README.md) points to GitHub Pages. A backup needs authority over Pages and the [documentation workflow](https://github.com/GaTTGeng/HelmSharp/blob/master/.github/workflows/deploy-docs.yml). Use the last successful hosted deployment and its commit to verify the destination and rebuild the site. A PR build does not deploy it. If publication is blocked, readers can still use the [source documentation](https://github.com/GaTTGeng/HelmSharp/tree/master/docs).

No separate custom domain is documented. If one is adopted, record its responsible role and an independent registrar and DNS delegate first. If control is lost, the authorized owner must restore it through the provider and verify the domain before changing the destination.

### Account recovery channels

Each account holder needs a provider-supported recovery method independent of their usual device. Maintain a restricted, off-device record of the responsible roles and provider support routes. The account holder uses the provider's recovery process; others continue only under their own existing permissions. [GitHub recovery](https://docs.github.com/en/site-policy/other-site-policies/github-account-recovery-policy) is not guaranteed. If recovery fails, use an independently authorized owner where available or leave the operation paused. Keep personal contacts, account material and private case records out of the repository.
