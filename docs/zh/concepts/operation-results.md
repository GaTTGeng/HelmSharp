# 架构决策：分别返回操作数据和命令输出

[English](../../concepts/operation-results.md) · [现有 Action API](../../api/generated/action.md) · [兼容性策略](../../versioning.md)

**实现进度：** `HelmSharp.Action` 已定义 [#293](https://github.com/GaTTGeng/HelmSharp/issues/293) 中的通用结果、诊断和证据类型。2.2.0 已实现[类型化发布查询](../packages/action.md#typed-release-inspection)、[类型化渲染与 Chart 检查](../packages/action.md#typed-rendering)、[类型化发布测试](../packages/action.md#typed-release-tests)、[类型化 Chart 分发](../packages/action.md#typed-distribution)、[类型化安装与升级](../packages/action.md#typed-deployment)和[类型化回滚与卸载](../packages/action.md#typed-lifecycle)。另有四个[只读仓库查询入口](../packages/action.md#typed-repository-queries)。其他未注明已实现的操作仍是设计方案。`IHelmClient` 和 `CommandResult` 未变更。

命令行需要可打印的文本，部署服务则需要确认哪个修订已写入、能否安全重试。退出码无法同时回答这两个问题。

## 决策

一次执行产生领域数据和执行证据，应用程序读取类型化结果，现有命令接口继续按原格式输出。不得解析标准输出、标准错误或进度消息来还原数据，不得为获取元数据重复执行命令，也不把操作结果当作发布记录持久化。沿用[现有执行边界](../../concepts/helm-client-boundaries.md)，包括异步流开始执行、失败和释放资源的时机。

`HelmOperationResult<T>` 记录操作结果：

- 只有操作已完成、`Value` 非空且不存在错误诊断时，`Succeeded` 才为真。空集合也是有效值。警告不会使成功变为失败。
- 失败时不提供 `Value`，且至少有一条错误诊断。可选的 `Evidence` 仅记录已确认的事实，包括尝试与实际保存的修订、分项结果、已确认的变更及恢复情况，不能当作成功值使用。明确区分已尝试、已确认和已恢复的变更。未知字段不填。例如，测试失败时仍能看到哪些 hook 已通过。
- `Diagnostics` 是有序且不为 null 的 `HelmDiagnostic` 列表。`ClusterMutation` 独立记录本次操作对集群的写入情况，与操作是否成功分开判断。调用方取消不转换成失败结果。

## 构造操作结果

以下示例构造一个带警告的成功结果，不执行任何操作。

```csharp
using HelmSharp.Action;

var warning = new HelmDiagnostic(
    nameof(IHelmClient.DependencyListAsync), "dependency.none", HelmOperationPhase.Load);
var result = new HelmOperationResult<IReadOnlyList<string>>(
    true, Array.Empty<string>(), new[] { warning }, HelmClusterMutation.None);
```

`T` 必须是引用类型。请传入不可变快照：构造函数复制诊断集合，`HelmOperationEvidence` 复制有序步骤，但不会克隆领域数据。只有接收方有权读取 `Value` 时，才可以序列化完整结果。运行报告应单独选取 `Diagnostics` 和 `Evidence`。失败结果不含成功值，至少有一条错误诊断，但可能已有确认写入，例如测试失败后保存了执行记录。

操作标识使用 `IHelmClient` 方法的完整名称。级别、类别和消息取自以下代码目录，不接受调用方提供的任意文本：

- `Info`: `operation.completed`
- `Warning`: `dependency.none`, `dependency.attention`, `lint.no_templates`, `lint.empty_manifest`, `lint.unclosed_expression`, `repository.refresh_failed`, `repository.omitted`, `repository.cache_skipped`, `release.values_reconstructed`, `test.logs_unavailable`, `kube.crd_skipped`
- `Error`: `validation.invalid_option`, `validation.unsupported`, `dependency.invalid_lock`, `dependency.failed`, `release.not_found`, `release.revision_missing`, `release.pending`, `release.revision_conflict`, `chart.invalid`, `render.failed`, `kube.forbidden`, `kube.failed`, `kube.unconfirmed`, `storage.read`, `storage.save`, `registry.unavailable`, `repository.unconfigured`, `repository.invalid`, `repository.cache_unavailable`, `hub.denied`, `hub.unavailable`, `hub.invalid_response`, `test.failed`, `operation.io`, `operation.timeout`

可选上下文只包括阶段、正整数修订号、HTTP 状态码（100–599）以及这些请求字段**名称**：`Chart`、`ChartPath`、`ChartReference`、`Remote`、`Keyword`、`RepoUrl`、`SkipSchemaValidation`、`ReleaseName`、`Namespace`、`Selector`、`OutputDir`、`ServerSideApply`、`Revision`、`MaxHistory`、`TimeoutSeconds`、`DeletionPropagation`、`Wait`、`WaitForJobs`、`Atomic`、`DryRun`、`ReuseValues`、`ResetValues`。安装与升级还可标明以下字段名称，不包含值：`DryRunRevision`、`Force`、`Devel`、`GenerateName`、`NameTemplate`、`TakeOwnership`、`RollbackOnFailure`、`RenderSubchartNotes`、`HideSecret`、`CaFile`、`CertFile`、`KeyFile`、`InsecureSkipTlsVerify`、`Username`、`Password`、`PassCredentials`、`PlainHttp`、`Keyring`、`Verify`、`DisableOpenApiValidation`、`EnableDns`、`DependencyUpdate`。应省略其他上下文。未知标识会被拒绝，错误消息不回显原文。步骤可记录执行结果和从零开始的条目序号，不记录 hook 名称或日志。使用 `System.Text.Json` 反序列化时，构造函数会重新检查约束并根据代码重建显示文本。

## 操作映射

每行对应一条[基线签名](https://github.com/GaTTGeng/HelmSharp/blob/b86fd39f01bb8e44cdfada64cd9e091e1a34c20a/tests/HelmSharp.ApiIndex.Tests/Snapshots/IHelmClient.signatures.txt)，编号即基线行号，已对照[接口声明](https://github.com/GaTTGeng/HelmSharp/blob/b86fd39f01bb8e44cdfada64cd9e091e1a34c20a/src/HelmSharp.Action/IHelmClient.cs)核验。括号用首个参数类型区分重载。`C` 表示 `Task<CommandResult>`（50 项），`S` 表示 `IAsyncEnumerable<string>`（1 项）。具体类独有的辅助方法不在此列。[能力发现](../../concepts/helm-client-capabilities.md)由另一份决策说明。

现有 `CommandResult.Succeeded` 表示 `ExitCode == 0`。`StandardOutput` 和 `StandardError` 均不能证明集群是否发生写入。异步流发出进度消息后仍可能失败。

已实现和拟议两列列出结果值 `T` 的名称，不定义新接口。`[]` 表示有序只读集合。标为 adapter 的行只保留现有返回形式。数据有明确类型不代表可以通过 HTTP 直接公开。

### 发布查询

| # | 成员 | 当前 | 已实现的结果值 | 语义 |
| ---: | --- | --- | --- | --- |
| 18 | `ListReleasesAsync` | C | `HelmReleaseSummary[]` | 按筛选条件和数量限制返回有序匹配项；空列表也是成功。 |
| 42 | `StatusAsync` | C | `HelmReleaseStatus` | 最新存储记录的标识、Chart、状态、时间和说明。 |
| 43 | `StatusRevisionAsync` | C | `HelmReleaseStatus` | 按修订号读取相同字段。 |
| 16 | `HistoryAsync` | C | `HelmRevisionSummary[]` | 按存储顺序返回各修订，包含失败的尝试。 |
| 14 | `GetValuesAsync` | C | `HelmReleaseValues` | 最新用户值或计算值的 YAML，并标明实际类型。 |
| 15 | `GetValuesRevisionAsync` | C | `HelmReleaseValues` | 按修订号读取相同字段。 |
| 12 | `GetManifestAsync` | C | `HelmStoredManifest` | 发布标识、修订号和已存 YAML；不重新渲染。 |
| 13 | `GetNotesAsync` | C | `HelmStoredNotes` | 修订号及可选的已渲染说明，不返回占位句。 |
| 11 | `GetHooksAsync` | C | `HelmReleaseHooks` | 修订号及有序 hook，保留事件、权重、策略和上次执行信息。 |
| 10 | `GetAllAsync` | C | `HelmReleaseSnapshot` | 同一修订的元数据、清单和用户值。 |

`HelmReleaseInspection` 提供八个 `*ResultAsync` 方法。状态和 values 查询用同一方法的 `revision` 参数选择版本：传零时诊断对应普通方法，非零时对应 `StatusRevisionAsync` 或 `GetValuesRevisionAsync`。其他六个方法在命令名的 `Async` 前加入 `Result`。每次调用最多读取一次列表或历史，`ClusterMutation` 始终为 `None`。

### 发布生命周期与测试

| # | 成员 | 当前 | 类型化结果值 | 语义 |
| ---: | --- | --- | --- | --- |
| 49 | `UpgradeInstallAsync` | C | `HelmDeployment` | 安装或升级、预览标志、尝试及已持久化的修订、恢复证据。 |
| 50 | `UpgradeInstallStreamAsync` | S | Stream adapter | 保留进度、预演输出和完成消息。需要类型化结果时改用对应入口，不重复消费或执行。 |
| 32 | `RollbackAsync(HelmRollbackRequest)` | C | `HelmRollback` | 目标修订、已预留的新修订（如有）、最终持久化及恢复情况。 |
| 33 | `RollbackAsync(string)` | C | `HelmRollback` | 沿用简写参数默认值，结果同上。 |
| 47 | `UninstallAsync(HelmUninstallRequest)` | C | `HelmRemoval` | 已删除和保留的资源、清除或保留历史、已保存的卸载修订号。 |
| 48 | `UninstallAsync(string)` | C | `HelmRemoval` | 沿用简写参数默认值，结果同上。 |
| 46 | `TestAsync` | C | `HelmTestRun` | 按 hook 记录通过、失败、超时或未执行；另记执行证据的持久化情况。无原始日志。 |

第 32、33、47、48 行对应内置 `HelmClient` 的两个[请求对象方法](../packages/action.md#typed-lifecycle)。`RollbackResultAsync` 区分目标修订与新修订；`UninstallResultAsync` 区分保存卸载记录和清除历史。删除计数只表示请求得到确认，不证明资源最终消失。

2.2.0 已实现第 46 行：[发布测试](../packages/action.md#typed-release-tests)返回 `HelmTestRun`。执行记录使用 `Evidence.Steps`，即使整个操作失败，也能按序号区分各测试的结果。最后的 `Save` 步骤只表示 hook 元数据的保存结果，不表示所有测试均已通过。

### 渲染与 Chart 检查

2.2.0 中的 `HelmRenderOperations` 已实现下表前十项。在命令名的 `Async` 前加入 `Result` 即可调用。[渲染迁移示例](../packages/action.md#typed-rendering)说明了文件导出边界和诊断处理。

| # | 成员 | 命令 | 类型化结果值 | 语义 |
| ---: | --- | --- | --- | --- |
| 44 | `TemplateAsync` | C | `HelmRender` | 清单 YAML，不混入进度消息。 |
| 45 | `TemplateWithNotesAsync` | C | `HelmRenderWithNotes` | 清单与可选说明分字段返回。 |
| 8 | `DiffAsync` | C | `HelmManifestComparison` | 最近一次已部署的清单（如有）与候选清单；读取集群历史。 |
| 17 | `LintAsync` | C | `HelmLintReport` | Chart 标识与检查计数；发现的问题进入诊断，有错误则检查失败。 |
| 39 | `ShowManifestAsync` | C | `HelmChartManifest` | Chart 渲染出的 YAML，不是已存发布记录。 |
| 37 | `ShowChartAsync` | C | `HelmChartMetadata` | Chart 名称、版本、应用版本与元数据。 |
| 41 | `ShowValuesAsync` | C | `HelmChartDefaults` | Chart 默认值 YAML，不是发布时覆盖的值。 |
| 40 | `ShowReadmeAsync` | C | `HelmChartReadme` | 可选的 README 内容，不返回占位提示。 |
| 38 | `ShowCrdsAsync` | C | `HelmChartCrds` | 有序 CRD 文档集合，允许为空。 |
| 36 | `ShowAllAsync` | C | `HelmChartContents` | 元数据、默认值、按路径组织的模板、CRD 和可选说明。 |
| 1 | `CreateAsync` | C | Command adapter | 保留生成脚手架后的确认消息；本决策不新增创作 API。 |

### 分发与依赖

2.2.0 中的 [`HelmDistributionOperations`](../packages/action.md#typed-distribution) 使用以下 11 个入口。将命令名末尾的 `Async` 替换为 `ResultAsync`。

| # | 成员 | 命令 | 类型化载荷 | 语义 |
| ---: | --- | --- | --- | --- |
| 19 | `PackageAsync(HelmPackageRequest)` | C | `HelmChartPackage` | 归档文件路径和打包后的 Chart 标识。 |
| 20 | `PackageAsync(string)` | C | `HelmChartPackage` | 按独立参数传入选项，归档结果同上。 |
| 21 | `PullAsync(HelmPullRequest)` | C | `HelmChartDownload` | 本地输出路径，以及能确认时的已解析 Chart 引用。 |
| 22 | `PullAsync(string)` | C | `HelmChartDownload` | 按独立参数传入选项，下载结果同上。 |
| 23 | `PushAsync` | C | `OciChartPushResult` | OCI 引用、清单摘要及已解析引用。 |
| 2 | `DependencyBuildAsync(HelmDependencyBuildRequest)` | C | `HelmDependencyBuild` | 锁定的依赖、暂存归档结果和提交状态。 |
| 3 | `DependencyBuildAsync(string)` | C | `HelmDependencyBuild` | 以 Chart 路径发起构建，结果同上。 |
| 4 | `DependencyListAsync(HelmDependencyListRequest)` | C | `IReadOnlyList<HelmDependencyStatus>` | 名称、版本、仓库标识和观测到的状态。 |
| 5 | `DependencyListAsync(string)` | C | `IReadOnlyList<HelmDependencyStatus>` | 按 Chart 路径查询，结果同上。 |
| 6 | `DependencyUpdateAsync(HelmDependencyUpdateRequest)` | C | `HelmDependencyUpdate` | 解析后的版本、锁文件写入和归档结果。 |
| 7 | `DependencyUpdateAsync(string)` | C | `HelmDependencyUpdate` | 按 Chart 路径更新，结果同上。 |

### 仓库、搜索与元数据

2.2.0 中的 [`HelmRepositoryQueries`](../packages/action.md#typed-repository-queries) 已实现第 29、35（仅本地缓存）、34 和 51 行。其余行不属于本次只读查询。

| # | 成员 | 命令 | 已实现或拟议的载荷 | 语义 |
| ---: | --- | --- | --- | --- |
| 26 | `RepoAddAsync` | C | `RepositoryChange` | 仓库名称及添加结果，不含凭据。 |
| 30 | `RepoRemoveAsync` | C | `RepositoryChange` | 仓库名称及移除结果。 |
| 29 | `RepoListAsync` | C | `IReadOnlyList<HelmRepositorySummary>` | 已配置的名称和脱敏后的端点。 |
| 27 | `RepoIndexAsync(HelmRepoIndexRequest)` | C | `RepositoryIndex` | 写入的索引路径及是否请求合并。 |
| 28 | `RepoIndexAsync(string)` | C | `RepositoryIndex` | 以目录及可选 URL 生成索引，结果同上。 |
| 31 | `RepoUpdateAsync` | C | `RepositoryRefresh` | 逐仓库结果及计数，而非仅有批次退出码。 |
| 35 | `SearchRepoAsync` | C | `IReadOnlyList<HelmRepositoryMatch>` | 仓库以及匹配的 Chart 标识和版本。 |
| 34 | `SearchHubAsync` | C | `IReadOnlyList<HelmHubMatch>` | 从服务响应取得包摘要，不解析命令输出的 JSON。 |
| 24 | `RegistryLoginAsync` | C | `CredentialChange` | 规范化主机名与存储结果，不含凭据内容。 |
| 25 | `RegistryLogoutAsync` | C | `CredentialChange` | 规范化主机名与删除结果，包括原本不存在的情况。 |
| 51 | `VersionAsync` | C | `HelmProductVersion` | HelmSharp 产品版本，并非 Helm CLI 版本。 |
| 9 | `EnvAsync` | C | Command adapter | 仅用于显示环境；不得把路径复制进诊断。 |

查询时，修订号 0 表示已存储的最高修订，不一定处于已部署状态；回滚时，0 表示先前未卸载的修订。指定发布或修订不存在是错误，缺少说明或 hook 列表为空则不是。较早记录的计算值可按需重建。发布类结果应一并保留发布名称、命名空间和解析后的修订号。

## 诊断与异常

每条诊断包括 `Info`、`Warning` 或 `Error` 级别、稳定的机器可读代码、类别、安全消息和操作名称。上下文只允许经过校验的阶段、字段标识、修订号或 HTTP 状态码。不得把任意输入、异常原文、响应体、凭据、带查询参数的 URL、清单、values 或 hook 日志复制进诊断。无法确认安全的字段应省略，不依赖局部遮盖字符串。领域数据本身也可能敏感，需要单独授权。序列化后用测试标记检查诊断及嵌套证据是否泄漏敏感信息。

| 类型化入口遇到的情况 | 约定 |
| --- | --- |
| 没有可列出的依赖 | 成功，返回空集合及 `Warning / dependency.none`。 |
| 选项组合非法或请求参数不受支持 | 写入前返回含字段标识的 `Validation` 错误。必填对象传入 null 等编程错误仍抛参数异常。 |
| 修订不存在、操作进行中、Chart 无效、渲染失败 | 分别使用 `release.revision_missing`、`release.pending`、`chart.invalid`、`render.failed` 等代码；不按异常文本猜测类别。 |
| 可预期的 Kubernetes、存储、镜像仓库或 I/O 失败 | 记录失败阶段与类别，例如 `kube.forbidden`、`storage.save`、`registry.unavailable`。不能只根据状态码判断是否重试。 |
| 批量刷新仓库已完成，但部分条目失败 | 返回分项结果并对失败的仓库发出警告。批次完成不代表每个仓库均已刷新；批次本身失败则返回错误。 |
| 操作自身的期限已到 | 能确认原因为超时时返回 `Timeout` 错误，保留已观测到的变更。 |
| 调用方取消 | 抛出 `OperationCanceledException`，枚举过程中同样适用。取消与超时同时发生时优先处理调用方取消，不能转换为成功、警告或普通超时。 |
| 未预期的故障或原因不明的取消 | 继续抛出异常，不做笼统捕获，也不把异常原文作为公开诊断。底层库的异常契约不变。 |

上述规则只用于**新增的类型化操作**。保留现有成员各自的签名、默认值、输出、流分块和异常行为。例如，现有 Hub 搜索在 HTTP 代码块内捕获异常，发布测试则区分调用方取消与超时。不能据此假设所有旧方法都遵循新分类。

## 单独判断集群写入状态

Kubernetes 写入包括创建命名空间和 CRD、执行 hook 和测试、存储发布记录、清理与恢复。读取、本地文件、凭据存储和 OCI 发布不计入集群写入。因此，集群状态为 `None` **不代表**可以安全重复打包或推送。

| 状态 | 判定依据 | 示例 |
| --- | --- | --- |
| `None` | 未发出任何集群写请求。 | 预演成功，或读取时发现存在待处理修订。 |
| `Succeeded` | 已确认请求的集群变更和必要的持久化操作均完成。 | 实际升级完成资源应用、请求的等待步骤及新修订保存。 |
| `Failed` | 已发出写请求并确认被拒绝，此前没有写入生效。 | 第一次写入就被权限检查拒绝。 |
| `Partial` | 部分写入已确认，工作流失败，相关变更均可判定。 | 应用资源成功，后续写入被拒绝；若原子恢复已确认，另行记录。 |
| `Unknown` | 重要写请求的结果尚不明确，即使其他写入已确认。 | 发布保存请求已发出，收到确认前连接断开。 |

状态不确定时优先用 `Unknown` 而非 `Partial`，仍保留已确认的变更。恢复结果另记为未尝试、成功、失败或未知。补偿成功不能抹去失败尝试，也不能证明没有发生写入。失败的测试仍可能留下 hook 执行证据。任务取消、异常或提前停止枚举都**没有最终结果凭证**；若可能已经写入，应用应先按状态不确定处理，直至核对历史和实时资源。不能凭原子操作标志推断恢复成功。

## 增量命名与迁移

最初的 1.x 方案采用增量命名：`<Operation>ResultAsync`（如 `StatusResultAsync`），不按返回类型重载，也不给现有 `IHelmClient` 实现方增加要求。两种调用形式共用结果时，优先使用一个基于请求对象的类型化入口，并明确映射简写参数的默认值。保留只提供命令输出的操作。不能从旧实现推断它支持类型化结果，包括基线第 15、32、43 行有默认实现的方法。

**2.0 已经发布。** 历史上的 1.x → 2.0 迁移不意味着要移除 `CommandResult`。采用 1.x 风格的调用方在 2.x 继续使用对应命令方法。独立的类型化入口应通过源码和二进制兼容性检查后，在次版本中增量发布。本决策不启动弃用。将来如需移除稳定 API，应按[兼容性策略](../../versioning.md)提供替代方案和非错误级别的弃用警告，至少保留一个稳定次版本且满六个月，之后才可在符合条件的主版本移除。存储的发布记录不变。

### 两个调用方迁移示例

- **HTTP 预览：** 在 2.2.0 中只调用一次 `HelmRenderOperations.TemplateResultAsync`。已授权且成功的请求返回清单字段作为 YAML，校验错误映射到 HTTP 400 并携带白名单内的代码，不返回标准错误原文。带警告的成功可返回 HTTP 200。请求取消应向上传递。
- **发布自动化：** 在内置客户端上将缓冲调用 `UpgradeInstallAsync` 替换为 `HelmClient.UpgradeInstallResultAsync`，不要在消费进度流后再次执行。成功时记录已确认的修订号。待处理操作冲突且状态为 `None` 时，等待现有操作完成。遇到 `Partial` 或 `Unknown` 时，重试前核对历史和受影响的资源。发出写请求后若被取消，单独安排同样的核对并重新抛出异常。

## 后续实现的验证要求

逐条对照当前声明与冻结签名，检查 51 条映射及重载。保留现有输出和异常行为测试。实现类型化操作时，分别在发出请求前、应用资源后、保存及恢复阶段注入故障，独立测试取消与超时。检查仅有警告的成功、序列化后的脱敏，以及最新和指定修订的选择。这些是后续实现的要求，不表示本决策已验证运行时行为。
