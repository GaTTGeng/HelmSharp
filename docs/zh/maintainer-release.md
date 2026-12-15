# 维护者发布指南

本仓库通过 GitHub Actions 的 NuGet 可信发布（Trusted Publishing）发布 NuGet 包。正常发布不需要、也不应在 GitHub secrets 中创建长期 NuGet API key。

不对外发布的交接演练见[后备维护者交接清单](./backup-maintainer.md)。演练无需发布权限。

## 一次性 NuGet.org 设置

在 NuGet.org 为本仓库创建可信发布策略（trusted publishing policy）：

- 包所有者（Package Owner）：拥有 HelmSharp 包的 NuGet.org 账号。
- 仓库所有者（Repository Owner）：`GaTTGeng`
- 仓库（Repository）：`HelmSharp`
- 工作流文件（Workflow File）：`release-nuget.yml`
- 环境（Environment）：除非后续工作流改为使用 GitHub environment，否则留空。

工作流使用固定到提交的 `NuGet/login`，因此 `.github/workflows/release-nuget.yml` 必须保留 `id-token: write` 权限。

## GitHub 设置

如果 NuGet.org 用户名不同于 GitHub 仓库所有者，创建名为 `NUGET_USER` 的仓库变量，值为 NuGet.org 用户名。如果未设置，工作流会使用 GitHub 仓库所有者。

不需要 `NUGET_API_KEY` 仓库 secret。

分支保护应要求 `CI / Build, test, and pack` 状态检查通过后才能合并到 `master`，并要求所有对话已解决。

## 审查 Action 更新

