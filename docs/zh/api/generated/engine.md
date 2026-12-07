# HelmSharp.Engine 公共 API 索引

> 自动生成的公共 API 索引。本页由 `docs/scripts/generate-api-reference.ps1`（`tools/HelmSharp.ApiIndex`）基于 Roslyn 语义分析生成。本页是公共 API 索引，并非完整的 API 参考文档；人工整理的使用建议在对应包页面中维护。

此页按命名空间和类型列出公开可调用类型、完整 C# 签名、源码位置以及源码中已编写的 XML 文档。

目标框架：`net8.0`、`net9.0`、`net10.0`

## `ActionNode`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateAst.cs#L123`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L123) |

```csharp
public sealed class ActionNode : TemplateNode
```

A single action expression inside delimiters (&#123;&#123; expr &#125;&#125;). The expression is stored as a raw string for evaluation by the existing engine.

### 属性

```csharp
public string Expression { get; init; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L126`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L126)

The raw expression text (without delimiters or trim markers).

```csharp
public bool LeftTrim { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L129`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L129)

True if the opening delimiter had a trim marker (&#123;&#123;-).

```csharp
public bool RightTrim { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L132`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L132)

True if the closing delimiter had a trim marker (-&#125;&#125;).

## `BlockNode`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateAst.cs#L151`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L151) |

```csharp
public sealed class BlockNode : TemplateNode
```

A block node like if, with, or range. Contains the condition expression, true body, optional else-if chain, and optional else body.

### 属性

```csharp
public List<ElseIfBranch> ElseIfChain { get; init; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L178`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L178)

Chain of else if conditions with their bodies. Each entry represents one else if condition + body segment.

```csharp
public bool EndRightTrim { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L166`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L166)

True if the closing delimiter of the matching end action had a trim marker.

```csharp
public string Expression { get; init; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L157`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L157)

The raw expression text that follows the keyword.

```csharp
public TemplateNode FalseBody { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L172`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L172)

The false branch body (for else or empty).

```csharp
public string Keyword { get; init; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L154`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L154)

The block keyword: "if", "with", or "range".

```csharp
public bool LeftTrim { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L160`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L160)

True if the opening delimiter had a trim marker.

```csharp
public bool RightTrim { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L163`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L163)

True if the closing delimiter had a trim marker.

```csharp
public TemplateNode TrueBody { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L169`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L169)

The true branch body.

## `CommentNode`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateAst.cs#L136`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L136) |

```csharp
public sealed class CommentNode : TemplateNode
```

A comment action (&#123;&#123;/* ... */&#125;&#125;). Produces no output.

### 属性

```csharp
public string Content { get; init; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L138`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L138)

```csharp
public bool LeftTrim { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L141`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L141)

True if the opening delimiter had a trim marker.

```csharp
public bool RightTrim { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L144`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L144)

True if the closing delimiter had a trim marker.

## `DefineNode`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateAst.cs#L198`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L198) |

```csharp
public sealed class DefineNode : TemplateNode
```

A define "name" ... end block. Extracted during parsing and stored in the global define registry.

### 属性

```csharp
public TemplateNode Body { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L204`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L204)

The body of the define block.

```csharp
public bool LeftTrim { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L207`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L207)

True if the opening delimiter had a trim marker.

```csharp
public string Name { get; init; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L201`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L201)

The template name (without quotes).

```csharp
public bool RightTrim { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L210`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L210)

True if the closing delimiter of the opening tag had a trim marker.

## `ElseIfBranch`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateAst.cs#L182`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L182) |

```csharp
public sealed class ElseIfBranch
```

A single else if condition with its body.

### 属性

```csharp
public TemplateNode Body { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L188`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L188)

The body nodes for this else-if branch.

```csharp
public string Condition { get; init; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L185`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L185)

The raw condition expression text.

```csharp
public bool TrimMarker { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L191`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L191)

True if the else-if delimiter had a trim marker.

## `HelmTemplateRenderer`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/HelmTemplateRenderer.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/HelmTemplateRenderer.cs#L13) |

```csharp
public sealed class HelmTemplateRenderer
```

Renders Helm chart templates to manifests with Helm CLI-compatible output. Implements HelmSharp.Engine.IEvaluationContext so extracted function helpers can evaluate tokens without holding a renderer reference.

### 构造函数

```csharp
public HelmTemplateRenderer(HelmChart chart, string releaseName, string releaseNamespace, Dictionary<string, object?> values)
```

