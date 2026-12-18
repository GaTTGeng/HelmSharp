# 安装 HelmSharp

HelmSharp 支持 `net8.0`、`net9.0` 和 `net10.0`。同一个应用中的 HelmSharp 包应保持同一版本；下面以 `2.3.0` 为例。

## .NET 8 和 .NET 9 弃用通知

HelmSharp 2.3.0 保留 `net8.0`、`net9.0` 和 `net10.0`。计划在后续主版本移除 .NET 8 和 9 的包资产。按 [.NET 8/9 退役政策](../target-framework-decision.md#net-8-和-net-9-退役)，须先发布同时保留这些资产并醒目标注本通知的稳定次版本。后续主版本移除这些资产时，须距紧邻的上一稳定版实际发布满 14 天，且不存在已知的阻断性回归。

迁移时，请安装最新受支持的 .NET 10 SDK，将应用的目标改为 `net10.0`，升级 CI 及运行时或容器镜像，然后还原、重新生成并测试。暂不能升级的应用，应将所有 HelmSharp 包锁定在兼容的 2.x 版本。微软已结束对 .NET 8/9 的支持，保留兼容包不会延长运行时维护。

## 按任务选择最小包

| 你需要… | 安装 | 它负责什么 |
| --- | --- | --- |
| 加载 Chart、合并 values、渲染 YAML | `HelmSharp.Chart` 与 `HelmSharp.Engine` | Chart 文件、values 和模板渲染。 |
| 执行 template、安装、升级、回滚或历史查询 | `HelmSharp.Action` | 高层客户端及其依赖包。 |
| 提交已经渲染好的 YAML | `HelmSharp.Kube` | Kubernetes 提交、删除、资源标识和就绪等待。 |
| 搜索、拉取或生成传统 HTTP Chart 仓库索引 | `HelmSharp.Repo` | 仓库配置、缓存、搜索和拉取。 |

多数拥有部署职责的服务从 `HelmSharp.Action` 开始：

```powershell
dotnet add package HelmSharp.Action --version 2.3.0
```

预览工具则应只依赖渲染所需的两个包：

```powershell
dotnet add package HelmSharp.Chart --version 2.3.0
dotnet add package HelmSharp.Engine --version 2.3.0
```

`HelmSharp.Action` 已引用渲染、Kubernetes、release、仓库、存储、registry 和 post-renderer 包。除非代码确实需要低层 API，否则无需再逐一安装它们。

## 运行时需要什么

渲染只需要可读取的 Chart 目录或 `.tgz` 归档。它不会调用、打包或要求安装 `helm` 可执行文件。

会变更集群的操作则和任何 Kubernetes .NET 客户端一样，需要可访问的 API Server、凭据，以及对目标资源和 release Secret 的 RBAC 权限。把命名空间、field manager、Kubernetes 版本和超时等默认值收敛到应用自己的 `IHelmOptionsProvider`；不要让一次 Web 请求任意指定本地 kubeconfig 路径。

## 验证安装

按[渲染 Chart](first-render.md)运行一个从本地 Chart 生成清单的程序。如果应用还要部署，请继续阅读[安装和升级 Release](release-workflows.md)，为操作加上试运行与结果处理。

## 通常只作为扩展点的包

| 包 | 仅在以下场景直接使用 |
| --- | --- |
| `HelmSharp.Release` | 需要脱离 `HelmClient` 单独使用 release 模型或存储。 |
| `HelmSharp.Storage` | 要实现自定义 `IHelmReleaseStore`。 |
| `HelmSharp.PostRenderer` | 要实现确定性的清单转换。 |
| `HelmSharp.Registry` | 要用 [OCI 客户端](../packages/registry.md)拉取或推送 Chart，或列举标签。 |

按照 [2.x 版本与兼容性策略](../../versioning.md)（英文），稳定版包的公共成员默认视为稳定，包括底层 API。实验性 API 必须明确标注，并要求使用者主动启用。支持范围与限制见 [Helm 兼容性指南](../helm-compatibility.md)。
