# HelmSharp.Action

`HelmSharp.Action` 是面向应用的 Helm 风格操作包。API、worker、operator 或 CLI 只要除了清单文本之外还拥有其他职责，就应从它开始。

```powershell
dotnet add package HelmSharp.Action --version 2.2.0
```

它会带入 chart、渲染、Kubernetes、release、仓库、registry、存储和 post-renderer 层。应用只渲染 YAML 时，应使用 `HelmSharp.Chart` 与 `HelmSharp.Engine`。

启用 `HelmTemplateRequest.IncludeCRDs` 会将根 Chart 和已启用依赖的 `crds/` 静态 YAML 放在模板清单之前，不交给后处理器。目录导出保留 CRD 文件内容，沿用库的扁平文件命名。默认仍为 false；模板生成的 CRD 不受影响。

## 入口

`HelmClient` 实现 `IHelmClient`，并接收 `IHelmOptionsProvider`。将产品默认值——命名空间、field manager 和超时——放在这个 provider 中。`TemplateAsync` 从 `HelmTemplateRequest.KubeVersion` 和 `ApiVersions` 获取目标 capabilities，因此每个渲染请求都要设置这些字段。这些命令方法返回 `CommandResult`，调用方无需把异常再解析成命令行形态，就能处理输出与错误。

| 操作 | 请求或方法 | 先阅读 |
| --- | --- | --- |
| 渲染 Chart | `TemplateAsync(HelmTemplateRequest)` | [渲染 Chart](../guide/first-render.md) |
| 安装或升级 | `UpgradeInstallAsync(HelmUpgradeInstallRequest)` | [发布工作流](../guide/release-workflows.md) |
| 回滚或卸载 | `RollbackAsync`、`UninstallAsync` | [发布工作流](../guide/release-workflows.md) |
| 检查已存储 release | `StatusAsync`、`HistoryAsync`、`GetManifestAsync`、`GetValuesAsync` | [发布工作流](../guide/release-workflows.md) |
| 打包、生成索引、拉取或解析依赖 | `PackageAsync`、`DependencyBuildAsync` 等请求对象方法 | [Chart 交付](../guide/chart-distribution.md) |

检查读取的是已存储 revision，不会重新渲染今天版本的 Chart。revision `0` 选择最新存储记录，包括保留卸载记录。`ListReleasesAsync` 列出已部署 revision，并支持逗号分隔、完全匹配的 `key=value` 标签选择器。

## 类型化发布查询 {#typed-release-inspection}

2.2.0 新增 `HelmReleaseInspection`。使用已有的 `IHelmOptionsProvider` 创建 `new HelmReleaseInspection(optionsProvider)`。它使用内置客户端的配置和只读存储，不会把第三方 `IHelmClient` 自动转换成内置客户端。发布名必须是非空的 Kubernetes 标签值。需要原有命令输出时，继续调用原方法即可。

**状态接口。** 用一次 `StatusResultAsync` 替代 `StatusAsync` 加 JSON 解析。先验证调用方有权查询指定的发布和命名空间，再只返回所需字段。读取成功不代表发布成功：最新修订可能是失败或已卸载状态。

<<< @/snippets/HelmSharp.DocsSnippets/ReleaseInspectionExamples.cs#status{csharp}

**自动化任务。** 用 `GetValuesResultAsync` 替代 `GetValuesRevisionAsync`。指定修订号可固定版本，传零选择最高修订号。旧记录缺少计算值时，会用存储的默认值和用户值重建，查询成功并返回 `release.values_reconstructed` 警告。

<<< @/snippets/HelmSharp.DocsSnippets/ReleaseInspectionExamples.cs#values{csharp}

`ListReleasesResultAsync` 先按标签筛选再应用正数上限；`HistoryResultAsync` 包含失败修订。没有匹配项时列表为空；找不到发布或指定修订时，分别返回 `release.not_found` 或 `release.revision_missing`。存储记录无法解码时返回 `storage.read`。取消请求仍抛出 `OperationCanceledException`。

