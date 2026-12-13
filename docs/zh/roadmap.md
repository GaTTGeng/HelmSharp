# 路线图

路线图围绕用户真正需要信任的事情组织：同一个 Chart 能否渲染，values 规则能否解释清楚，Kubernetes 变更是否只在应用明确允许时发生。

各阶段的具体范围以 [GitHub 里程碑](https://github.com/GaTTGeng/HelmSharp/milestones) 为准。

## 当前重点

当前开放的三个里程碑分别是 **M6 公共 SDK 加固**、**M7 兼容性扩展研究** 和 **M8 Helm 渲染器与 Sprig 兼容性**。M7 仍处于评估阶段，尚未承诺支持更多目标框架。

M1 至 M5 均已完成。[2.0.0](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.0.0) 发布了 Kubernetes 提交与等待功能，以及基于 OpenPGP 的来源证明支持。[2.1.0](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.1.0) 新增注册表凭据管理与 [OCI Chart 操作](helm-compatibility.md#oci-注册表推送、拉取、标签列举与互操作契约)。

当前支持范围及用法见[兼容性指南](helm-compatibility.md)、[等待、Job 与清理示例](examples/kubernetes-wait-and-cleanup.md)和 [Chart 分发指南](guide/chart-distribution.md)。

## 交付原则

- 消费者应用运行时保持托管 .NET 行为，不 shell out 到 Helm。
- Helm CLI 输出作为测试基准，而不是 SDK 依赖。
- 先覆盖常见生产 Chart 行为，再处理少见终端格式细节。
- 包边界清晰，让应用只依赖自己需要的层。
- Kubernetes 变更、凭据、OCI、来源证明都按安全敏感工作处理。

## 里程碑计划

| 阶段 | 状态 | 用户结果 |
| --- | --- | --- |
| [M1：Helm 模板对齐](https://github.com/GaTTGeng/HelmSharp/milestone/1) | 1.1.0 已完成 | 从 .NET 渲染常见 Chart，输出具备可预期的 Helm 兼容性。 |
| [M2：Chart 打包和仓库对齐](https://github.com/GaTTGeng/HelmSharp/milestone/2) | 已在 1.2.0 完成 | 不交给 CLI 也能打包、生成索引、拉取和处理依赖。 |
| [M3：发布生命周期对齐](https://github.com/GaTTGeng/HelmSharp/milestone/6) | 已在 1.3.0 完成 | 安装、升级、回滚、卸载、状态、历史和 hook 均具备可持久化的 revision 状态转换。 |
| [M4：Kubernetes 提交和等待语义](https://github.com/GaTTGeng/HelmSharp/milestone/4) | 已在 2.0.0 完成 | 已验证的 [提交与清理契约](helm-compatibility.md#kubernetes-提交与清理契约) 与 [就绪、等待、超时与取消契约](helm-compatibility.md#kubernetes-就绪、等待、超时与取消契约)、[可编译 SDK 示例](examples/kubernetes-wait-and-cleanup.md)、API 测试与 [Kind 生命周期测试证据](testing-kind-lifecycle.md)。 |
| [M5：OCI 注册表和来源证明](https://github.com/GaTTGeng/HelmSharp/milestone/5) | 已在 2.1.0 完成 | 2.0.0 支持使用 OpenPGP 签署和验证 Chart 来源证明。2.1.0 支持管理注册表凭据、拉取和推送 OCI Chart，以及列举仓库标签。 |
| [M6：公共 SDK 加固](https://github.com/GaTTGeng/HelmSharp/milestone/3) | 进行中 | 按能力拆分客户端，提供强类型结果，简化 values 构建，完善 API 文档、持续集成与发布检查。 |
| [M7：兼容性扩展研究](https://github.com/GaTTGeng/HelmSharp/milestone/7) | 研究中 | 对照 Helm 研究 [`.Capabilities` 中的 API 版本](https://github.com/GaTTGeng/HelmSharp/issues/149)和 [`kubeVersion` 的语义化版本约束](https://github.com/GaTTGeng/HelmSharp/issues/150)。评估依赖、使用者需求和持续集成成本，再[确定目标框架支持范围](https://github.com/GaTTGeng/HelmSharp/issues/395)。参见[目标框架决策记录](target-framework-decision.md)。 |
| [M8：Helm 渲染器与 Sprig 兼容性](https://github.com/GaTTGeng/HelmSharp/milestone/8) | 进行中 | 扩展集合、数值、字符串、日期、序列化及密码学辅助函数。逐个对照 Helm CLI 验证行为，并更新[函数兼容性矩阵](template-function-compatibility.md)。 |

## 什么算完成

一个兼容性事项准备好离开里程碑时，需要满足：

1. 行为被聚焦的单元测试、集成测试或基准输出测试捕获。
2. 兼容性页面说明已支持内容和剩余边界。
3. 公共 API 变化包含从用户视角出发的示例。
4. `net8.0`、`net9.0`、`net10.0` 的 Release 构建和测试通过。

## 参与贡献

优先从已有里程碑 issue 开始。新发现 Helm 差异时，请提交最小 Chart、Helm 命令、HelmSharp API 调用和两边输出。
