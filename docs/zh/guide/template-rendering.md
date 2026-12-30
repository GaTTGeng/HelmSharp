# 按目标集群渲染

Chart 常会根据 `.Capabilities.KubeVersion` 或 `.Capabilities.APIVersions` 走不同分支。预览应描述目标集群，而不是恰好运行预览服务的机器。

## 显式提供 capabilities

```csharp
var renderer = new HelmTemplateRenderer(
    chart,
    releaseName: "preview",
    releaseNamespace: "platform",
    values: values,
    kubeVersion: "1.30.0",
    apiVersions:
    [
        "monitoring.coreos.com/v1",
        "policy/v1"
    ],
    isUpgrade: false);

var manifests = renderer.Render();
var notes = renderer.RenderNotes();
```

## 离线能力判定

**决策：** 现有调用继续使用 HelmSharp 的离线目标版本规则。这是 HelmSharp 的扩展，与客户端 `helm template` 并不完全相同。渲染时不查询集群。可单独设置 `isUpgrade`，让模板看到 `.Release.IsUpgrade` 而非 `.Release.IsInstall`。

`CapabilitiesContractTests` 使用 `capabilities` 测试 Chart 检查 `.Capabilities.KubeVersion` 的 Version、Major、Minor 字段和 `.Capabilities.APIVersions.Has` 的结果。即使显示相同的 Kubernetes 版本，API 集合也可能不同：

| 输入 | HelmSharp 版本字段 | HelmSharp 有 `batch/v1beta1` | Helm CLI v4.2.2 版本字段 | Helm 有 `batch/v1beta1` |
| --- | --- | --- | --- | --- |
| 未指定版本 | `v1.29.0`、`1`、`29` | 是 | `v1.36.0`、`1`、`36` | 是 |
| 指定 `1.29.0` | `v1.29.0`、`1`、`29` | 否 | `v1.29.0`、`1`、`29` | 是 |
| 指定 `1.25.0` | `v1.25.0`、`1`、`25` | 否 | `v1.25.0`、`1`、`25` | 是 |

- **未指定目标版本：** 当 `kubeVersion` 为 null、空字符串或纯空白时，为保持向后兼容，HelmSharp 保留完整静态目录。Helm 的[默认能力](https://github.com/helm/helm/blob/v4.2.2/pkg/chart/common/capabilities.go#L130-L180)则来自构建 CLI 所用的 client-go 版本和已注册的 API 组。
- **指定目标版本：** 如果目录标注的移除次版本不大于目标 Kubernetes 次版本，HelmSharp 会过滤该条目。此规则不判断 API 引入时间、禁用状态或集群已安装的 CRD。Helm 的[客户端版本覆盖](https://github.com/helm/helm/blob/v4.2.2/pkg/action/install.go#L328-L336)只改变报告的版本，不按版本过滤 API。
- **自定义 API：** `apiVersions` 在过滤后追加区分大小写的完整字符串。它能补回被过滤的条目，但不能替换默认集合。添加 `example.test/v1` 不代表存在 `example.test/v1/Widget`。HelmSharp 仅保留每个字符串的首次出现；Helm 遍历时则保留重复的 `--api-versions` 参数。

精确模拟 CLI 或使用[集群发现](https://github.com/helm/helm/blob/v4.2.2/pkg/action/action.go#L532-L565)都需要新增显式启用的选项，不能改变现有默认行为。当前不提供这两种模式。若未来支持集群发现，应使用集群快照，不应静默混入静态默认值。

**目录维护：** 更新 `HelmTemplateRenderer.ApiVersionCatalog` 时，按 [Kubernetes 弃用指南](https://kubernetes.io/docs/reference/using-api/deprecation-guide/)核对移除次版本。测试移除前后、未过滤的默认集合及显式追加条目。调整 Helm CLI 基线时，用锁定版本重新验证测试 Chart。现有 Chart 输出如有变化，按[版本与兼容性策略](../../versioning.md)记录。

## 渲染器提供给模板的对象

| 模板对象 | 来源 |
| --- | --- |
| `.Values` | `HelmValues.BuildAsync` 返回的字典。 |
| `.Chart` | `Chart.yaml` 元数据与 Chart 依赖。 |
| `.Release` | 构造渲染器时传入的 release 名称、命名空间、revision、服务和安装/升级状态。 |
| `.Capabilities` | Kubernetes 版本与已知 API 版本。 |
| `.Files` | Chart 中打包的非模板文件。 |
| `.Template` | 当前模板名称和基础路径。 |

命名模板、`include`、`tpl`、`required`、`.Files` 以及已实现的 Helm/Sprig 函数都在进程内执行。单个 helper 是否可用，应以[函数矩阵](../template-function-compatibility.md)为准；不能因为别的 Helm 环境支持它，就假定这里也支持。

## 清单与 notes 分开处理

`NOTES.txt` 是 release 后给人的信息，因此 `RenderNotes()` 会单独返回它，而不是混入 Kubernetes YAML。可以将它与预览一起保存或显示，但绝不能把它交给清单提交器。

高层的 `HelmTemplateRequest` 在客户端边界提供 `KubeVersion`、`ApiVersions` 和 `IsUpgrade`。仅当 `IncludeCRDs = true` 时，才包含 Chart 与已启用依赖中的静态 CRD。默认情况下，`TemplateAsync` 不显示 notes；如需供人阅读，可设置 `ShowNotes = true`：根 Chart 的非空说明只显示一次，位于后处理后的清单末尾；导出到目录时则显示在命令的确认消息后。后处理器和导出的 YAML 均不接收说明。程序读取清单时请使用 `TemplateResultAsync`（仅清单）或 `TemplateWithNotesResultAsync`（清单与说明分别返回），两者都不依赖该显示选项。需要变更集群时，请继续阅读[安装和升级 Release](release-workflows.md)。
