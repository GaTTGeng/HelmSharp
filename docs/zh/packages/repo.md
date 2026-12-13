# HelmSharp.Repo

`HelmSharp.Repo` 管理传统 HTTP Chart 仓库：本地仓库定义、缓存索引、搜索、带摘要校验的拉取，以及 `index.yaml` 生成。

```powershell
dotnet add package HelmSharp.Repo --version 2.1.0
```

主要 API 是 `HelmChartRepository`。长期运行的服务应传入明确的 `HelmRepositoryOptions` 路径，避免租户或并发任务共享仓库、凭据和缓存索引。仅传关键词的 `SearchRepoAsync` 重载只读取已配置仓库的缓存索引，不访问网络；传入仓库 URL 的重载会先获取并缓存该仓库索引，再执行搜索。

`HelmRepoIndexer` 生成仓库元数据，`HelmPullRequest` 描述拉取和可选安全解包。通过仓库索引解析且索引中提供摘要的 Chart，默认由 `VerifyDigest` 校验下载的归档。直接使用 `.tgz` URL 时没有索引提供的预期摘要，因此应由调用方自行固定并校验内容。传统 HTTP 仓库、本地依赖和语义版本选择在范围内；OCI 认证和 provenance 验证不在范围内。

完整流程见[Chart 交付](../guide/chart-distribution.md)，成员见[生成的 Repo API](../api/generated/repo.md)。

## Chart 版本选择追踪（尚未发布）

通过 .NET `ActivityListener` 或 OpenTelemetry 配置订阅 `HelmSharp.Repo` 活动源。HelmSharp 不安装监听器或导出器。没有订阅者时不创建 span。

拉取 Chart 时，每次被采样的版本查询会生成一个名为 `helmsharp.chart.version.resolve` 的内部 span。它只计量从已加载的索引中选择单个 Chart 版本的耗时，包括精确版本、版本范围和最新稳定版。获取索引、下载归档、直接拉取归档或 OCI Chart，以及仓库搜索均不在此范围内。

该 span 沿用当前追踪上下文。监听器请求全部数据时，HelmSharp 只设置状态（`Ok` 或 `Error`），不添加状态说明、标签、事件、链接或 baggage，也不附带 Chart 名称、版本、URL、路径、凭据或异常详情。调用方仍收到原有结果或异常。