[Dependabot 配置](https://github.com/GaTTGeng/HelmSharp/blob/master/.github/dependabot.yml)已设置为每周检查 GitHub Actions。自动提出的更新 PR 仍需人工审查，手动更新也应遵循相同步骤。优先选用 GitHub 官方或 Marketplace 已验证发布者提供的 Action，仍需逐个审查新版本。

1. 在 Action 的官方仓库核实所有者和发布版本。对于附注标签，取 `^{}` 行的提交，而不是标签对象。核对提议的 40 位提交 SHA 和旁边的版本注释。例如，可这样核查 checkout 的一个版本：
   ```bash
   git ls-remote https://github.com/actions/checkout.git 'refs/tags/v7.0.1' 'refs/tags/v7.0.1^{}'
   ```
2. 审查新旧提交之间的上游变更，包括打包后的代码、运行时要求和权限。逐一检查受影响的工作流。只更新提交引用的 PR 不应同时更改输入、触发条件或权限。
3. 对 `release-nuget.yml`，审查所有影响包内容、构建产物或发布的步骤。确认标签及手动发布条件、`contents: read`、`id-token: write`、可信发布身份和 NuGet 目标均未改变。通过常规 PR 检查验证变更，无需创建标签、申请凭据或发布包。

还原解决方案后，可在本地运行常规 CI 测试套件中的同一项离线检查：

```bash
dotnet test tests/HelmSharp.Tests --no-restore --filter FullyQualifiedName~WorkflowActionPinTests
```

该测试检查 `.github/workflows` 中作业级可复用工作流和步骤级 Action 的引用。仓库引用必须使用完整提交 SHA；本地 `./` 引用使用当前检出内容，`docker://` 步骤必须指定镜像摘要（`@sha256:` 后跟 64 位小写十六进制数）。测试只核对格式，来源仍需人工确认。参见 [GitHub 的 Action 固定引用审查指南](https://docs.github.com/en/actions/reference/security/secure-use#using-third-party-actions)。

## 兼容性审查

**不要将仅含 `net10.0` 的构建作为 2.x 版本发布。** 维护 2.x 时保留现有三个目标框架。移除旧目标前，先核对[迁移通知及弃用期限](target-framework-decision.md)，再考虑发布新的主版本。

创建发布标签或手动发布前，逐项完成以下检查：

- [ ] 对照上一稳定版包的公共 API，检查调用方和接口实现方的源码兼容性与二进制兼容性，包括新增重载和接口成员。根据 [2.x 版本与兼容性策略](../versioning.md)（英文）核对实验性 API 的主动启用机制和弃用期限。
- [ ] 审查默认值、错误、副作用和 Helm 兼容性变化。调整 Helm 兼容行为时，记录验证所用的 Helm 版本与测试用例。更改持久化的发布记录时，分别用新旧读取器读取两种格式，并说明降级限制。
- [ ] 按策略确认拟发布的版本属于补丁、次版本还是主版本。在[更新日志](https://github.com/GaTTGeng/HelmSharp/blob/master/CHANGELOG.md)和发布说明中逐项记录可观察的行为变化，即使 API 签名未变也要记录。说明变更前后的行为、受影响的用户、迁移步骤及适用的安全例外。

## 本地核对发布依赖清单

使用**同一次还原、构建和打包**生成的 `artifacts/packages` 下的 `.nupkg` 和 `src/*/obj/project.assets.json`。这一步只在本地核对，不接入发布工作流。先在仓库根目录使用独立的 Python 3.12 环境准备校验器：

```bash
mkdir -p artifacts
python3 -m pip --isolated install --index-url https://pypi.org/simple jsonschema==4.26.0 referencing==0.37.0
curl -fsSL https://raw.githubusercontent.com/CycloneDX/specification/e833d732337dd33aceb45ff1991f896796f1e5e7/schema/bom-1.6.schema.json -o artifacts/bom-1.6.schema.json
```

将示例版本替换为打包时的规范化 `PackageVersion`。以下命令离线运行。脚本先核对固定的 schema 摘要，再逐份校验 [CycloneDX 1.6](https://cyclonedx.org/docs/1.6/json/) 文档。

```bash
python3 -B scripts/test_release_sbom.py
python3 -B scripts/release_sbom.py --version 2.2.0-preview.1
python3 -B scripts/release_sbom.py --version 2.2.0-preview.1 --check
```

生成时输出目录必须尚不存在，可用 `--output` 指定其他位置。每份 `artifacts/sbom/<id>.<version>.<tfm>.cdx.json` 通过 `metadata.component` 标识打包的库，列出所有可达依赖的包 URL，并为每个节点（含叶节点）记录直接依赖。`--check` 在内存中重新生成清单，逐一比较文件集合和字节，不改写文件。内容不符、输入缺失或依赖图不受支持时，脚本返回非零退出码。

脚本按目标框架核对包清单和还原结果，项目引用使用打包版本，排除仅供构建使用的私有依赖分支。当前支持本仓库的 SDK 目录结构和恰好还原到声明最低版本的普通依赖；遇到其他版本区间、解析结果与最低版本不一致或特定运行时目标时直接报错。清单只反映本次构建，不能代表所有消费项目的还原结果，也不能证明包的完整性或来源。

## 核对已打包产物及校验和

完成依赖清单核对后，继续使用相同版本、还原记录和**原有打包文件**。`artifacts/packages` 中只放本次发布的 `.nupkg` 和 `.snupkg`，`artifacts/sbom` 中只放生成的依赖清单。每个包必须有一份 ID、版本和依赖组一致的符号包，每个目标框架都要有带便携式 PDB 文件头的调试文件和一份依赖清单。检查会拒绝多余、缺失、链接或重复的条目及 ZIP 校验错误，但不能证明 PDB 与某个 DLL 来自同一次构建。

```bash
python3 -B -m unittest discover -s scripts -p 'test_release_*.py'
python3 -B scripts/release_checksums.py --version 2.2.0-preview.1
python3 -B scripts/release_checksums.py --version 2.2.0-preview.1 --check
```

首次生成会创建 `artifacts/SHA256SUMS`，不覆盖已有文件。清单按相对路径排序，采用 GNU 二进制模式记录 SHA-256 摘要。`--check` 会再次核对整套产物并逐字节比较校验和清单。之后不要重新打包或修改文件。若输入有变，换一个新目录准备完整产物，重新执行所有检查。可用 `--artifacts` 指定另一个含 `packages/` 和 `sbom/` 的根目录。

如果只需对照**可信**清单检查文件字节，在产物目录运行 `sha256sum --strict --check SHA256SUMS`。该命令不会发现额外文件，也不能验证发布者身份。以上本地命令不会发布产物或改动发布工作流。

## 发布版本

使用不带前缀 `v` 的 NuGet SemVer tag：

```powershell
git tag 1.0.1
git push origin 1.0.1
```

发布工作流会拒绝带 `v` 前缀的 tag。发布 tag 必须指向一个可从 `origin/master` 到达的提交。

如需手动发布，打开 `Release NuGet` 工作流，输入包版本并启用发布。手动预发布包版本（例如 `1.0.1-preview.1`）受支持；工作流会从数字版本核心派生稳定的 `AssemblyVersion` 和 `FileVersion`。

## 重新运行失败的发布

修复工作流配置后，可以从 GitHub Actions 页面重新运行失败的工作流，或使用：

```powershell
gh run rerun <run-id> --repo GaTTGeng/HelmSharp
```

对于可信发布配置完成前创建并失败的 `1.0.1` 发布，把 `1.0.1` tag 更新到包含可信发布工作流的提交后，会触发新的发布运行。