源文件：[`src/HelmSharp.Engine/HelmTemplateRenderer.cs#L80`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/HelmTemplateRenderer.cs#L80)

Creates a renderer for a fresh install (revision 1, no kubeVersion/apiVersions overrides). Values are copied and merged with chart defaults by HelmSharp.Chart.HelmValues.PrepareForRender(HelmSharp.Chart.HelmChart,System.Collections.Generic.Dictionary{System.String,System.Object},HelmSharp.Chart.HelmDependencyNode@).

```csharp
public HelmTemplateRenderer(HelmChart chart, string releaseName, string releaseNamespace, Dictionary<string, object?> values, string? kubeVersion, IEnumerable<string>? apiVersions, bool isUpgrade, int revision = 1)
```

源文件：[`src/HelmSharp.Engine/HelmTemplateRenderer.cs#L101`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/HelmTemplateRenderer.cs#L101)

Creates a renderer with full Helm-environment controls.

**参数：**

- `chart`：Chart to render, including loaded dependencies.
- `releaseName`：Exposed as .Release.Name.
- `releaseNamespace`：Exposed as .Release.Namespace.
- `values`：User-supplied values; merged over chart defaults.
- `kubeVersion`：Optional Kubernetes version for .Capabilities.KubeVersion and API-version filtering. Null uses a built-in default set.
- `apiVersions`：Extra API versions merged over the defaults.
- `isUpgrade`：When true, sets .Release.IsUpgrade and clears IsInstall.
- `revision`：Exposed as .Release.Revision.

### 方法

```csharp
public string Render()
```

源文件：[`src/HelmSharp.Engine/HelmTemplateRenderer.cs#L148`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/HelmTemplateRenderer.cs#L148)

Renders all non-helper templates in the chart.

**备注：**Exceptions of type HelmSharp.Engine.UnsupportedTemplateFeatureException (missing template function, parser limitations) and HelmSharp.Engine.TemplateParseException (malformed template syntax) are accumulated per-template rather than failing immediately. This allows the engine to render as many templates as possible before throwing. Other exceptions (e.g. fail calls, arity errors) propagate immediately.

**异常：**

- `System.InvalidOperationException`：Thrown when one or more templates fail with HelmSharp.Engine.UnsupportedTemplateFeatureException or HelmSharp.Engine.TemplateParseException. The message lists each failing template and its exception type.

```csharp
public string RenderNotes()
```

源文件：[`src/HelmSharp.Engine/HelmTemplateRenderer.cs#L619`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/HelmTemplateRenderer.cs#L619)

Renders the chart's NOTES.txt (the post-install user message) and returns it trimmed. Returns empty string when the chart has no NOTES.txt. NOTES.txt is excluded from HelmSharp.Engine.HelmTemplateRenderer.Render output.

## `TemplateDocumentNode`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateAst.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L27) |

```csharp
public sealed class TemplateDocumentNode : TemplateNode
```

The root of a parsed template. Contains a flat list of top-level nodes (text, actions, blocks, defines, comments).

### 属性

```csharp
public List<TemplateNode> Children { get; init; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L30`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L30)

Top-level nodes of this document in source order (text, actions, blocks, defines, comments).

### 方法

```csharp
public string SerializeToText()
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L36)

Serializes this document back to raw template text (best-effort). Used for extracting define bodies for the template registry.

## `TemplateNode`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateAst.cs#L8`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L8) |

```csharp
public abstract class TemplateNode
```

Base class for all AST nodes in a parsed Helm/Go template.

### 属性

```csharp
public int EndLine { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L20)

Ending line number (1-based).

```csharp
public int EndOffset { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L14)

Byte offset where this node ends in the original template.

```csharp
public int StartLine { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L17)

Starting line number (1-based).

```csharp
public int StartOffset { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L11)

Byte offset where this node starts in the original template.

## `TemplateParseException`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateParseException.cs#L8`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParseException.cs#L8) |

```csharp
public sealed class TemplateParseException : Exception
```

Thrown when a template cannot be parsed because of malformed input: unclosed action delimiters, missing end keywords, or other structural errors that prevent a complete AST from being built.

### 构造函数

```csharp
public TemplateParseException(string message, int line, int column, int offset)
```

源文件：[`src/HelmSharp.Engine/TemplateParseException.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParseException.cs#L27)

Creates a parse error with a source location. The location is appended to message so the exception message alone is actionable.

**参数：**

- `message`：Description of the structural error.
- `line`：1-based line where the error was detected.
- `column`：1-based column where the error was detected.
- `offset`：Character offset into the template text where the error was detected.

### 属性

```csharp
public int Column { get; }
```

源文件：[`src/HelmSharp.Engine/TemplateParseException.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParseException.cs#L14)

The 1-based column number where the error was detected.

```csharp
public int Line { get; }
```

源文件：[`src/HelmSharp.Engine/TemplateParseException.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParseException.cs#L11)

The 1-based line number where the error was detected.

```csharp
public int Offset { get; }
```

源文件：[`src/HelmSharp.Engine/TemplateParseException.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParseException.cs#L17)

The byte offset into the template string where the error was detected.

## `TemplateParser`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateParser.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParser.cs#L28) |

```csharp
public sealed class TemplateParser
```

Parses a flat token stream from HelmSharp.Engine.TemplateTokenizer into a nested AST. Uses recursive descent — block bodies are parsed by directly consuming tokens.

### 构造函数

```csharp
public TemplateParser(IEnumerable<Token> tokens)
```

源文件：[`src/HelmSharp.Engine/TemplateParser.cs#L41`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParser.cs#L41)

Creates a parser over a pre-tokenized template stream.

### 属性

```csharp
public IReadOnlyDictionary<string, DefineNode> Defines { get; }
```

源文件：[`src/HelmSharp.Engine/TemplateParser.cs#L52`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParser.cs#L52)

Named templates (define "name" blocks) collected during parsing. Keys are template names without quotes; defines are registered globally regardless of nesting, matching Go's template-set semantics.

### 方法

```csharp
public TemplateDocumentNode Parse()
```

源文件：[`src/HelmSharp.Engine/TemplateParser.cs#L59`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParser.cs#L59)

Parses the full token stream into a document AST. Stray end/else at top level are tolerated as stop markers rather than errors, mirroring the lenient handling used by the renderer.

## `TemplateTokenizer`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateTokenizer.cs#L75`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L75) |

```csharp
public sealed class TemplateTokenizer
```

Converts raw Helm/Go template text into a flat stream of structural tokens: Text, LeftDelim, ActionContent, RightDelim, EndOfFile.

**备注：**Expression content inside delimiters is emitted as a single HelmSharp.Engine.TokenKind.ActionContent token — the existing evaluation engine handles expression parsing. Only structural constructs (block keywords, define, else, end) are inspected by the parser.

### 构造函数

```csharp
public TemplateTokenizer(string input)
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L83`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L83)

Creates a tokenizer over the raw template text.

### 方法

```csharp
public IEnumerable<Token> TokenizeFlat()
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L94`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L94)

Yields all tokens as a flat stream (Text, LeftDelim, ActionContent, RightDelim, ..., EndOfFile).

## `TextNode`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateAst.cs#L114`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L114) |

```csharp
public sealed class TextNode : TemplateNode
```

Raw text content between template actions.

### 属性

```csharp
public string Content { get; init; }
```

源文件：[`src/HelmSharp.Engine/TemplateAst.cs#L116`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L116)

## `Token`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/TemplateTokenizer.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L32) |

```csharp
public sealed class Token
```

A single token produced by HelmSharp.Engine.TemplateTokenizer.

### 属性

```csharp
public int Column { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L47)

Starting column number (1-based).

```csharp
public TokenKind Kind { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L35`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L35)

Structural role of this token in the template.

```csharp
public bool LeftTrim { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L53)

True when the surrounding left delimiter included a trim marker (&#123;&#123;-). Only meaningful on LeftDelim tokens.

```csharp
public int Line { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L44)

Starting line number (1-based).

```csharp
public int Offset { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L41`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L41)

Byte offset where this token starts in the original template.

```csharp
public bool RightTrim { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L59`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L59)

True when the surrounding right delimiter included a trim marker (-&#125;&#125;). Only meaningful on RightDelim tokens.

```csharp
public string Value { get; set; }
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L38)

Raw text value of this token.

### 方法

```csharp
public override string ToString()
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L62`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L62)

Debug-friendly token description with its source location.

## `TokenKind`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `enum` |
| 源文件 | [`src/HelmSharp.Engine/TemplateTokenizer.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L11) |

```csharp
public enum TokenKind
```

Token types produced by the template tokenizer. Kept minimal — only structural tokens. Expression content is carried as raw text.

### 枚举成员

```csharp
ActionContent = 2
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L20)

Raw content between delimiters. The expression is stored as-is.

```csharp
EndOfFile = 4
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L26)

End of template input.

```csharp
LeftDelim = 1
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L17)

Opening action delimiter (&#123;&#123; or &#123;&#123;-).

```csharp
RightDelim = 3
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L23`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L23)

Closing action delimiter (&#125;&#125; or -&#125;&#125;).

```csharp
Text = 0
```

源文件：[`src/HelmSharp.Engine/TemplateTokenizer.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L14)

Raw text between actions.

## `UnsupportedTemplateFeatureException`

| 字段 | 值 |
| --- | --- |
| 命名空间 | `HelmSharp.Engine` |
| 类型类别 | `class` |
| 源文件 | [`src/HelmSharp.Engine/UnsupportedTemplateFeatureException.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/UnsupportedTemplateFeatureException.cs#L10) |

```csharp
public sealed class UnsupportedTemplateFeatureException : Exception
```

The managed renderer encountered a Helm template feature that it does not implement.

**备注：**This is a rendering diagnostic, rather than a platform-capability exception. It is collected with the template path by HelmSharp.Engine.HelmTemplateRenderer.Render.

### 构造函数

```csharp
public UnsupportedTemplateFeatureException(string message)
```

源文件：[`src/HelmSharp.Engine/UnsupportedTemplateFeatureException.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/UnsupportedTemplateFeatureException.cs#L14)

Creates the exception describing the unimplemented feature.

**参数：**

- `message`：Which feature was unsupported and the construct that triggered it.
