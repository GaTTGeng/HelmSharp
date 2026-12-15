# 公共 API 索引

选定工作流后，可通过索引查找类型和成员。Roslyn 对本分支中各项目的 `net10.0` 目标进行语义分析，生成页列出命名空间、类型种类、完整 C# 签名、源码链接及已有的 XML 注释。索引并非完整的 API 参考文档：源码未提供注释时，索引不会补写说明。

索引由当前源码分支生成，可能与已发布的 NuGet 包不同。应用需要固定版本时，请以该包版本的更新日志和源码为准。逐包分类、扩展接口和各版依据见 [2.x API 稳定性清单](stability.md)。

## 先看包指南

| 包 | 人工指南 | 生成索引 |
| --- | --- | --- |
| `HelmSharp.Action` | [包指南](../packages/action.md) | [API](generated/action.md) |
| `HelmSharp.Chart` | [包指南](../packages/chart.md) | [API](generated/chart.md) |
| `HelmSharp.Engine` | [包指南](../packages/engine.md) | [API](generated/engine.md) |
| `HelmSharp.Kube` | [包指南](../packages/kube.md) | [API](generated/kube.md) |
| `HelmSharp.Release` | [包指南](../packages/release.md) | [API](generated/release.md) |
| `HelmSharp.Repo` | [包指南](../packages/repo.md) | [API](generated/repo.md) |
| `HelmSharp.Registry` | [包指南](../packages/registry.md) | [API](generated/registry.md) |
| `HelmSharp.Storage` | [包指南](../packages/storage.md) | [API](generated/storage.md) |
| `HelmSharp.PostRenderer` | [包指南](../packages/post-renderer.md) | [API](generated/postrenderer.md) |

## 建议的阅读顺序

1. 先通过[包和 API 选择](../api-overview.md)确认这一层抽象适合放入应用。
2. 对照签名和目标框架选择适合的成员，通过源码链接查看实现细节。
3. 成员会变更集群状态、values 优先级或兼容性行为时，回到对应指南或示例阅读。

## 模板函数 API

渲染 Chart 时，先在 [Engine 索引](generated/engine.md) 中查看 `HelmTemplateRenderer`。实现 Helm 和 Sprig 模板函数的内部辅助类型不是公共调用入口。

## 公开 API 变更后重新生成

安装 .NET 10 SDK 后，在仓库根目录还原解决方案。只读校验需要 Python 3，重新生成页面需要 PowerShell 7。

```powershell
dotnet restore HelmSharp.sln
dotnet test tests/HelmSharp.ApiIndex.Tests --configuration Release --no-restore
python3 scripts/check_api_index.py
```

校验脚本以 Release 配置运行 `tools/HelmSharp.ApiIndex`，将输出写入临时目录，再逐字节核对两种语言的 Markdown 文件，包括源码行号。退出码 0 表示双语页面一致，1 表示页面有改动、缺失或已过时，2 表示校验未能完成。这是本地校验，不是 CI 必过步骤。

即使只移动声明的位置，也可能导致源码链接过时。请用以下命令更新双语索引：

```powershell
pwsh docs/scripts/generate-api-reference.ps1
python3 scripts/check_api_index.py
git status --short -- docs/api/generated docs/zh/api/generated
```

核对并提交两种语言的变更，包括新增和删除的页面。全量生成会移除过时的 Markdown 文件。开发中可用 `-Project HelmSharp.Action` 只更新一个包，但不能代替最终的全量校验。
