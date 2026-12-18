![HelmSharp](https://raw.githubusercontent.com/GaTTGeng/HelmSharp/master/docs/public/wordmark.svg)

[![CI](https://github.com/GaTTGeng/HelmSharp/actions/workflows/ci.yml/badge.svg)](https://github.com/GaTTGeng/HelmSharp/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/HelmSharp.Action.svg)](https://www.nuget.org/packages/HelmSharp.Action)
[![NuGet Downloads](https://img.shields.io/nuget/dt/HelmSharp.Action.svg)](https://www.nuget.org/packages/HelmSharp.Action)
[![License](https://img.shields.io/github/license/GaTTGeng/HelmSharp.svg)](LICENSE)

[English](README.md)

HelmSharp 是一个面向 .NET 的托管 Helm 风格库，用于在不调用 `helm` 可执行文件的情况下渲染 Helm 风格 Chart 并驱动 Kubernetes Release 工作流。它适合需要在 .NET 进程内完成模板渲染、values 合并、Chart 打包、仓库操作和 Kubernetes 发布生命周期管理的应用。

项目仍在积极开发中。M1（Helm 模板对齐）、M2（Chart 打包和仓库对齐）、M3（发布生命周期对齐）以及 M4（Kubernetes 提交、等待和清理语义）均已通过聚焦测试用 Chart、受控 Kubernetes API 测试、一次性 kind 生命周期通道以及选定公开 Helm Chart 校验；后续里程碑将扩展 OCI 注册表、公共 SDK 加固以及 Sprig 与渲染兼容性覆盖。

示例使用 HelmSharp **2.3.0**。请将所有 HelmSharp 包更新至相同版本。升级前请查看[插件来源、Kubernetes 版本校验和渲染的变化](https://github.com/GaTTGeng/HelmSharp/blob/2.2.0/CHANGELOG.md#220---2026-12-14)。

文档站点：[https://gattgeng.github.io/HelmSharp/](https://gattgeng.github.io/HelmSharp/)

文档站现已包含工作流指南、真实集成示例、逐包说明，以及从公开类型和成员生成的 API 参考页。

## .NET 8 和 .NET 9 弃用通知

HelmSharp 2.3.0 保留 `net8.0`、`net9.0` 和 `net10.0`。计划在后续主版本移除 .NET 8 和 9 的包资产。按 [.NET 8/9 退役政策](docs/zh/target-framework-decision.md#net-8-和-net-9-退役)，须先发布同时保留这些资产并醒目标注本通知的稳定次版本。后续主版本移除这些资产时，须距紧邻的上一稳定版实际发布满 14 天，且不存在已知的阻断性回归。

迁移时，请安装最新受支持的 .NET 10 SDK，将应用的目标改为 `net10.0`，升级 CI 及运行时或容器镜像，然后还原、重新生成并测试。暂不能升级的应用，应将所有 HelmSharp 包锁定在兼容的 2.x 版本。微软已结束对 .NET 8/9 的支持，保留兼容包不会延长运行时维护。

## NuGet 包

仓库按职责拆分为多个 NuGet 包：

| 包名 | 作用 |
| --- | --- |
| [`HelmSharp.Action`](https://www.nuget.org/packages/HelmSharp.Action) | 高层 Helm Client API 和 Release 操作。 |
| [`HelmSharp.Chart`](https://www.nuget.org/packages/HelmSharp.Chart) | Chart 加载、values 合并、YAML 帮助方法和元数据。 |
| [`HelmSharp.Engine`](https://www.nuget.org/packages/HelmSharp.Engine) | Helm 风格模板渲染。 |
| [`HelmSharp.Kube`](https://www.nuget.org/packages/HelmSharp.Kube) | Kubernetes manifest apply/delete/wait 帮助方法。 |
| [`HelmSharp.Release`](https://www.nuget.org/packages/HelmSharp.Release) | 基于 Kubernetes Secret 的 Helm Release 记录存储。 |
| [`HelmSharp.Repo`](https://www.nuget.org/packages/HelmSharp.Repo) | Chart 仓库、索引、拉取和搜索能力。 |
| [`HelmSharp.Registry`](https://www.nuget.org/packages/HelmSharp.Registry) | Registry 相关扩展点包。 |
| [`HelmSharp.Storage`](https://www.nuget.org/packages/HelmSharp.Storage) | Storage 相关扩展点包。 |
| [`HelmSharp.PostRenderer`](https://www.nuget.org/packages/HelmSharp.PostRenderer) | Post-renderer 扩展点包。 |

大多数应用可以从 `HelmSharp.Action` 开始。

## 环境要求

- 本地构建全部目标框架需要 .NET 8、.NET 9 和 .NET 10 SDK。
- 安装、升级、回滚、卸载和查询 Release 时需要 Kubernetes 集群和 kubeconfig。
- 不需要安装 `helm` 命令行工具。
- NuGet 包支持的目标框架：`net8.0`、`net9.0`、`net10.0`。
- 当前不支持 .NET Framework，除非后续版本新增 `netstandard` target。

## 安装

```powershell
dotnet add package HelmSharp.Action
```

如果只需要底层能力：

```powershell
dotnet add package HelmSharp.Chart
dotnet add package HelmSharp.Engine
```

## 快速开始

渲染本地 Chart：

```csharp
using HelmSharp.Action;

var client = new HelmClient(new StaticHelmOptionsProvider());

var result = await client.TemplateAsync(new HelmTemplateRequest
{
    ReleaseName = "demo",
    Namespace = "default",
    Chart = @"C:\charts\my-chart",
    SetValues = new Dictionary<string, string>
    {
        ["image.tag"] = "1.2.3",
        ["replicaCount"] = "2"
    }
});

Console.WriteLine(result.StandardOutput);

sealed class StaticHelmOptionsProvider : IHelmOptionsProvider
{
    public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult(new HelmExecutionOptions
        {
            DefaultNamespace = "default",
            FieldManager = "helmsharp"
        });
}
```

更多完整示例见 [examples](examples/README.md)。

安装或升级 Release：

```csharp
var result = await client.UpgradeInstallAsync(new HelmUpgradeInstallRequest
{
    ReleaseName = "demo",
    Namespace = "default",
    Chart = @"C:\charts\my-chart",
    CreateNamespace = true,
    Wait = true,
    TimeoutSeconds = 300
});

if (result.ExitCode != 0)
{
    Console.Error.WriteLine(result.StandardError);
}
else
{
    Console.WriteLine(result.StandardOutput);
}
```

执行不会修改集群的 dry run：

```csharp
await foreach (var line in client.UpgradeInstallStreamAsync(new HelmUpgradeInstallRequest
{
    ReleaseName = "demo",
    Namespace = "default",
    Chart = @"C:\charts\my-chart",
    DryRun = true
}))
{
    Console.WriteLine(line);
}
```

## 已支持能力

以下列表描述当前 `master` 分支。通过 NuGet 使用 M2 API 前，请先阅读上面的版本说明。

- 从目录和 `.tgz` 归档加载 Chart。
- 支持 `values.yaml`、内联 values、`--set`、`--set-string`、`--set-json`、`--set-file` 风格的值覆盖。
- 支持常见控制流和函数的 Helm 风格模板渲染。
- 兼容 Helm 的 Chart 打包，包括 `.helmignore`、version/appVersion 覆盖、依赖和安全归档布局。
- 传统 HTTP 仓库配置/缓存管理、索引生成与合并、离线搜索、语义版本拉取、摘要校验和安全解压。
- 使用兼容 Helm 的 `Chart.lock` 执行依赖 list/update/build，并支持仓库别名、Chart 别名和本地 `file://` 依赖。
- 对常见 Kubernetes 资源执行托管 apply/delete/wait。
- 使用兼容 Helm v3 的 Kubernetes Secret 保存 Release 历史，包括失败 revision 和保留历史的卸载 revision。
- 提供 install、upgrade、uninstall、rollback、status、history、manifest、values、hooks、notes 和 test 相关 API，并支持按 revision 查询、生命周期超时、原子恢复和确定性 hook 执行。

完整示例见 [Chart 打包与仓库工作流指南](docs/zh/guide/chart-distribution.md)。OpenPGP 签名与校验见 [Chart 溯源指南](docs/zh/guide/chart-provenance.md)。OCI 注册表对齐仍在规划中。

## 兼容性验证

HelmSharp 使用聚焦测试用 Chart 和选定公开 Chart，将托管渲染结果与 `helm template` 比对。这些测试可防止已覆盖行为回归，但不代表所有 Helm Chart 或所有 Sprig 函数都已认证兼容。

维护中的[模板函数兼容性矩阵](docs/zh/template-function-compatibility.md)记录了精确的 Helm/Sprig 基线以及每个暴露函数的状态。

支持范围、已知边界以及生产 Chart 的验证建议，请见 [Helm 兼容性](docs/helm-compatibility.md)。

## 当前边界

HelmSharp 不是完整的 Helm CLI 克隆。尚未实现的模板函数会产生包含模板路径的渲染诊断，而不会被静默替代。对于静态客户端未包含的 Kubernetes 资源，apply/delete 会从目标集群发现资源类型；就绪判断仍只覆盖选定的资源类型。高级 Helm 行为、插件、部分 provenance 互操作场景和 OCI 认证流程仍可能需要补充实现。

## 文档

- [文档站点](https://gattgeng.github.io/HelmSharp/)
- [入门指南](docs/getting-started.md)
- [指南：安装与渲染](docs/guide/installation.md)
- [指南：发布工作流](docs/zh/guide/release-workflows.md)
- [示例：渲染预览 API](docs/examples/render-preview-api.md)
- [包指南：HelmSharp.Action](docs/packages/action.md)
- [生成 API 参考](docs/api/index.md)
- [API 概览](docs/api-overview.md)
- [版本与兼容性策略](docs/versioning.md)（英文）
- [Helm 兼容性与验证](docs/helm-compatibility.md)
- [路线图](docs/roadmap.md)
- [支持政策](SUPPORT.md)
- [GitHub Releases](https://github.com/GaTTGeng/HelmSharp/releases)

## 构建

```powershell
dotnet restore HelmSharp.sln
dotnet build HelmSharp.sln --configuration Release --no-restore
dotnet test HelmSharp.sln --configuration Release --no-build --no-restore
```

## 打包

```powershell
dotnet pack HelmSharp.sln --configuration Release --no-build --output artifacts/packages
```

NuGet 包元数据定义在 `src/Directory.Build.props`。英文 README 会被打入 NuGet 包。

## 自动化构建与发布

仓库已包含 GitHub Actions 工作流：

- `.github/workflows/ci.yml` 会在推送和拉取请求时执行 restore、build、test、pack，并上传包产物。
- `.github/workflows/deploy-docs.yml` 会在推送到 `master` 时构建 VitePress 文档站点并部署到 GitHub Pages。
- `.github/workflows/release-nuget.yml` 会打 Release 包，并可发布到 NuGet.org。

NuGet.org 发布由维护者通过发布工作流处理。

## 贡献

开发步骤见 [CONTRIBUTING.md](CONTRIBUTING.md)，评审、发布和维护者职责见[项目治理](docs/zh/governance.md)。交接演练与定期复查见[后备维护者交接清单](docs/zh/backup-maintainer.md)。

## 安全问题

请私下报告安全问题，详见 [SECURITY.md](SECURITY.md)。

## 许可证

HelmSharp 使用 [MIT License](LICENSE)。
