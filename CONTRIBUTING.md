# Contributing

Thanks for considering a contribution to HelmSharp.

For review and release responsibilities, decision making and how to become a maintainer, see [Project governance](docs/governance.md) · [项目治理](docs/zh/governance.md).

For a proposed handoff, use the [backup maintainer checklist](docs/backup-maintainer.md) · [后备维护者交接清单](docs/zh/backup-maintainer.md).

## Development Setup

Install the .NET 8, .NET 9, and .NET 10 SDKs to match CI. From the repository root, check which SDK the CLI selected and which runtimes are available:

```powershell
dotnet --version
dotnet --list-runtimes
```

CI installs the `8.0.x`, `9.0.x` and `10.0.x` SDK lines, not exact patches. For a local solution build, select a .NET 10 SDK and check for the .NET 8, 9 and 10 runtimes to run the tests.

If restore reports `NETSDK1045`, check the selected SDK first. Default restore evaluates every target, including `net10.0`. Passing `--framework net8.0` to `dotnet test` selects a test target, not the SDK.

Run the solution checks:

```powershell
dotnet restore HelmSharp.sln
dotnet build HelmSharp.sln --configuration Release --no-restore
dotnet test HelmSharp.sln --configuration Release --no-build --no-restore
```

For the serialized coverage command, report format and current baseline, see [Product test coverage](docs/coverage.md) · [产品代码测试覆盖率](docs/zh/coverage.md).

## Pull Request Guidelines

- Keep changes focused. Prefer small pull requests that solve one problem well.
- Add or update tests for behavior changes.
- Do not commit `bin/`, `obj/`, IDE metadata, generated packages, or local secrets.
- When adding Helm compatibility, include a chart or template test that captures the behavior.
- When adding Kubernetes resource support, include parsing/apply identity coverage where possible.
- Assess public API, behavior, and storage changes against the [versioning policy](docs/versioning.md); document observable changes and migrations.

## Commit and Branch Names

There is no strict required format yet. Clear conventional names such as `fix/dry-run`, `docs/readme`, or `feat/oci-auth` are preferred.

## Release Process

Maintainers publish by pushing a version tag such as:

```powershell
git tag 1.0.0
git push origin 1.0.0
```

The release workflow packs the projects and publishes packages to NuGet.org through NuGet Trusted Publishing. Maintainer setup and release steps are documented in [docs/maintainer-release.md](docs/maintainer-release.md).
