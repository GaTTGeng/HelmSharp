# Values 与覆盖项

Values 是应用和 Chart 的交界面。构造一次后，保存产生它的输入；任何必须可复现的预览或部署决策都应使用同一份结果。

## 用两个覆盖项预览 Chart

开发分支已支持 `HelmValuesOptions`。如果使用 2.1.0 等尚未提供该类型的包，请看[原有重载](#原有重载)。两种八参数重载仍然受支持。

在启用隐式 using 的 C# 12 项目中引用 HelmSharp.Chart 和 HelmSharp.Engine，添加以下命名空间，再将下方的方法复制到静态类中：

```csharp
using HelmSharp.Chart;
using HelmSharp.Engine;
```

<<< @/snippets/HelmSharp.DocsSnippets/ValuesExamples.cs#values-preview{csharp}

在仓库根目录运行时，向 `RenderPreviewAsync` 传入 `"examples/sample-chart"`。渲染结果包含 `replicas: 2` 和 `image: nginx:001`。第一个覆盖项转为整数，第二个保留前导零。整个过程不需要集群。只使用默认值时，调用 `await HelmValues.BuildAsync(chart, new HelmValuesOptions())` 即可。

## 优先级

`HelmValues.BuildAsync` 从上到下合并来源；表中靠后的来源会覆盖同一路径上靠前的值。

| 顺序 | 来源 | 常见用途 |
| ---: | --- | --- |
| 1 | Chart 与子 Chart 默认值 | Chart 自带的 `values.yaml`。 |
| 2 | 先 `ValuesFile`，后 `ValuesFiles` | 按列表顺序应用 YAML 文件，跳过与单文件路径完全相同的项。 |
| 3 | `ValuesContent` | 数据库、API 请求或生成配置中的 YAML。 |
| 4 | `SetFileValues` | 将文件内容赋给某个 values 路径。 |
| 5 | `SetStringValues` | 必须保持为字符串的值。 |
| 6 | `SetValues` | 类似 Helm `--set` 的标量覆盖项。 |
| 7 | `SetJsonValues` | 将 JSON 对象或数组赋给某个路径。 |

## 合并文件、内联 YAML 和覆盖项

<<< @/snippets/HelmSharp.DocsSnippets/ValuesExamples.cs#values-layered{csharp}

传入已加载的示例 Chart 和三个本地文件路径。例如，在基础配置中写入 `replicaCount: 2`，在环境配置中写入 `replicaCount: 3`，在横幅文件中写入一行文字。

- 内联 YAML 把副本数改为 `4`，最后由 `SetValues` 改为 `5`。初始化器中的属性书写顺序不决定优先级。
- `SetFileValues` 保存横幅文字及末尾换行符，不保存路径。示例方法先读取横幅，SDK 只负责读取两个 YAML 文件。
- `service.ports` 是对象列表，不是 JSON 文本。格式错误的 JSON 会保留为文本，如果 Chart 要求列表，应先自行校验。这里演示的是合并后的 values 映射，示例 Deployment 本身读取的是 `service.port`。

## 复用与诊断

每次调用在首次读取文件前复制路径和覆盖项。可以在调用间复用配置对象，但复制期间不要修改集合。每次构建都会重新读取文件。取消令牌只作用于文件读取，不会中断纯内存合并。

`servers[].port` 等无效覆盖键会引发参数异常，指出属性和键。文件错误会指出 `ValuesFile` 或从零开始的列表位置（如 `ValuesFiles[0]`），内联 YAML 格式错误会指出 `ValuesContent`。配置对象重载不会在这些错误中回显输入内容和文件路径。示例中自行读取横幅时发生的异常需要单独处理。详见 [Values 配置契约](../concepts/values-options.md)。

## 原有重载

无需迁移。以后切换时保留 Chart 和取消令牌，把其余命名参数移到对应的首字母大写属性中，省略不用的输入。`SetFileValues` 仍需传入文件**内容**。

```csharp
var license = await File.ReadAllTextAsync(licensePath, cancellationToken);

var values = await HelmValues.BuildAsync(
    chart,
    valuesFiles: ["values.base.yaml", "values.production.yaml"],
    valuesContent: """
        global:
          environment: production
        """,
    setValues: new Dictionary<string, string> { ["replicaCount"] = "3" },
    setFileValues: new Dictionary<string, string> { ["license.text"] = license },
    setStringValues: new Dictionary<string, string> { ["image.tag"] = "001" },
    setJsonValues: new Dictionary<string, string>
    {
        ["service.ports"] = """[{"name":"http","port":80}]"""
    },
    cancellationToken: cancellationToken);
```

## 选择合适的覆盖形式

| 输入 | 适用场景 | 不适用场景 |
| --- | --- | --- |
| `SetValues` | `replicaCount=3` 这类简单标量。 | 值的类型或前导零不能丢失。 |
| `SetStringValues` | tag、ID、编号必须保持文本。 | Chart 应收到布尔值或数字。 |
| `SetJsonValues` | 调用方持有列表或对象，并能校验 JSON。 | 人工编辑 YAML 时；此时应使用 values 文件。 |
| `SetFileValues` | 值就是证书、许可等文件的内容。 | 只有文件路径时；先读出内容。 |

## 安全处理输入

用户或租户提交的 values 应被视为不受信任的配置。限制内联 YAML 大小，校验允许覆盖的路径，并将 values 文件名与显式覆盖项随渲染产物一起保存。values 和清单中可能含有机密，不能写入普通应用日志。

如需让条件分支匹配真实集群版本，请看[按目标集群渲染](template-rendering.md)。如需提交到集群，请使用[安装和升级 Release](release-workflows.md)。
