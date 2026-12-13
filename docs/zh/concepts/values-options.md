# Values 配置契约

**本文是[设计说明（#303）](https://github.com/GaTTGeng/HelmSharp/issues/303)，配置对象重载尚未发布。** 现在请使用[现有 Values API](../guide/values.md)。

## 设计决策

只增加一个可变的 `HelmSharp.Chart.HelmValuesOptions` 类，不另设构建器。属性名称和类型沿用 `HelmTemplateRequest` 与 `HelmUpgradeInstallRequest`，便于直接复用输入，避免把文件内容当路径或丢失字符串类型。拟为 `HelmValues` 增加以下重载：

```csharp
public static Task<Dictionary<string, object?>> BuildAsync(
    HelmChart chart, HelmValuesOptions options, CancellationToken cancellationToken = default);
```

Chart 与配置对象必填；空配置表示使用 Chart 默认值。两个八参数重载都保留参数名、空值处理方式，不增加弃用警告。新重载的参数个数不同，不会与 1.x 沿用至今的单文件、多文件调用产生歧义。发布前依照[当前 2.x 兼容性政策](../../versioning.md)验证源码和二进制兼容性。调用方无需迁移。

## 输入来源和优先级（从低到高）

所有属性均可公开读写，默认值为 null，表示未提供该来源。下表指定适配层如何向既有合并流程传参，不另行实现合并算法。

| 属性 | 既有输入 | 语义 |
| --- | --- | --- |
| 无 | `chart` | 使用 Chart 和已启用依赖的默认值；移除默认映射中的 null 项，保留用户明确设置的 null。 |
| `ValuesFile`（`string?`）、`ValuesFiles`（`List<string>?`） | `valuesFiles` | YAML 文件路径。先读取单文件，再按列表顺序读取。与请求对象一致，列表中与单文件路径完全相同的项跳过，其余不去重、不排序、不解析成绝对路径。 |
| `ValuesContent`（`string?`） | `valuesContent` | 所有文件之后应用的内联 YAML 映射。 |
| `SetFileValues` | `setFileValues` | 原样保留文件**内容**，包括空白字符；不将值当作路径读取。 |
| `SetStringValues` | `setStringValues` | 原样保留字符串，包括前导零。 |
| `SetValues` | `setValues` | 按 YAML 转换布尔值、数字、null 和集合等。带引号的标量及空字符串仍为字符串；解析失败时保留原文。 |
| `SetJsonValues` | `setJsonValues` | 解析 JSON 值，包括数组和 null。当前 JSON 数字一律转为 `double`，即使是整数；`SetValues` 中的普通整数则转为 `long`。格式错误或重复对象属性名导致转换失败时保留原文。 |

四个 `Set*` 属性的类型都是 `Dictionary<string, string>?`。调用方的比较器及此前的赋值决定传入哪些键值对。按枚举顺序写入：后写入的标量 `app` 会替换先前的 `app.port`；反过来，最后写入子项则会创建映射。映射递归合并，后写入的标量或列表整体替换旧值。不展开键名，不重排覆盖项，不执行模板文本。渲染器通过 `.Values` 暴露结果，只有显式调用 `tpl` 才求值其中的模板文本。

## 生命周期、校验与错误

- 配置对象归调用方所有。每次调用时复制路径、键和值，保留顺序与比较器，不修改或缓存原集合。可在不同构建间复用，复制期间不支持并发修改。每次构建返回独立的可变结果。
- 忽略空白文件路径和空白内联 YAML。构建时依次读取文件，不在属性赋值或预检阶段读取。每次读取都传递取消令牌。已取消的令牌会取消读取；纯内存构建不主动检查令牌。现有枚举重载仍是逐项读取，读完一个路径才请求下一个，重复路径也不例外。
- 文件和 YAML 错误仍在原阶段发生：缺失文件在读取时报错；同一 YAML 映射出现重复键时解析失败；非映射文档不产生键。不能静默忽略错误，也不能把读取取消视为输入无效。
- 仅新重载拒绝 null Chart、null 配置对象、null 覆盖值和无效覆盖键。键由点分隔的非空白名称组成，每段最多带一个非负、可用 `Int32` 表示的十进制列表下标，如 `servers[0].port`。拒绝空段、未配对括号和多余的下标字符，不做部分匹配。名称按原文保留，允许空字符串作为覆盖值。
- 配置无效时报参数错误，指出属性及相应的键或文件序号，不输出值。区分 I/O、YAML 与取消错误；诊断、日志和字符串表示不得回显输入内容或解析器摘录。旧重载的诊断保持不变。

`HelmValuesContractTests` 覆盖原重载的合并、读取、取消与渲染边界。[实现适配层（#304）](https://github.com/GaTTGeng/HelmSharp/issues/304)时应复用这些用例。
