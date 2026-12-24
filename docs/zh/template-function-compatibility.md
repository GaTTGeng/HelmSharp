# 模板函数兼容性矩阵

这是 HelmSharp 托管渲染器的维护中函数清单。它记录实现状态，不表示任意 Chart 都必然与 Helm 完全一致；golden 测试仍只是已覆盖 Chart 行为的回归证据。

## 基线与方法

本次审计按大小写区分函数名，基线为未注入自定义函数的 **Helm v4.2.2**。审计所用 Linux CLI 的 `helm version` 显示构建版本为 Go 1.26.4。[Helm 模块文件](https://github.com/helm/helm/blob/v4.2.2/go.mod)中的 `go 1.26.0` 是最低版本要求，并非该二进制文件的构建版本。

1. [Sprig v3.3.0](https://github.com/Masterminds/sprig/blob/v3.3.0/functions.go) 提供 209 个名称。[Helm 函数映射](https://github.com/helm/helm/blob/v4.2.2/pkg/engine/funcs.go)删除 `env` 和 `expandenv`，保留 207 个。Helm 注册的 16 项中，`fromJson`、`toJson` 和 `mustToJson` 覆盖 Sprig 同名实现，因此映射共含 **220 个不同的名称**（207 + 13）。
2. [Go 1.26.4 的 `text/template`](https://github.com/golang/go/blob/go1.26.4/src/text/template/funcs.go) 提供 19 个内建函数。Sprig 的 `slice` 优先，因此只新增 18 个，共 **238 个可调用名称**。在仅使用客户端的 `helm template` 测试 Chart 中，把这 238 个名称放在不执行的分支里，均能通过解析；单独引用 `env`、`expandenv` 和 `mustSortAlpha` 均在解析时报错。此检查只验证注册情况，不验证行为。
3. 计入两个有意排除的 Sprig 名称后，上游清单共 **240 项**；再加渲染器专有的 `mustSortAlpha`，下表共 **241 项**。已支持名称与 `HelmTemplateRenderer` 中的 `EvaluateExpression` 和 `ApplySimpleFunction` 逐项核对。

重名函数归入 Sprig 清单，不代表运行时一定使用 Sprig 的实现。[Helm 引擎](https://github.com/helm/helm/blob/v4.2.2/pkg/engine/engine.go)在渲染时绑定 `include`、`tpl` 和 `required`，覆盖 `fail`，仅在非 lint 模式且有客户端时为 `lookup` 接入集群，并在未启用 DNS 时让 `getHostByName` 返回空字符串。SDK 调用方注入的自定义函数不计入清单。

| 状态 | 数量 | 含义 |
| --- | ---: | --- |
| 已支持 | 218 | 托管渲染器会调度该函数。聚焦测试和 golden 测试保护当前表面；逐项 Helm CLI 覆盖由 #214 跟踪。 |
| 未支持 | 21 | 渲染器产生 `Helm template function '<name>' is not supported by the managed renderer.`；`Render()` 会附加模板路径。 |
| 有意排除 | 2 | Helm 从 Sprig 函数映射中删除该 helper；HelmSharp 同样拒绝并提供带路径的诊断。 |

### 与 Helm v3.21.3 的差异

[Helm v3.21.3](https://github.com/helm/helm/blob/v3.21.3/pkg/engine/funcs.go) [使用相同的 Sprig 版本](https://github.com/helm/helm/blob/v3.21.3/go.mod)，移除的也是同两个名称。额外的 18 个 Go 内建函数与旧清单一致。默认函数没有删除或改名。

- **新增两个名称：** `mustToToml` 和 `mustToYaml` 遇到编码错误时中止渲染，不带 `must` 的版本则分别返回错误文本和空字符串。托管渲染器尚不支持这两个新函数。
- **一个实现来源发生变化：** v3 使用 [Sprig 的 `mustToJson`](https://github.com/Masterminds/sprig/blob/v3.3.0/defaults.go)，在字符串之外返回错误。Helm v4 在序列化失败时触发 panic，由 Go 模板引擎捕获。两者都会中止渲染。托管渲染器仍支持该名称，清单只计一次，但这不代表 JSON 转义行为完全一致。与 [v3 引擎](https://github.com/helm/helm/blob/v3.21.3/pkg/engine/engine.go)相比，v4 可用多行调用链展示嵌套执行错误，诊断文本可能不同。
- **补计一个旧名称：** 两个 Helm 版本都保留了 Sprig 已弃用的别名 `trimall`。旧清单漏计该名称，因此把 218 个映射键记成了 217 个。托管渲染器支持 `trimAll`，不支持 `trimall`。跨渲染器的 Chart 请使用 `trimAll`。

## 逐项 CLI 对照

本矩阵 v4 基线下的已支持清单是 [#357 归属检查](https://github.com/GaTTGeng/HelmSharp/issues/357)和 [#363 覆盖核对](https://github.com/GaTTGeng/HelmSharp/issues/363)的依据。`tests/HelmSharp.Tests/TemplateFunctionParity/FunctionParityManifest.cs` 将 217 个已支持的上游名称分别分配给 #358–#362。`mustSortAlpha` 是渲染器专有扩展。**分配归属不等于通过测试**。未支持和有意排除的名称不计入对照范围。

运行 `dotnet test tests/HelmSharp.Tests --filter FullyQualifiedName~TemplateFunctionParity`。即使没有安装 Helm，归属检查也会核对中英文矩阵。安装 Helm 后，首批用例对照 `substr` 的直接调用、管道调用与非法范围错误，并分别校验两个渲染器生成的 `uuidv4` 的版本及变体。测试输出记录实际 CLI 版本和 CI 固定版本。这些用例不代表整个函数组都已验证。

### 文本、正则表达式、路径、URL、JSON、编码与摘要

`TextFunctionCases` 使用 Helm CLI v4.2.2 对照本组全部 76 个函数，每个函数都用相同参数分别执行直接调用和管道调用。加上 228 个边界用例，共 380 个用例，其中 346 个用例的观测值或失败行为一致，包括 71 个因参数、范围、次数、正则模式、URL 或 JSON 输入无效而在两端报错的用例。测试分别检查 `clean` 结果的末级名称和是否为绝对路径，不比较运行环境的工作目录。比较折行文本和格式化 JSON 时，将 CRLF 统一为 LF。

其余 34 个用例**记录差异，不计为行为一致**：

- 32 个用例的返回值不同，涉及管道中的 `cat` 和正则函数参数顺序、`regexFindAll` 和 `regexSplit` 的数量限制、Unicode 截断、JSON 转义和 Base32 填充等。以 `adler32sum "chart"` 为例，Helm 返回十进制字符串 `101646867`，托管渲染器返回十六进制字符串 `060f0213`。
- 2 个用例在 Helm 中返回值，在托管渲染器中抛出异常。字符类未闭合时，`regexMatch` 在 Helm 中返回 false，此处抛出 `RegexParseException`。输入无效 Base64 时，`b64dec` 在 Helm 中返回诊断文本，此处抛出 `FormatException`。

针对 `regexQuoteMeta` 和以下 5 个严格正则函数的 80 个用例覆盖直接调用、管道、捕获组展开、数量限制与无效参数。管道传入的是**最后一个参数**：对 `mustRegexFind` 和 `mustRegexMatch` 是输入文本，对 `mustRegexFindAll` 和 `mustRegexSplit` 是数量上限，对 `mustRegexReplaceAll` 是替换文本。

- `regexQuoteMeta` 转义 [Go 正则](https://github.com/golang/go/blob/go1.26.4/src/regexp/regexp.go)元字符，不转义空格或 `#`。替换文本中的 `$1x` 表示一个捕获组名，`${1}x` 则在第 1 组的结果后追加 `x`。用 `$$` 表示美元符号。已有的 `mustRegexReplaceAllLiteral` 仍按原样插入替换文本。
- 正数限制匹配数或字段数，拆分后的最后一个字段保留剩余文本。负数表示不限。上限为零或查找全部匹配时未命中，结果是 nil 切片（长度为零，JSON 为 `null`）。
- 模式无效会使严格调用失败，`mustRegexMatch` 也不会直接返回 false。[Sprig 的严格函数](https://github.com/Masterminds/sprig/blob/v3.3.0/regex.go)返回错误而非触发 panic。托管渲染器抛出带函数名的 `InvalidOperationException`，匹配采用 .NET 非回溯引擎，不依赖当前区域性，单次匹配超时为两秒。这不是完整的 Go 正则实现，字符类、Unicode 规则、标志和模式语法仍可能存在差异。

`osBase`、`osClean`、`osDir`、`osExt` 和 `osIsAbs` 按运行渲染器的主机系统选择 [Go 风格的路径规则](https://github.com/golang/go/blob/go1.26.4/src/internal/filepathlite/path.go)，与目标集群的系统无关。这些函数只处理字符串，不读取文件，也不解析工作目录。`osClean` 保持相对路径，`osBase` 忽略末尾分隔符，`osDir` 对单独的文件名返回 `.`，`osExt` 保留最后一个点，因此 `.values` 的扩展名为 `.values`。不带 `os` 前缀的函数行为不变。

- Unix 只把 `/` 当作分隔符。对 `charts\blue` 调用 `osBase` 会返回 `charts\blue`，`/charts` 是绝对路径。
- [Windows](https://github.com/golang/go/blob/go1.26.4/src/internal/filepathlite/path_windows.go) 接受两种分隔符，清理路径后使用 `\`。同一示例的末级名称是 `blue`。`C:\charts` 和 `\\demo\charts` 是绝对路径，`C:charts` 和 `/charts` 不是。
- 新增的 60 个 CLI 用例在 Linux 上与 Helm v4.2.2 对照。单元测试分别验证两套字符串规则，未在 Windows 上原生运行 Helm。

### 数值函数、语义版本与 Go 内建函数

`NumericFunctionCases` 使用 Helm CLI v4.2.2 对照 45 个已支持的函数。232 个用例中，206 个用例的观测值或失败行为一致，包括数值转换、直接调用、管道调用以及无参数的 `max`。其余 26 个用例**记录差异，不计为行为一致**：

- 15 个用例的返回值不同。例如，托管渲染器执行 `add 9007199254740992 1` 时会丢失增量，`div 5 2` 返回 2.5 而不是 2，`len "雪"` 返回 1 而不是 UTF-8 字节数 3。用例还覆盖舍入、管道参数顺序、字符串参与的 `and`，以及 `printf` 的精度、混合占位符和诊断文本。
- 11 个用例在 Helm 中报错，托管渲染器则返回值，包括参数个数错误、除数或取模的模数为零、版本或约束无效、比较和索引错误，以及 `printf` 缺少格式字符串。已有格式字符串但缺少对应参数时，Helm 会返回 `%!d(MISSING)` 之类的文本。

`int`、`int64` 和 `add1` 按 64 位有符号整数解析字符串。前导零或 `0o` 表示八进制，`0x` 表示十六进制，`0b` 表示二进制。十进制的十应写成 `"10"`，不要写成 `"010"`。与 Helm CLI v4.2.2 一样，`add1 "010"` 返回 9，`"0xff" | add1` 返回 256。解析前会去掉 `.00` 这类全零小数后缀。首尾含空白、小数部分非零或超出范围的字符串按零处理：`add1 "2.8"` 返回 1，而 `add1 2.8` 返回 3。最大有符号整数加一会回绕到最小值。

`add`、`sub`、`mul`、`div`、`mod`、`max` 和 `min` 先按同一规则转换字符串参数，再执行原有的浮点运算。上文提到的精度、除法和管道参数顺序差异仍然存在。`atoi` 仍按十进制解析，`toDecimal` 仍按八进制解析。

在 Sprig 中，`biggest` 是整数函数 `max` 的别名。它至少需要一个参数，可以直接传入，也可以通过管道传入。管道传入缺失的键时按零处理；不传任何参数则报错。它按 64 位有符号整数比较，大于 2⁵³ 的整数也能保持精度。带小数的数值向零截断。无效或超出范围的整数字符串按零处理，而不加引号的十进制整数字面量超出范围时会报错。

托管渲染器的 `max` 保留原有浮点行为。例如，`biggest 2.9 1` 与 Helm CLI v4.2.2 一样返回 2，而这里的 `max 2.9 1` 返回 2.9。

`seq END` 从 1 开始，`seq START END` 自动选择方向，`seq START STEP END` 按指定步长前进。结果是空格分隔的字符串，恰好到达终点时包含该值。例如，`1 | seq 6 -2` 得到 `6 4 2`。步长为零、方向不符、没有参数或传入至少四个整数时，返回空字符串。参数必须适用于 Go 的 `int`，可先用 `int` 显式转换字符串或其他数值类型。

`toStrings` 将单个标量或映射放入单元素字符串列表，按顺序转换集合，跳过最外层的空值；嵌套列表或映射各转换成一个字符串。传入空值会得到空列表。托管渲染器限制每次 `seq` 最多生成 100,000 项，`toStrings` 最多访问 100,000 个值，嵌套深度上限为 64。超限时渲染失败，不截断结果。

`add1f` 只接受一个参数；`addf` 接受任意数量的参数，无参数时返回零。`subf`、`mulf`、`divf`、`maxf` 和 `minf` 至少需要一个参数。管道值是**最后一个**参数，例如 `1.5 | divf 36 2` 返回 12。结果类型为 `float64`。数字字符串可以包含小数或指数；无效字符串和缺失的键按零处理。除数为零时渲染失败。

四则运算先把参数转换为 `float64`，再逐步进行十进制计算，因此 `addf 0.1 0.2` 返回 0.3。每一步除法都舍入到小数点后 16 位，恰好居中时向远离零的方向舍入，例如 `divf 1 3 2` 返回 0.1666666666666667。`maxf` 和 `minf` 直接比较浮点数。结果按 Go 的默认数字格式显示，例如一百万显示为 `1e+06`。上文所述的 `printf` 限制仍然适用。

`semver` 和 `semverCompare` 的用例覆盖模板中的版本规范化、复合约束和预发布版本，不涉及 Chart 的 `kubeVersion` 校验。

### 集合、默认值、反射与合并

`CollectionFunctionCases` 使用 Helm CLI v4.2.2 对照 60 个已支持的函数。214 个用例中，203 个用例的观测值或失败行为一致，覆盖 nil 和空值、深拷贝后的嵌套写入、`set` 和 `unset` 的原地修改，以及列表类型和索引错误。映射的遍历顺序不固定，因此 Chart 先将 `keys` 和 `values` 的结果排序再比较。

无参数时，`all` 返回 true，`any` 返回 false。两者都先对所有参数求值，再判断是否为空，因此 `any true (fail "stop")` 仍会报错。管道传给 `all` 的缺失键按一个空参数处理。其他空值包括 nil、false、数值零以及长度为零的字符串、列表和映射。后三类只看长度，例如 `all "false" " " (list false)` 返回 true。原有 `empty` 函数的行为不变。

`list 1 2 3 | chunk 2` 得到 `[[1 2] [3]]`。`mustChunk` 的分组方式相同。分组大小应为正整数；零会报错，负数沿用 Sprig v3.3.0 的行为，可能报错、返回空列表或保留单项。传入非列表时，`chunk` 在上游触发 panic，`mustChunk` 返回错误；两者都会使渲染失败。

传入空列表时，`mustFirst` 和 `mustLast` 返回 nil，`mustRest` 和 `mustInitial` 返回 nil 切片（JSON 为 `null`）。去掉唯一元素则得到空列表（JSON 为 `[]`）。`mustSlice LIST [START [END]]` 不包含结束索引，管道值补在最后：`2 | mustSlice (list 1 2 3) 1` 得到 `[2]`。空列表直接返回 nil；非空列表的越界索引会报错。每次调用最多复制 100,000 项，直接显示分组或切片时最多访问 100,000 个值、嵌套深度上限为 64。超限时渲染失败。原有 `slice` 等函数不变。

其余 11 个用例**记录差异，不计为行为一致**。测试分别断言两个渲染器的结果，差异变化或消失时都会报错：

- `empty "false"` 在 Helm 中为 false，在此为 true。`get` 查不到键时，Helm 返回空字符串，此处返回 null。对于字符串，`typeOf` 分别返回 `string` 和 `System.String`。
- `prepend` 和 `mustPrepend` 对列表与元素的参数顺序理解不同。管道传入 `concat` 的列表在 Helm 中排在最后，此处排在最前。
- 在 Helm 中，`merge`、`mustMerge`、`mergeOverwrite` 和 `mustMergeOverwrite` 都会将新增的顶层键写入目标映射。此处只有返回值包含新增的顶层键，但共享的嵌套映射仍可能改变。非空叶子值冲突时，Helm 的两个非覆盖版本保留目标值，此处使用来源值。
- 在 Helm 中，`mustSlice (mustSlice (list 1 2 3) 0 1) 0 3` 可利用底层数组容量重新取到 `[1 2 3]`。托管渲染器只允许在当前切片可见范围内再次切片，因此拒绝此调用。

### 时间与生成值

#362 负责的 25 个名称中，23 个已有 Helm CLI v4.2.2 逐项对照。116 个用例中，90 个的观测值、失败行为或结果结构一致，其余 26 个**记录差异，不计为行为一致**。`bcrypt` 和 `genPrivateKey` 仍待验证。

- 固定日期用例覆盖时区偏移、Unix 纪元前的时间和管道末尾的时区参数。两端的 `now` 分别与测试时钟比较，时间戳必须包含明确的时区偏移或 `Z`，误差不超过两分钟。
- 随机字符串只检查长度和字符类别，不判断概率分布。`randAscii` 这里只要求输出可打印的 ASCII 字符。`randInt` 检查左闭右开区间。`shuffle` 比较每个字符出现的次数，允许顺序不变。UUID 检查版本和变体。
- 13 个用例在两端均成功，但结果不同。例如，`duration "3661"` 在 Helm 中返回 `1h1m1s`，此处返回 `0d 1h 1m 1s`。托管渲染器将 `durationRound` 的输入按秒数转换，不解析 Go 时长字符串。用例还记录 `date` 如何处理 Unix 秒数、`now | unixEpoch` 是否返回数字字符串，以及随机字符串函数忽略管道长度的行为。例如，`4 | randAlpha` 在 Helm 中返回 4 个字符，此处返回 10 个。
- 另外 13 个用例在 Helm 中报错，托管渲染器则返回值，包括带引号的长度、通过管道向 `randInt` 传入空区间，以及向 `now` 和 `uuidv4` 传入多余参数。

## Sprig v3.3.0 清单

### 已支持（192）

`abbrev`, `abbrevboth`, `add`, `addf`, `add1`, `add1f`, `adler32sum`, `ago`, `all`, `any`, `append`, `atoi`, `b32dec`, `b32enc`, `b64dec`, `b64enc`, `base`, `bcrypt`, `biggest`, `camelcase`, `cat`, `ceil`, `chunk`, `clean`, `coalesce`, `compact`, `concat`, `contains`, `date`, `date_in_zone`, `date_modify`, `dateInZone`, `dateModify`, `deepCopy`, `deepEqual`, `default`, `dict`, `dig`, `dir`, `div`, `divf`, `duration`, `durationRound`, `empty`, `ext`, `fail`, `first`, `float64`, `floor`, `fromJson`, `genPrivateKey`, `get`, `has`, `hasKey`, `hasPrefix`, `hasSuffix`, `htmlDate`, `htmlDateInZone`, `indent`, `initial`, `initials`, `int`, `int64`, `isAbs`, `join`, `kebabcase`, `keys`, `kindIs`, `kindOf`, `last`, `list`, `lower`, `max`, `maxf`, `merge`, `mergeOverwrite`, `min`, `minf`, `mod`, `mul`, `mulf`, `must_date_modify`, `mustAppend`, `mustChunk`, `mustCompact`, `mustDateModify`, `mustDeepCopy`, `mustFirst`, `mustFromJson`, `mustHas`, `mustInitial`, `mustLast`, `mustMerge`, `mustMergeOverwrite`, `mustPrepend`, `mustRegexFind`, `mustRegexFindAll`, `mustRegexMatch`, `mustRegexReplaceAll`, `mustRegexReplaceAllLiteral`, `mustRegexSplit`, `mustRest`, `mustReverse`, `mustSlice`, `mustToDate`, `mustToJson`, `mustToPrettyJson`, `mustToRawJson`, `mustUniq`, `mustWithout`, `nindent`, `nospace`, `now`, `omit`, `osBase`, `osClean`, `osDir`, `osExt`, `osIsAbs`, `pick`, `pluck`, `plural`, `prepend`, `quote`, `randAlpha`, `randAlphaNum`, `randAscii`, `randInt`, `randNumeric`, `regexFind`, `regexFindAll`, `regexMatch`, `regexQuoteMeta`, `regexReplaceAll`, `regexReplaceAllLiteral`, `regexSplit`, `repeat`, `replace`, `rest`, `reverse`, `round`, `semver`, `semverCompare`, `seq`, `set`, `sha1sum`, `sha256sum`, `sha512sum`, `shuffle`, `slice`, `snakecase`, `sortAlpha`, `split`, `splitList`, `splitn`, `squote`, `sub`, `subf`, `substr`, `swapcase`, `ternary`, `title`, `toDate`, `toDecimal`, `toJson`, `toPrettyJson`, `toRawJson`, `toString`, `toStrings`, `trim`, `trimAll`, `trimPrefix`, `trimSuffix`, `trunc`, `tuple`, `typeIs`, `typeIsLike`, `typeOf`, `uniq`, `unixEpoch`, `unset`, `until`, `untilStep`, `untitle`, `upper`, `urlJoin`, `urlParse`, `uuidv4`, `values`, `without`, `wrap`, `wrapWith`。

`abbrevboth` 的偏移量和宽度以 UTF-8 字节为单位，省略号也计入宽度。截断多字节字符时，可用 `b64enc` 保留原始字节，或用 `quote` 查看字节转义。直接输出为文本时，无法解码的字节显示为 `%HH`。`splitn` 以 `_0`、`_1` 等为键返回字典。正数限制字段总数，最后一个字段保留未拆分的剩余内容；零返回空字典，负数不限。空分隔符按 Unicode 码点拆分。两个函数的数值参数都要求 `int` 类型。即便先存入变量或字典，`int64` 类型的结果也需先用 `int` 转换。

`mustFromJson` 可解码对象、数组、标量和 `null`。JSON 格式错误时，渲染失败。`mustToPrettyJson` 使用两个空格缩进并转义 HTML 敏感字符；`mustToRawJson` 生成紧凑的 JSON，保留 `<`、`>` 和 `&`。遇到非有限数等无法编码的值时，两者都会中止渲染。

在 `urlParse` 和 `urlJoin` 中，百分号转义表示字节，不要求能解码为有效的 UTF-8。Helm CLI v4.2.2 对照测试覆盖路径、片段、用户信息及允许的主机名，包括 Unicode 与无效字节混合的情况。例如，`http://x/%FF` 重新拼接后仍为 `http://x/%FF`，而 `http://x/%25FF` 中的字面百分号仍保留转义。查询字符串保持原样，用户信息会重新转义；需要解码的部分若转义格式错误，仍会报错。

对解码后的路径、主机或片段使用 `quote`，可得到 Go 风格的 `\xff` 转义；使用 `b64enc` 可将原始字节编码为 Base64。`Render()` 返回 .NET 字符串，直接输出字段时，无效字节显示为 `%HH`，不会输出原始二进制数据。此时文本可能与字面百分号序列相同。请将解析出的字段直接传给 `urlJoin`，不要先转换为文本。序列化为 JSON 或使用 `toYaml` 时，字段仍是字符串，但每个无效字节都会被替换为 `U+FFFD`，URL 字典或列表中的字段也一样。其他字符串变换不保证保留原始字节。

`toDate` 和 `mustToDate` 按 Go 参考时间布局解析日期，例如 `2006-01-02`。解析失败时，前者返回 Go 零值时间（公元 1 年 1 月 1 日 UTC），后者终止渲染。`htmlDate` 使用本地时区；`htmlDateInZone` 的最后一个参数是时区，未知时区回退到 UTC。`ago` 将时间差四舍五入到秒，并保留累计小时数。`DateFunctionCases` 以 Helm CLI v4.2.2 对照固定日期、纳秒、时区偏移、跨日及错误，并用时间范围验证相对时长。时区规则依赖运行环境。布局中的 `MST` 仅识别部分本地时区的现代缩写，例如柏林的 CET/CEST 和纽约的 EST/EDT。即使缩写与当季不符，也按该缩写对应的偏移量确定时刻，再按当时实际生效的本地时区显示。未知缩写保留原名，偏移量为零。没有对应标签的时区在格式化时显示数字偏移量。历史名称和少见布局的处理可能与 Helm 不同。

`dateModify` 和 `date_modify` 的第一个参数是带可选正负号的时长，第二个参数是时间。可组合使用 `h`、`m`、`s`、`ms`、`us`（也写作 `µs` 或 `μs`）和 `ns`，例如 `-1h30m`。无效时长（如 `1d`）会保留原时间，`mustDateModify` 和 `must_date_modify` 则会终止渲染。`date_in_zone` 依次接收 Go 时间布局、时间或 Unix 秒数、时区；未知时区回退到 UTC。Helm CLI v4.2.2 的对照用例验证实际经过的时间：纽约在 2024 年 3 月 10 日从 01:30 EST 起加一小时，结果是 03:30 EDT。

### 未支持（15）

`buildCustomCert`, `decryptAES`, `derivePassword`, `encryptAES`, `genCA`, `genCAWithKey`, `genSelfSignedCert`, `genSelfSignedCertWithKey`, `genSignedCert`, `genSignedCertWithKey`, `getHostByName`, `hello`, `htpasswd`, `randBytes`, `trimall`。

### Helm 有意排除（2）

`env`, `expandenv`。Helm 会从 `sprig.TxtFuncMap()` 删除这两个函数；拒绝它们可避免 Chart 渲染依赖宿主进程的环境变量。`environment-function-exclusion` fixture 验证了 Helm CLI 的拒绝行为和托管渲染器可操作的诊断。

## Go `text/template` 内建函数

以下名称独立于 Helm `FuncMap` 可用。`if`、`range`、`template` 和 `with` 等原生模板 action 属于语法而非函数，因此不在本清单中。

### 已支持（14）

`and`, `eq`, `ge`, `gt`, `index`, `le`, `len`, `lt`, `ne`, `not`, `or`, `print`, `printf`, `println`。

### 未支持（4）

`call`, `html`, `js`, `urlquery`。

## Helm 专用新增函数

### 已支持（11）

`fromJsonArray`, `fromToml`, `fromYaml`, `fromYamlArray`, `include`, `lookup`, `required`, `toToml`, `toYaml`, `toYamlPretty`, `tpl`。

`HelmHelperCases` 用 123 个用例将这 11 个函数与 Helm CLI v4.2.2 对照，覆盖 TOML 转换、YAML 映射与列表、`required` 的正常值、缺失值和空字符串，以及 `tpl` 的发布上下文、结果管道和嵌套错误。`lookup` 仅在客户端渲染，使用空 kubeconfig，Kubernetes 版本固定为 v1.29.0。查询不存在的 ConfigMap 应返回空映射，不涉及真实集群。

`fromToml` 只接受字符串，结果中的键区分大小写。表和数组映射到模板原生集合。带时区的日期保留偏移量；未指定时区时，按 [Helm 使用的固定本地偏移量](https://github.com/BurntSushi/toml/blob/v1.6.0/internal/tz.go) 处理。`toToml` 先按键排序写入普通值，再写入子表和表数组，缩进两个空格，保留结尾换行。数组中有空值时返回错误文本，根值为空时渲染失败。

44 个 TOML 用例中，36 个对照输出或失败信息，6 个检查结构（2 个错误映射、4 个 `now` 产生的不带引号时间戳），另 2 个记录差异：语法错误使用固定提示，不回显输入；对于带九位小数秒的时间戳，Helm 保留全部九位，托管解析器则截断到七位。解析仅接受内存字符串，最多 65,536 个 UTF-16 代码单元，嵌套上限为 32 层。编码最多处理 16,384 个集合成员、输出 262,144 个 UTF-16 代码单元，超限返回错误文本。

Engine 通过 NuGet 单独引用 [Tomlyn 2.11.2](https://www.nuget.org/packages/Tomlyn/2.11.2) 验证和解析 TOML，不内嵌其程序集。Tomlyn 版权所有 © 2019–2026 Alexandre Mutel。再分发其二进制文件须按 [BSD-2-Clause](https://github.com/xoofx/Tomlyn/blob/2.11.2/license.txt) 保留版权、许可条件与免责声明。

两个数组解码函数只接收字符串。传入标量、映射或格式错误的文本时，它们返回只含一条诊断消息的列表，不中止渲染。`fromJsonArray "null"` 的结果长度为零，转回 JSON 时仍为 `null`；`fromYamlArray "null"` 和空 YAML 则返回 `[]`。YAML 只读取第一个文档。不同解析器的详细错误措辞可能有差异。

`toYamlPretty` 将映射键下的列表缩进两个空格，只去掉编码器在末尾添加的一个换行符，保留文本块内部的换行。参数为空值时输出 `null`，编码失败时返回空字符串。参数数量不正确或参数求值出错仍会导致渲染失败。要保留原有的列表排版，请继续使用 `toYaml`。

`toYamlPretty` 将时间戳和非有限数值写为 YAML 标量。现有的 `float64` 转换接受 `"NaN"`、`"+Infinity"` 和 `"-Infinity"`；缩写 `"+Inf"` 和 `"-Inf"` 在编码前就会被转换为零。

与 Helm v4.2.2 一样，`toYamlPretty (dict "<<" "literal")` 输出 `<<: literal`，`toYamlPretty (float64 "1")` 输出 `1`。这只保证上述渲染文本一致，不保证重新解析后保留类型：读取器可能将 `<<` 解释为合并键，将 `1` 解释为整数。其中一项 YAML 对照记录了差异：对于浮点输入 `0.00001` 和 `1000000`，Helm 输出 `1e-05` 和 `1e+06`，HelmSharp 输出 `1E-05` 和 `1000000`。

`include` 保留命名模板渲染结果的首尾空白。裁剪标记只作用于相邻的模板文本，不裁剪动作生成的值。用例逐字对照输出，并检查显式裁剪和模板缺失错误。依赖原有隐式裁剪的 Chart 可将结果显式传给 `trim`。

### 未支持（2）

`mustToToml`, `mustToYaml`。

## HelmSharp 渲染器专有扩展

### 已支持（1）

`mustSortAlpha` 不属于 Helm v4.2.2 或 Sprig v3.3.0；HelmSharp 将其保留为托管模板表面的有文档记录扩展。它计入完整渲染器清单，但不计入上游 Helm 兼容性声明。

## 后续实现分组

21 个未支持名称中，以下任务已明确覆盖 12 个：

| 范围 | 任务 | 名称数 |
| --- | --- | ---: |
| 随机字节、密码、加密与证书 | #352–#356 | 12 |

另有 9 个名称在 #338–#356 中**没有明确的实现任务**。以下为待决定的分组，不扩大现有任务范围：

- 序列化（#212）：`mustToToml` 和 `mustToYaml`。普通转换不包含严格编码函数。
- 字符串（#211）：决定是否兼容已弃用的 `trimall` 拼写。
- 其他 Sprig 函数：`hello` 和 `getHostByName`。后者须区分 Helm 禁用 DNS 时的返回值与实际网络访问。
- Go 内建函数：`call`、`html`、`js` 和 `urlquery`。

已支持函数的逐项 Helm CLI 对照测试由 #214 跟踪。

每个实现 Issue 都必须在 Helm CLI parity 测试中覆盖普通调用、pipeline 和失败语义。任何有意差异都必须更新本矩阵，并保持带模板路径的诊断契约。
