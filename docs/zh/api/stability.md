# 已发布的 2.x API 稳定性清单

**下列九个包中的所有公共类型和成员，从各自发布的版本起均为稳定 API。** [2.0.0](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.0.0)、[2.0.1](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.0.1) 和 [2.1.0](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.1.0) 均无符合[版本与兼容性策略](../../versioning.md#stable-and-experimental-apis)（英文）所列条件的实验性 API。稳定范围包括公开的底层辅助类型和第三方实现的扩展接口，不包括内部及私有实现细节。

## 逐包清单

2.0.0 和 2.0.1 各有 69 个公共类型，其中 6 个是接口。2.1.0 有 85 个公共类型，其中 8 个是接口。下表按版本统计类型数，不按目标框架重复计数。分类适用于全部公共成员，不限于表中示例。类型数相同不代表成员签名或行为相同。

| 包及命名空间（2.1.0 索引） | 分类 | 2.0.0 和 2.0.1 各版 | 2.1.0 | 全部公共接口及其他类型示例 |
| --- | --- | ---: | ---: | --- |
| [`HelmSharp.Action`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/zh/api/generated/action.md) | 稳定 | 23 | 23 | `IHelmClient`、`IHelmOptionsProvider`；`HelmClient`、`CommandResult`、`HelmProvenance` 和 `KubeVersionValidator` |
| [`HelmSharp.Chart`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/zh/api/generated/chart.md) | 稳定 | 9 | 9 | `HelmChart`、`HelmChartLoader`、`HelmValues`、`HelmYaml` 和归档限制 |
| [`HelmSharp.Engine`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/zh/api/generated/engine.md) | 稳定 | 15 | 15 | `HelmTemplateRenderer`、`TemplateParser`、`TemplateTokenizer` 和公开的语法树节点 |
| [`HelmSharp.Kube`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/zh/api/generated/kube.md) | 稳定 | 3 | 3 | `KubernetesManifestApplier`、`KubernetesResourceWaiter`、`ManifestIdentity` |
| [`HelmSharp.PostRenderer`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/zh/api/generated/postrenderer.md) | 稳定 | 1 | 1 | `IPostRenderer` |
| [`HelmSharp.Registry`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/zh/api/generated/registry.md) | 稳定 | 1 | 17 | `IOciRegistryClient`；2.1.0 新增 `IRegistryCredentialProvider`、`IRegistryCredentialStore`、`OciRegistryClient` 和传输相关类型 |
| [`HelmSharp.Release`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/zh/api/generated/release.md) | 稳定 | 4 | 4 | `HelmReleaseRecord`、`HelmReleaseHookRecord`、`HelmReleaseStore` 和 `HelmReleaseStoreException` |
| [`HelmSharp.Repo`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/zh/api/generated/repo.md) | 稳定 | 11 | 11 | `HelmChartRepository`、`HelmRepoIndexer`、`HelmRepoIndex` 和 `HelmPullRequest` |
| [`HelmSharp.Storage`](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/zh/api/generated/storage.md) | 稳定 | 2 | 2 | `IHelmReleaseStore`、`IHelmReleasePurgeStore` |

## 如何核对某个 API

上方各版发布说明均提供对应 NuGet 包的链接。逐包核对后，`net8.0`、`net9.0` 和 `net10.0` 的公共类型与接口清单一致，且与对应发布提交中的索引相符。各程序集均未使用 `ExperimentalAttribute` 或 `RequiresPreviewFeaturesAttribute`。表中包名链接指向 2.1.0 的声明。早期版本可查阅 [2.0.0 索引](https://github.com/GaTTGeng/HelmSharp/tree/1db9aca1921ebacf8f518c6516fb325d02f43024/docs/zh/api/generated)或 [2.0.1 索引](https://github.com/GaTTGeng/HelmSharp/tree/b22d90e375d17009254d08f8a09a0d68af7e9782/docs/zh/api/generated)。早期索引列出名称，不含完整签名。生成页中的源码链接可能指向 `master`，核对具体成员时应以对应版本的包为准。

**Registry：**[早期安装指南](https://github.com/GaTTGeng/HelmSharp/blob/616c6f1b25ee00f94727b437e22ec68f0bc3be97/docs/zh/guide/installation.md#L46)曾把 OCI 客户端称为“试验性”，但 API 文档和发布说明均未指定需要主动启用的实验性 API。2.1.0 允许回退到明文存储凭据的选项只改变运行时行为，不改变 API 的稳定性。Registry 的公共契约稳定，不代表它与 Helm 的所有行为都一致，具体范围见[兼容性约定](../helm-compatibility.md)。

## 2.2.0 新增 API

2.2.0 在上述三个目标框架上各有 **159 个公共类型，其中 24 个接口**。新增 API 均按默认规则归为稳定 API，没有需要主动启用的实验性 API。相较于 2.1.0：

- [Action](generated/action.md) 从 23 个公共类型增加到 96 个，其中包括 16 个新增的[能力接口](../packages/action.md#只依赖需要的操作)和 `HelmOperationResult<T>` 等结果类型。原有的 `IHelmClient` 契约不变。
- [Chart](generated/chart.md) 新增 `HelmValuesOptions`，公共类型从 9 个增加到 10 个。`HelmValues.BuildAsync` 新增重载，同时保留原有的两个重载。
- 其他七个包的公共类型数量不变。

以上数字来自 2.2.0 构建的程序集，而不是随分支变化的索引。按[安全修复例外](../../versioning.md#security-fixes)（英文）调整的插件安装行为见[插件来源要求](../packages/action.md#可信插件来源)。
