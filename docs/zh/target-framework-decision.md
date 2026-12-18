# 目标框架决策记录

## 尚未发布的源码变更

本分支的九个库、示例、测试和 Kind 作业只面向 `net10.0`。已发布的 2.2.0 仍提供 .NET 8、9、10 三套程序集。需要旧目标的应用请参阅[安装和迁移说明](guide/installation.md)。

移除 .NET 8 和 9 属于破坏性变更，不能作为 2.x 更新发布。按 [.NET 8 和 .NET 9 目标框架退出政策](../versioning.md#net-8-and-net-9-target-retirement)，至少要有一个保留这两个目标框架并显著说明迁移办法的稳定次版本。只有紧接主版本之前的稳定版实际发布满 14 个自然日，且该稳定版没有已知且未解决的发布阻断性回归问题，才可发布移除旧框架的主版本。从上一个稳定版的实际发布日期起算，而不是从公告日算；若其后发布了新的稳定补丁版，则从该补丁版的实际发布日期起算。本分支不启动该期限，也不确定发布日期。这一规则取代下文原始研究提案中对本次框架迁移的建议，不改变稳定 API 的移除政策。

## 原始研究提案

**历史记录 · 2026-12-13 · [M7 研究 #395](https://github.com/GaTTGeng/HelmSharp/issues/395)**

建议维持 [2.x 现有目标框架](guide/installation.md)，新部署优先选用 .NET 10 LTS。先验证 .NET 11 **应用能否消费现有包**，再决定是否要单独为它编译一套程序集：现有包已经能在 .NET 11 上渲染示例 Chart。旧平台移植则需要明确的宿主需求和可维护的依赖方案。本记录不改变支持范围，不宣布弃用，也不决定发布计划。

据 [Microsoft 支持周期表](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)，.NET 8 和 9 都已于 2026-11-10 结束维护；.NET 10 LTS 与 11 STS 均维护至 2028-11-14。保留 NuGet 包内的程序集不等于延长运行时的安全维护。

## 对使用者的影响

下列场景根据[仓库示例](https://github.com/GaTTGeng/HelmSharp/tree/3b91221ce8653cff64af71b8968c64d0218b3327/examples)和包之间的依赖关系推导，**不是使用者调查结果**。

| 宿主场景 | 需求和证据 |
| --- | --- |
| 预览服务或构建工具 | 仅用 `Chart` 和 `Engine` 即可离线渲染。另建一个 `net11.0` 控制台项目，只引用版本固定为 `[2.1.0]` 的 `HelmSharp.Action`，复制 `examples/RenderChart/Program.cs`，传入 `examples/sample-chart` 的绝对路径。检查 `obj/project.assets.json`，九个 HelmSharp 包均选中 `lib/net10.0`，渲染结果包含名为 `my-release-sample` 的 Deployment。实测的是兼容性回退，并非专门为 .NET 11 构建的包。 |
| 部署服务或 Kubernetes Operator | `Action` 引入完整依赖。增加受支持的宿主前，还要验证 Kubernetes 资源提交与等待、Release 持久化及来源证明。[当时的 kind 作业](https://github.com/GaTTGeng/HelmSharp/blob/3b91221ce8653cff64af71b8968c64d0218b3327/.github/workflows/kind-lifecycle.yml) 只在 `net8.0` 上执行集群测试，两个示例项目也以 8 为目标。 |
| .NET Framework 桌面插件 | 现有包无法直接加载到宿主进程。需先确定能否使用独立的现代 .NET 工作进程，还是必须在进程内支持纯渲染子集。本次未验证 Windows 运行时。 |

### 备选方案

使用 SDK 11.0.101 中的 `NuGet.Frameworks`，用 `NuGetFramework.ParseFolder` 解析宿主和候选框架，再调用 `FrameworkReducer.GetNearest`。这只模拟 NuGet 选择哪套程序集，不能证明二进制或行为兼容。

| 包内目标框架 | .NET 8 宿主 | .NET 9 宿主 | .NET 11 宿主 | 库构建数 / 主测试集运行次数 |
| --- | --- | --- | --- | --- |
| 8、9、10（2.x） | 8 | 9 | 10 | 27 / 3 |
| 9、10 | 无 | 9 | 10 | 18 / 2 |
| 8、10 | 8 | 8 | 10 | 18 / 2 |
| 仅 10 | 无 | 无 | 10 | 9 / 1 |
| 8、9、10、11 | 8 | 9 | 11 | 36 / 4 |

.NET 10 宿主始终选中 10；`net48` 始终没有匹配项。即便 NuGet 可以回退，**也建议把撤销已公开承诺的目标框架支持视为只能在主版本中实施的变更，而非次版本更新**。这是对 [2.x 兼容性政策](../versioning.md)（[#292](https://github.com/GaTTGeng/HelmSharp/issues/292)）的保守解读，政策未单列目标框架条款。运行时结束维护本身不构成安全例外。若将来决定撤销支持，建议先以醒目的迁移说明覆盖至少一个稳定次版本且不少于六个月，再考虑下一次符合条件的主版本。只有保持现有契约和依赖选择行为兼容，新增框架才适合纳入次版本。

## 依赖和原型验证

在 Linux x64 上，以 SDK 11.0.101 对 [3b91221](https://github.com/GaTTGeng/HelmSharp/tree/3b91221ce8653cff64af71b8968c64d0218b3327) 的临时副本做试验，未修改项目文件中的目标框架。

- [KubernetesClient 21.0.41](https://www.nuget.org/packages/KubernetesClient/21.0.41) 只提供面向 8、9、10 的程序集。Kube、Release 和 Storage 直接引用它，Action 依赖这三个项目。面向 11 的原型选用了该包的 10 版本程序集。
- [YamlDotNet 18.1.0](https://www.nuget.org/packages/YamlDotNet/18.1.0)（Chart、Engine、Registry、Repo）和 [BouncyCastle.Cryptography 2.7.0](https://www.nuget.org/packages/BouncyCastle.Cryptography/2.7.0)（Action）在 11 上分别选用 `net10.0` 和 `net6.0`。两者都提供 `netstandard2.0` 及 Framework 程序集（分别为 `net47` 和 `net461`），但解决不了 Kubernetes 依赖限制。
- 对 `netstandard2.0` 和 `net48` 分别执行 `dotnet restore src/HelmSharp.Action -p:TargetFrameworks=<tfm>`，均因 KubernetesClient 返回 NU1202。单独执行 `dotnet build src/HelmSharp.Chart -p:TargetFrameworks=<tfm> -p:LangVersion=latest` 仍会失败：现有引用缺失 `System.Formats.Tar`（CS0234）、init 访问器所需的 `IsExternalInit`（CS0518）以及可以重写的 Span 和 Memory 流读取方法（CS0115）。仅升级编译器不足以移植 gzip/tar 读取与归档限额保护。评估完整移植工作量时，还需检查生成式正则表达式、异步流和 `Process.WaitForExitAsync`。

~~~bash
# 在 3b91221 的临时副本中使用 SDK 11.0.101
p=tests/HelmSharp.Tests/HelmSharp.Tests.csproj
opts=(-p:TargetFrameworks=net11.0 -m:1 -p:UseSharedCompilation=false)
dotnet restore "$p" "${opts[@]}"
dotnet build "$p" "${opts[@]}" -c Release --no-restore
dotnet test "$p" "${opts[@]}" -c Release --no-build --no-restore \
  --filter 'FullyQualifiedName~HelmChartLoaderTests|FullyQualifiedName~HelmProvenanceTests|FullyQualifiedName~HelmV3ReleaseStorageTests|FullyQualifiedName~TemplateParserTests'
for lib in src/*/*.csproj; do
  dotnet pack "$lib" "${opts[@]}" -c Release --no-build --no-restore -o "$PWD/out"
done
~~~

面向 11 的原型：九个库和主测试项目均编译成功。未安装 Helm CLI 的专项测试中，**294 项通过、8 项跳过**。本地将 .NET 可用的逻辑处理器数设为 2，一次构建耗时 54 秒，测试耗时 213 秒；这两个串行耗时不能直接加到托管 CI 上。这不代表 kind 集群或完整兼容性验证通过，也未在 SDK 11 下验证整个解决方案和 API 索引工具。

## 成本与决策条件

[同一提交的托管 CI](https://github.com/GaTTGeng/HelmSharp/actions/runs/49142698868/job/151171068009) 共用时 246 秒，其中还原 7 秒、构建 31 秒、测试 179 秒、打包 3 秒，其余用于准备环境和上传结果。主测试集每个框架通过 1,502 项、跳过 8 项，8、9、10 分别用时 171、168、174 秒。.NET 10 另有 46 项 API 索引测试通过，用时 86 秒。各组并行运行，因此增减一个框架并不意味着总耗时会相应增减整组测试的用时。

九个 [2.1.0 发布包](https://github.com/GaTTGeng/HelmSharp/releases/tag/2.1.0) 合计 1,804,851 字节。将九个 `.nupkg` 的 `lib/<tfm>/` 路径下 ZIP 条目的 `compress_size` 相加（仅 DLL 和 XML，不含符号包），8 和 9 分别占 **542,192** 和 **542,631** 字节，10 占 **542,592** 字节。按相同口径，增加 11 的原型约需 **542,038** 字节。由于元数据、压缩方式和源代码版本有差异，这不是重新打包后的精确增减量。

作出决定前，需收集实际宿主框架、升级期限及进程内运行约束。若出现只有 11 才能满足的 API 或性能需求，或兼容性回退失败，再对比有无 11 专用程序集时的完整 CI、包还原、API 和 kind 测试结果。待方案获采纳后再建立实施任务；[#395](https://github.com/GaTTGeng/HelmSharp/issues/395) 保持开放。
