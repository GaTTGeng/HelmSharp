# Roadmap

The roadmap is organized around what users need to trust HelmSharp in a .NET application: render the same chart, explain the same values, and mutate Kubernetes only when the application intentionally asks for it.

[GitHub milestones](https://github.com/GaTTGeng/HelmSharp/milestones) track the scope of each phase.

## Current focus

The three open milestones cover **public SDK hardening (M6)**, **compatibility research (M7)**, and **Helm renderer and Sprig compatibility (M8)**. M7 evaluates possible changes; it does not commit HelmSharp to supporting additional target frameworks.

M1–M5 are complete. [2.0.0](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.0.0) shipped Kubernetes apply and wait behavior and OpenPGP provenance support. [2.1.0](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.1.0) added registry credentials and [OCI chart operations](helm-compatibility.md#oci-registry-push-pull-tag-listing-and-interoperability-contract).

For current behavior, see the [compatibility guide](helm-compatibility.md), the [wait, Job, and cleanup example](examples/kubernetes-wait-and-cleanup.md), and the [chart distribution guide](guide/chart-distribution.md).

## Delivery principles

- Keep runtime behavior managed in .NET; do not shell out to Helm from consumer applications.
- Use Helm CLI output as a test oracle, not as an SDK dependency.
- Prefer common production chart behavior before rare terminal formatting details.
- Make package boundaries clear so applications can depend on only what they use.
- Treat Kubernetes mutation, credentials, OCI, and provenance as security-sensitive work.

## Milestone plan

| Phase | Status | User outcome |
| --- | --- | --- |
| [M1: Helm Template Parity](https://github.com/GaTTGeng/HelmSharp/milestone/1) | Complete in 1.1.0 | Render common charts from .NET with predictable Helm-compatible output. |
| [M2: Chart Packaging and Repository Parity](https://github.com/GaTTGeng/HelmSharp/milestone/2) | Complete in 1.2.0 | Package, index, pull, and resolve chart dependencies without CLI handoffs. |
| [M3: Release Lifecycle Parity](https://github.com/GaTTGeng/HelmSharp/milestone/6) | Complete in 1.3.0 | Install, upgrade, rollback, uninstall, status, history, and hook behavior with durable revision transitions. |
| [M4: Kubernetes Apply and Wait Semantics](https://github.com/GaTTGeng/HelmSharp/milestone/4) | Complete in 2.0.0 | Verified [apply/cleanup](helm-compatibility.md#kubernetes-apply-and-cleanup-contract) and [readiness/wait/timeout/cancellation](helm-compatibility.md#kubernetes-readiness-wait-timeout-and-cancellation-contract) contracts, [working SDK example](examples/kubernetes-wait-and-cleanup.md), API tests, and [kind lifecycle evidence](testing-kind-lifecycle.md). |
| [M5: OCI Registry and Provenance](https://github.com/GaTTGeng/HelmSharp/milestone/5) | Complete in 2.1.0 | Sign and verify chart provenance with OpenPGP (2.0.0). Manage registry credentials, pull and push OCI charts, and list repository tags (2.1.0). |
| [M6: Public SDK Hardening](https://github.com/GaTTGeng/HelmSharp/milestone/3) | In progress | Split the client into focused capabilities, add typed results, simplify values construction, and strengthen API documentation, CI and release checks. |
| [M7: Compatibility Expansion Research](https://github.com/GaTTGeng/HelmSharp/milestone/7) | Research | Check how HelmSharp handles [`.Capabilities` API versions](https://github.com/GaTTGeng/HelmSharp/issues/149) and [`kubeVersion` semver constraints](https://github.com/GaTTGeng/HelmSharp/issues/150) against Helm. Assess dependencies, consumer needs and CI costs before [deciding which target frameworks to support](https://github.com/GaTTGeng/HelmSharp/issues/395). [Target framework decision record](target-framework-decision.md). |
| [M8: Helm Renderer and Sprig Compatibility](https://github.com/GaTTGeng/HelmSharp/milestone/8) | In progress | Expand collection, numeric, string, date, serialization and cryptographic helpers. Check individual functions against the Helm CLI and keep the [function matrix](template-function-compatibility.md) current. |

## How work graduates

A compatibility item is ready when:

1. The behavior is captured by a focused unit, integration, or golden test.
2. The compatibility page says what is supported and what remains open.
3. Public API changes have examples from a user point of view.
4. Release builds and tests pass for `net8.0`, `net9.0`, and `net10.0`.

## Contributing

Start with an existing milestone issue when possible. For a newly found Helm difference, open a compatibility issue with a minimal chart, Helm command, HelmSharp API call, and both outputs.
