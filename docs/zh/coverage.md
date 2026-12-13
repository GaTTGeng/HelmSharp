# 产品代码测试覆盖率

[English](../coverage.md)

## 复现测量

使用解决方案支持的 SDK、可从 `PATH` 调用的 Helm **v4.2.2** 及 Python 3.10 或更高版本。在全新检出的仓库根目录运行以下命令。还原依赖后，脚本使用项目已有的 Coverlet 收集器，无需全局工具或集群。

```sh
dotnet restore HelmSharp.sln
python3 -B scripts/collect_coverage.py
```

不要同时运行占用同一工作目录或端口的其他测试。命令以 Release 配置构建并测试一次 `HelmSharp.Tests`，仅测 `net10.0`，使同一份代码不会因三个目标框架而重复计数。MSBuild、VSTest 和 xUnit 均串行执行。计入 Helm CLI 对照测试，不运行需显式启用的 Kind 类别。本次测量不能取代常规跨框架测试、API 索引测试或 [Kind 生命周期测试](./testing-kind-lifecycle.md)。

命令成功后，查看 `artifacts/coverage/summary.md`，或用 Cobertura 阅读器打开 `artifacts/coverage/coverage.cobertura.xml`。源码路径相对于仓库根目录。按类检查 `hits="0"` 的行和未完全覆盖的 `condition-coverage`，即可定位遗漏的路径。报告仅含这两个文件，不要附带测试输出目录或日志。命令失败时不要沿用之前的结果。可用 `python3 -B scripts/test_collect_coverage.py` 运行小型样例，验证报告逻辑。

## 拉取请求的覆盖率报告

拉取请求的常规 CI 作业完成原有测试和打包后，先运行报告样例测试，再执行 `python3 -B scripts/collect_coverage.py --ci`。这次独立的串行测量复用 Release 构建，仅统计 `HelmSharp.Tests` 的 `net10.0` 结果，不合并不同目标框架的计数。本地复现请用上面的命令；`--ci` 要求预先构建，且报告目录尚不存在。

在三天内进入 **Actions → CI → 对应拉取请求的运行记录 → Artifacts → product-coverage** 下载报告。压缩包仅含 `coverage.cobertura.xml` 和 `summary.md`。脚本在上传前检查源码路径和 Cobertura 字段，不附带 Coverlet JSON、测试日志或测试样例文件。采集失败时，请检查覆盖率步骤中是否有测试失败、报告文件缺失、元数据异常或总数不一致。

## 拉取请求的覆盖率门槛

上传完成后，**Check product coverage floors** 步骤先运行离线样例，再检查同一对报告。未达标时仍可下载报告排查。请在生成报告的代码版本下复现：

```sh
python3 -B scripts/test_check_coverage.py
python3 -B scripts/check_coverage.py
```

检查器默认读取 `artifacts/coverage`。若使用下载的报告，可在第二条命令末尾指定仅含两个解压文件的目录。检查器不会运行项目测试或下载数据。

| 范围 | [PR #486 的 CI](https://github.com/GaTTGeng/HelmSharp/actions/runs/49168408324) 行覆盖 | CI 分支覆盖 | 最低行覆盖率 | 最低分支覆盖率 |
| --- | ---: | ---: | ---: | ---: |
| 全部产品 | 16211/18626 (87.03%) | 10906/14070 (77.51%) | 60% | 45% |
| HelmSharp.Engine | 3345/3697 (90.47%) | 3326/4146 (80.22%) | 85% | 75% |
| HelmSharp.Kube | 2052/2684 (76.45%) | 2050/2823 (72.61%) | 72% | 68% |
| HelmSharp.Release | 524/544 (96.32%) | 143/221 (64.70%) | 92% | 60% |

整体门槛采用 [#229](https://github.com/GaTTGeng/HelmSharp/issues/229) 的初始目标。各核心项目分别取本次 CI 与下方早期基线中较低的实测值，再留出约 3–5 个百分点，兼顾小项目可执行路径数量的波动。多次实测确认覆盖率持续提升后，通过独立评审提高门槛。不要通过降低门槛或排除产品代码使检查通过。

- **退出码 1：** 至少一项未达标或缺少可测点。检查器直接比较整数计数，不依赖舍入后的百分比；整体先加总各项目计数再计算比例，核心项目另行独立检查。按错误信息定位项目和指标，对照代码变更与报告中未覆盖的行、分支路径，补充测试后重新采集。
- **退出码 2：** 报告缺失、重复、格式错误或数据不一致。核对代码版本及报告目录，重新采集同一批次的两个文件。不要混用不同批次的结果或手工修改百分比。

## 实测基线

测量版本为 [8b35aeb](https://github.com/GaTTGeng/HelmSharp/commit/8b35aebfa7056b59e87ce27e6c94c3772e22c533)，环境为 Linux x64、.NET SDK 10.0.405、运行时 10.0.16、Coverlet 收集器 10.1.1。串行执行通过 2196 项测试。

| 产品程序集 | 行覆盖 | 分支覆盖 |
| --- | ---: | ---: |
| **全部产品** | 15031/17470 (86.03%) | 9914/12999 (76.26%) |
| HelmSharp.Action | 5180/5851 (88.53%) | 2511/3246 (77.35%) |
| HelmSharp.Chart | 1085/1224 (88.64%) | 667/808 (82.54%) |
| **HelmSharp.Engine** | 2908/3243 (89.67%) | 2735/3505 (78.03%) |
| **HelmSharp.Kube** | 2052/2684 (76.45%) | 2072/2855 (72.57%) |
| HelmSharp.PostRenderer | 0/0 (n/a) | 0/0 (n/a) |
| HelmSharp.Registry | 1914/2355 (81.27%) | 1130/1483 (76.19%) |
| **HelmSharp.Release** | 524/544 (96.32%) | 143/221 (64.70%) |
| HelmSharp.Repo | 1368/1569 (87.18%) | 656/881 (74.46%) |
| HelmSharp.Storage | 0/0 (n/a) | 0/0 (n/a) |

重复运行时，缓存命中情况可能不同。对 `59546da` 的两次串行测量中，只有 `HelmSharp.Repo` 解压缓存命中路径的覆盖结果不同，相差一行和一个分支结果。遇到微小变化，应先核对计数并复测，再判断有无回归。

统计范围为 `src/` 下的运行时项目。测试程序集、API 索引工具、外部依赖以及生成文件（`obj/`、`*.g.cs`、`*.g.i.cs`）不属于产品代码。统计保留了异步方法与自动属性。`HelmSharp.PostRenderer` 和 `HelmSharp.Storage` 仅包含接口，没有可执行行，故显示 `n/a`，不视为已完全覆盖。

各项均显示已覆盖数与有效总数。首行先加总计数再计算比例，不取各项目百分比的平均值。直接加总 XML 的行节点会漏掉未匹配序列点的分支。脚本从同一次运行的 Coverlet 临时 JSON 中统计方法行和可达分支，与 Cobertura 根节点的四个总数核对，并按收集器规则截断百分比至小数点后两位。随后删除临时 JSON。缺少报告、报告重复、程序集异常或计数不一致时，命令会失败。