`GetManifestResultAsync` 不重新渲染。说明缺失时 `GetNotesResultAsync` 的 `Notes` 为 null；没有 hook 时 `GetHooksResultAsync` 返回空集合。`GetAllResultAsync` 在一次读取中获取同一修订的元数据、清单和用户值。结果值可能含敏感信息，不应直接记录整个结果或向未获授权者转发。参见[查询结果类型](../concepts/operation-results.md#发布查询)。

## 类型化渲染与 Chart 检查 {#typed-rendering}

2.2.0 新增这组方法。[结果映射](../concepts/operation-results.md)列出了所有类型化方法的结果值。

这十个类型化操作由独立的 `HelmRenderOperations` 提供。把命令名末尾的 `Async` 换成 `ResultAsync` 即可，无需给现有 `IHelmClient` 实现新增成员。只有比较清单时会读取发布历史。十个操作都返回 `HelmClusterMutation.None`，但仍可能下载 Chart 或调用自定义后处理器。

```csharp
using HelmSharp.Action;

static async Task<string?> PreviewAsync(
    IHelmOptionsProvider options, string chartPath, CancellationToken cancellationToken)
{
    var operations = new HelmRenderOperations(options);
    var result = await operations.TemplateResultAsync(
        new HelmTemplateRequest { Chart = chartPath, ReleaseName = "preview" }, cancellationToken);
    if (!result.Succeeded)
    {
        // 只记录诊断标识，不记录输入值或异常原文。
        foreach (var finding in result.Diagnostics)
            Console.Error.WriteLine($"{finding.Operation}: {finding.Code}");
        return null;
    }
    return result.Value!.Manifest; // 仅返回给有权查看清单的调用方。
}
```

- 模板渲染与差异比较要求 Chart 与发布名称非空。比较时必须使用有效的 Kubernetes 标签值作为显式发布名，并指定或配置非空的命名空间。没有已部署记录时，`CurrentManifest` 为 null；`ProposedManifest` 仍按全部历史中的最大修订号加一进行渲染。
- `TemplateResultAsync` 返回后处理后的 YAML。指定非空 `OutputDir` 会在任何读写前返回 `validation.unsupported`。导出文件仍用 `TemplateAsync`。`TemplateWithNotesResultAsync` 和原命令一样直接加载本地路径，忽略输出目录。说明单独放在 `Notes` 字段；无内容时为 null。
- Lint 只有警告时仍成功，出现错误时不返回结果值。Chart 检查保留默认值原文、按顺序排列的 CRD 文档和按路径索引的模板。缺少 README 时返回 null，不返回命令占位语；类型化接口也能读取归档根目录的 README。
- `CreateAsync` 的脚手架创建确认和 `EnvAsync` 的环境展示仍只提供命令输出，不属于类型化查询。元数据也可能包含私有引用，不要记录完整结果。

## 类型化安装与升级 {#typed-deployment}

2.2.0 新增 `HelmClient.UpgradeInstallResultAsync`。它只在内置客户端上提供，不要求现有 `IHelmClient` 实现方修改代码。先授权目标并确认 Chart 可信。命令、流和类型化入口共用一次执行逻辑，三者只选一种，不要为了取得结果再次部署。

<<< @/snippets/HelmSharp.DocsSnippets/DeploymentExample.cs#deploy{csharp}

- 成功时，`Value` 提供发布名、命名空间、修订号和安装或升级标志。预览只返回请求的修订号，`IsDryRun` 为真，不读取集群历史或写入发布。类型化入口要求发布名是非空标签值、命名空间非空、超时时间和预览修订号为正数。
- 失败时 `Value` 为空。若最新修订仍在处理中，返回 `release.pending` 和 `None`，诊断中的修订号属于已有操作。`AttemptedRevision` 是本次选定的修订；`PersistedRevision` 只表示保存获得确认，保存的可能是失败记录。即使补偿成功也不会把失败改成成功。
- 仅依据实际写入和补偿记录判断结果，不依据 `Atomic` 推断已恢复。可选 CRD 请求明确遭拒时报告 `kube.crd_skipped` 警告；结果未确认时报告 `kube.unconfirmed`，即使发布已写入也不能视作全部成功。遇到 `Partial`、`Unknown` 或发出请求后被取消，先核对历史和资源。调用方取消抛出异常，不返回收据。

## 类型化回滚与卸载 {#typed-lifecycle}

2.2.0 在内置 `HelmClient` 上新增两个入口，不要求 `IHelmClient` 实现方新增方法。用一次类型化调用**替代**对应命令。这不是预览，会执行原有生命周期及已配置的 hook。请先确认调用方有权限，且已存储的发布内容可信。

**回滚。** 修订号为零时选择当前修订之前最近的未卸载修订。请求对象默认等待就绪；若要沿用简写命令的行为，设置 `Wait = false`。

<<< @/snippets/HelmSharp.DocsSnippets/LifecycleExamples.cs#rollback{csharp}

成功时返回选中的目标修订和新部署的修订。失败时，若已选中目标，首条诊断标明该目标，`Evidence.AttemptedRevision` 是本次计划写入的新修订号。`release.revision_conflict` 表示其他操作已预留该修订。已持久化的修订仍可能处于待处理或失败状态。`Recovery = Succeeded` 仅指已将本次持有的预留修订标记为失败，并保存失败信息，**不表示资源已恢复**。

**卸载。** 默认清除历史。下例改为保留历史并等待删除。此后可不设 `KeepHistory` 再次卸载，仅清除原先保留的历史，不重复资源删除阶段（`HistoryOnly`）。

<<< @/snippets/HelmSharp.DocsSnippets/LifecycleExamples.cs#remove{csharp}

- `DeletedCount` 只统计收到确认的清单删除请求，不代表垃圾回收已完成。`AlreadyAbsentCount` 统计资源已不存在的幂等响应，`RetainedCount` 统计按保留策略跳过的条目。`PurgedRevisionCount` 单独统计清除的历史记录。成功保留历史时，`TombstoneRevision` 对应新卸载记录。若其写入失败，`PersistedRevision` 可能只对应旧修订的状态更新或 hook 元数据保存。
- 失败时 `Value` 为空。按顺序查看 `Evidence.Steps`：清理条目按观察顺序编号，`NotRun` 表示按策略保留，`Succeeded` 包括已不存在的资源。带序号的 `Save` 成功步骤表示清除的记录。只要有重要写入未确认，`Unknown` 优先于 `Partial`。
- 类型化入口在写入前检查发布标签和实际命名空间。回滚或等待删除时要求超时为正数。卸载时若不等待，零或负数超时会禁用操作总计时器，hook 仍使用配置中的备用超时。调用方取消时抛出异常，不返回收据。可能已写入时先核对历史和资源，再决定是否重试。

## 类型化发布测试 {#typed-release-tests}

2.2.0 新增 `HelmReleaseTestOperations`。只对已获授权的可信发布运行测试。hook 可能创建或删除资源，并更新发布存储。用一次 `TestResultAsync` **替代** `TestAsync`，不要为了获取输出重复执行。超时时间必须为正数。

<<< @/snippets/HelmSharp.DocsSnippets/ReleaseTestExample.cs#test{csharp}

- 选择最新的已部署修订。找不到时返回 `release.not_found`。没有测试时，操作成功，`Value.Tests` 为空，不写入集群。全部通过且记录保存成功时，按执行顺序返回 hook 名称、种类和起止时间。不要把这些名称写入公共日志。
- `Evidence.Steps` 中的 `Test` 步骤按权重、名称、种类、路径排序，从零开始编号。单项失败后继续执行；操作超时记为 `TimedOut`，余下测试记为 `NotRun`。失败时 `Value` 为空，仍可查看步骤。只有确认保存了 hook 元数据，才会设置 `PersistedRevision`。调用方取消时仍会尝试保存，随后抛出异常。重试前先核对历史记录和集群状态。
- 两种入口都不读取 Pod 日志。类型化入口请求 `showLogs: true` 会收到 `test.logs_unavailable` 警告。执行记录不包含 hook 名称、原始日志或异常消息。旧版 `TestAsync` 的文本输出和 `showLogs` 行为不变。

## 类型化 Chart 分发与依赖 {#typed-distribution}

2.2.0 提供 `HelmDistributionOperations`。将[操作映射](../concepts/operation-results.md)中这 11 行方法名末尾的 `Async` 换成 `ResultAsync`。每项操作只执行一次，不要为获取路径或摘要再调用命令版。

<<< @/snippets/HelmSharp.DocsSnippets/DistributionExample.cs#package{csharp}

- 打包结果提供实际归档路径、名称和版本。启用 `DependencyUpdate` 时，先完成更新；更新失败则不打包。类型化方法在执行前拒绝 `SkipSchemaValidation = true`。
- 拉取结果提供本地路径。索引解析返回 `名称:版本`，OCI 拉取返回实际请求的标签或摘要引用。直接归档 URL 或本地路径没有解析出的引用，该值为 null。仅 OCI 支持推送。只有 Registry 确认清单后，才会返回 `OciChartPushResult` 的引用、清单摘要和固定摘要引用。
- 依赖列表区分实际状态和告警。`IncludeDiagnostics = false` 可关闭 `dependency.attention`。未声明依赖时，列表、更新和构建都成功并返回 `dependency.none`，不提交归档或锁文件。构建前先校验 `Chart.lock`，不重写它。更新与构建都区分实际版本和锁定约束，以最终路径报告归档的安装、复用和删除。更新还报告是否改写了锁文件。
- 仅向授权调用方返回载荷。不要记录含路径的完整结果。`ClusterMutation.None` 只表示没有向 Kubernetes 写入数据，不能排除本地或仓库变化。调用方取消会抛出异常；失败或取消后，重试前先核实目标状态。

## 只读仓库查询 {#typed-repository-queries}

2.2.0 提供 `HelmRepositoryQueries`。使用 `new HelmRepositoryQueries()` 读取 Helm 默认位置，也可传入应用控制的配置文件路径和索引缓存目录。文件不存在时可读取缓存目录内的旧版 `repositories.json`；若只传入配置文件路径，则不会回退到环境中的旧目录。不要使用 HTTP 请求中的路径。

**HTTP 接口。** 先验证调用方对目录的访问权限。用 `RepoListResultAsync` 读取名称和 HTTP(S) 来源，仅返回接口需要的字段。来源只含协议、主机和非默认端口，不可当作下载地址。无法确认来源时返回 null。名称或来源被省略时，检查 `repository.omitted`。

<<< @/snippets/HelmSharp.DocsSnippets/RepositoryQueryExamples.cs#http{csharp}

**发布服务。** `SearchRepoResultAsync` 只查本地索引，按名称或描述匹配，选取稳定版本。缺少部分缓存会返回 `repository.cache_skipped`；无可读索引或无可用仓库会失败。示例要求精确匹配且无告警，未确认版本时停止后续发布。

<<< @/snippets/HelmSharp.DocsSnippets/RepositoryQueryExamples.cs#release{csharp}

只有 `SearchHubResultAsync` 会联网。它按服务顺序最多返回 20 个包的名称、版本和可用的仓库名。HTTP 401 或 403 对应 `hub.denied`，明确的 HTTP 超时对应 `operation.timeout`。查询结果中的标识符限字母、数字及 `._-+`。`VersionResultAsync` 返回 HelmSharp 产品版本。调用方取消会抛出异常。

直接按仓库 URL 搜索会写入缓存，类型化查询因此拒绝显式的 `repoUrl`。直接 URL 搜索、仓库增删、生成索引、刷新缓存、Registry 登录和退出、环境显示仍使用命令接口。

## 只依赖需要的操作

2.2.0 新增以下接口。内置 `HelmClient` 同时实现这些接口和 `IHelmClient`。原有调用方和第三方实现无需改动。这些接口缩小了业务代码的依赖范围，不改变 NuGet 包的依赖关系。

只渲染模板或附带说明的模板时，传入 `IHelmRenderer` 即可。若要与已部署的 release 对比，请单独使用 `IHelmReleaseDiff`，因为对比需要读取集群中的发布历史。

<<< @/snippets/HelmSharp.DocsSnippets/ClientCapabilities.cs#render-only{csharp}

安装、升级、卸载、不等待就绪的回滚和测试 hook 由 `IHelmReleaseClient` 提供。下面的示例只做试运行。只读查询使用 `IHelmReleaseReader`。

<<< @/snippets/HelmSharp.DocsSnippets/ClientCapabilities.cs#release-only{csharp}

使用第三方实现时，应分别检查它是否支持按修订版本查询状态、查询 values，以及带选项的回滚。仅实现 `IHelmClient` 并不保证支持这些操作。下例中，返回 null 表示客户端未声明支持按版本查询状态；实际查询失败时仍返回原始结果或抛出异常。

<<< @/snippets/HelmSharp.DocsSnippets/ClientCapabilities.cs#optional-status{csharp}

对 `IHelmRevisionValuesReader` 和 `IHelmRollbackRequestClient` 也应先做同样的判断。不要用最新版本的 values 代替指定版本，也不要静默丢弃回滚选项。各重载的归属见[能力划分表（英文）](../../concepts/helm-client-capabilities.md)。

### Chart 与依赖

使用 `IHelmDependencyClient` 列出、构建或更新依赖。如果检查或查看 Chart 是可选功能，请先判断客户端是否实现了 `IHelmChartClient`。以下示例中的 `null` 表示客户端没有声明这项能力，不代表 Chart 不存在。

<<< @/snippets/HelmSharp.DocsSnippets/ClientCapabilities.cs#chart-dependencies{csharp}

创建 Chart 骨架使用 `IHelmChartCreator`，打包和拉取使用 `IHelmChartDistributionClient`。这两者都不代表客户端支持推送。即使客户端能管理 registry 凭据，推送前也要单独检查 `IHelmChartPublisher`。

仅当确认旧版客户端支持某个接口的**全部操作**时，才在启动时显式绑定。例如，`HelmChartAdapters.ForInspection(legacy)` 只提供检查和查看功能。其余工厂方法为 `ForCreation`、`ForDistribution`、`ForPublication` 和 `ForDependencies`。适配器只转发调用，不探测能力，也不接管客户端的生命周期。请只注册已确认支持的接口，并保留客户端原有的生命周期。

### 仓库、registry 与搜索

使用 `IHelmRepositoryClient` 管理仓库、生成索引和搜索仓库中的 Chart。搜索 Artifact Hub 需要单独访问网络，请先判断客户端是否实现了 `IHelmHubSearch`。以下示例中的 `null` 表示客户端没有声明 Hub 搜索能力；返回失败的 `CommandResult` 则表示已调用搜索，但操作失败。

<<< @/snippets/HelmSharp.DocsSnippets/ClientCapabilities.cs#repository-hub{csharp}

通过 `IHelmMetadataClient` 获取版本和环境信息。`IHelmRegistryClient` 用于管理存储的凭据。登录成功不代表已验证 registry 访问权限。仓库和 registry 接口都不保证支持 OCI 传输，拉取和推送时应分别检查 `IHelmChartDistributionClient` 和 `IHelmChartPublisher`。

如果已知旧版客户端实现了某个接口的**全部操作**，可以使用 `HelmServiceAdapters` 中对应的工厂方法：`ForRepositories`、`ForRegistry`、`ForMetadata` 或 `ForHubSearch`。适配器只暴露所选接口，不接管客户端的生命周期，不探测能力，也不改变原有客户端的类型。

## 迁移到按作用域注册的客户端

2.2.0 中的 `HelmSharp.Action` 引用了 `Microsoft.Extensions.DependencyInjection.Abstractions` 8.0.2。使用宿主应用的容器，导入 `HelmSharp.Action` 和 `Microsoft.Extensions.DependencyInjection` 即可。注册是可选的，原有的直接构造方式仍然可用。

**内置客户端。** 保留应用已有的 `IHelmOptionsProvider` 注册，通常使用 scoped 生命周期。在启动时，将宿主的服务集合传给以下方法。原来单独注册的 `AddScoped<IHelmClient, HelmClient>()` 或 `AddScoped<HelmClient>()` 可以保留。

<<< @/snippets/HelmSharp.DocsSnippets/ClientRegistration.cs#register-previews{csharp}

从请求或任务的作用域中解析使用方，不要从根容器解析。在同一作用域内，具体客户端、`IHelmClient` 和全部 16 个默认能力接口指向同一个实例。新的作用域会获得新的客户端。已有的能力接口注册和按键注册保持不变。每次操作使用各自的请求和取消令牌，以下两个使用方都无需依赖服务提供程序。

<<< @/snippets/HelmSharp.DocsSnippets/ClientRegistration.cs#preview-consumers{csharp}

**自定义客户端。** 先注册客户端。对于未指定键的客户端，如果使用自定义实现、工厂、现有实例或非 scoped 生命周期，或者存在多个客户端注册，`AddHelmClientCapabilities()` 不会添加任何服务。这样既不会创建第二个客户端，也不会试调用未支持的操作或改变对象的释放责任。

启动时只绑定已确认支持的能力。例如，旧版 scoped 客户端已实现 Hub 搜索时，可导入 `Microsoft.Extensions.DependencyInjection.Extensions`，注册以下不接管客户端生命周期的适配器。不确定是否支持时请省略此注册。必须搜索 Hub 的使用方直接依赖 `IHelmHubSearch`；可选功能应单独检查此绑定。被包装的客户端类型不会改变。

<<< @/snippets/HelmSharp.DocsSnippets/ClientRegistration.cs#register-hub{csharp}

## 重要的生命周期约束

评审时使用试运行。安装、升级、回滚和保留历史的卸载会留下供后续检查的 Secret 生命周期记录；默认卸载会清除历史。成功升级和回滚会 supersede 之前的已部署 revision。只有在构造生命周期记录并启动持久化处理后发生的失败才会保留失败 revision；验证、Chart 加载或渲染、客户端或历史初始化以及命名空间创建可能更早失败，因而不会留下 revision。未实现的选项会在变更集群前失败，不会被悄悄忽略。

传统 HTTP 仓库和本地依赖已支持。完整 OCI 认证和全部 Helm CLI 开关并不是 `2.2.0` 的保证；当前边界请看[兼容性](../helm-compatibility.md)。

## 插件名称与存储边界

`HelmPluginManager` 将配置的插件目录视为安全边界。请传入一个可移植的插件名称，而不是路径：名称可包含 ASCII 字母、数字、点、下划线和连字符，且必须以字母或数字开头和结尾。安装、卸载和运行操作都会拒绝绝对路径、目录分隔符、`.`、`..`、空白字符、`CON` 或 `NUL` 等 Windows 设备名，以及链接形式的插件目录。

### 可信插件来源

**插件拥有宿主进程的操作系统权限。** `RunAsync` 不提供沙箱。使用 HTTPS 或固定下载摘要都不能保证代码安全。不要通过服务 API 让不可信租户直接安装或运行插件。若服务必须处理不可信代码，请使用外部沙箱隔离。请确保源目录和插件根目录均由可信方管理。

原构造函数仍允许可信本地目录，远程地址默认要求使用 HTTPS。要固定某个版本，请先从独立的可信来源获取 SHA-256，再为该文件单独创建管理器：

```csharp
var plugins = new HelmPluginManager(pluginDirectory, new HelmPluginInstallOptions
{
    AllowedHosts = ["packages.example.org"],
    IsRemoteSourceAllowed = uri => uri.IsDefaultPort && uri.AbsolutePath == "/releases/demo.zip",
    ExpectedSha256 = trustedReleaseSha256,
    RequireSha256 = true
});
await plugins.InstallAsync("demo", "https://packages.example.org/releases/demo.zip", ct);
```

安装程序先在插件根目录下新建一个独立的临时目录，写入文件和 `plugin.json`。`List` 不列出临时目录，`RunAsync` 也不能通过名称访问它。文件全部写完后，程序通过一次重命名发布插件，不覆盖已有安装。请使用支持同目录原子重命名的文件系统。重命名成功后安装即生效，此后取消不会撤销安装。

发布前写入失败或取消时，程序仅清理本次安装的临时目录。若进程崩溃或系统拒绝清理，可能会留下未列出的临时目录。请等所有安装结束后再检查残留目录。已有插件名称和元数据无需迁移。

- 管理器在构造时复制主机列表，按 ASCII 主机名精确匹配，不区分大小写，不含端口或通配符。列表为 null 时不限主机，空列表则禁止所有远程来源。额外检查函数可进一步限制初始地址和每一次解析后的重定向地址，最多允许五次重定向。仅使用不含凭据或片段标识的可信地址。
- 原有 HTTP 地址应迁移到 HTTPS。显式启用 `AllowInsecureHttp` 可接受初始 HTTP 地址，但 HTTP 不提供机密性和完整性保护。HTTPS 请求不能重定向至 HTTP。自定义 `HttpMessageHandler` 由调用方管理生命周期，必须可信、保留 TLS 验证、仅发送单次匿名请求，并禁用自动重定向、Cookie 和凭据。
- 摘要格式为 64 位十六进制数，可带 `sha256:` 前缀。只要提供了摘要就会核对。启用 `RequireSha256` 后，若缺少摘要，即使已设置自定义验证函数，构造管理器时也会报错。两项都未设置时不要求摘要。
- 核对的是最终响应体的完整字节，先校验，再解压或解码。匹配只说明这份内容与可信摘要一致，不能证明发布者身份、归档安全性或代码执行安全性，也不能发现安装后的改动。
- `VerifyContentAsync` 可对独立的字节副本执行额外检查。若配置了摘要，先核对摘要。函数返回 false、抛出异常或被取消都会阻止安装。通过校验的脚本按原始字节写入；未设置摘要和验证函数时，仍按原有方式将文本转换为 UTF-8。
- 纯文本脚本请使用 `/releases/demo.sh` 等非归档 URL。若旧地址以 `.zip` 结尾却返回脚本，请更换原始 URL，并同步更新路径白名单。格式不匹配时会拒绝安装，不会把文件当成脚本。
- 原始 URL 的扩展名必须与下载内容一致：`.zip` 对应 ZIP，`.tgz` 和 `.tar.gz` 对应单个 gzip 压缩的 tar 包。不要将 ZIP 改名为 `.tgz`。仅支持使用相对路径的普通文件和目录，拒绝链接、特殊条目、路径冲突和顶层 `plugin.json`，该元数据文件由管理器生成。
- 解压保留子目录，不恢复归档中的权限位，不运行安装命令。下载上限 32 MiB，单文件上限 16 MiB，解压总量上限 64 MiB（包括 tar 头和填充），最多 1,024 个条目（包括 tar 元数据），路径最多 32 层，压缩展开比不超过 200:1。无效归档在写入任何条目前被拒绝。
- 显式传入选项时，需设置 `AllowLocalDirectories` 才能使用本地路径。目录没有单一的响应体可供验证，因此配置摘要或验证函数后不再接受本地目录。可信本地目录请使用独立管理器，确保目录已存在，且不含符号链接或重解析点。Windows 下复制本地文件内容时不继承只读属性，以便在安装失败时清理。

`RegistryLoginAsync` 和 `RegistryLogoutAsync` 会规范化注册表主机，通过 `HelmExecutionOptions.RegistryCredentialStore`（默认 `SecureRegistryCredentialStore`）持久化秘密，并原子更新 `HelmExecutionOptions.RegistryConfigPath` 中的无秘密元数据，默认不写入明文密码或 Base64 `auth`。支持的操作系统提供程序、回退 opt-in 和配置边界请见 [HelmSharp.Registry](registry.md)。

成员级信息请看[生成的 Action API](../api/generated/action.md)。
