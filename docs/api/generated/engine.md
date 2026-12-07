# HelmSharp.Engine Public API index

> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.

This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.

Target frameworks: `net8.0`, `net9.0`, `net10.0`

## `ActionNode`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateAst.cs#L123`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L123) |

```csharp
public sealed class ActionNode : TemplateNode
```

A single action expression inside delimiters (&#123;&#123; expr &#125;&#125;). The expression is stored as a raw string for evaluation by the existing engine.

### Properties

```csharp
public string Expression { get; init; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L126`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L126)

The raw expression text (without delimiters or trim markers).

```csharp
public bool LeftTrim { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L129`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L129)

True if the opening delimiter had a trim marker (&#123;&#123;-).

```csharp
public bool RightTrim { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L132`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L132)

True if the closing delimiter had a trim marker (-&#125;&#125;).

## `BlockNode`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateAst.cs#L151`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L151) |

```csharp
public sealed class BlockNode : TemplateNode
```

A block node like if, with, or range. Contains the condition expression, true body, optional else-if chain, and optional else body.

### Properties

```csharp
public List<ElseIfBranch> ElseIfChain { get; init; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L178`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L178)

Chain of else if conditions with their bodies. Each entry represents one else if condition + body segment.

```csharp
public bool EndRightTrim { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L166`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L166)

True if the closing delimiter of the matching end action had a trim marker.

```csharp
public string Expression { get; init; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L157`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L157)

The raw expression text that follows the keyword.

```csharp
public TemplateNode FalseBody { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L172`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L172)

The false branch body (for else or empty).

```csharp
public string Keyword { get; init; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L154`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L154)

The block keyword: "if", "with", or "range".

```csharp
public bool LeftTrim { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L160`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L160)

True if the opening delimiter had a trim marker.

```csharp
public bool RightTrim { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L163`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L163)

True if the closing delimiter had a trim marker.

```csharp
public TemplateNode TrueBody { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L169`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L169)

The true branch body.

## `CommentNode`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateAst.cs#L136`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L136) |

```csharp
public sealed class CommentNode : TemplateNode
```

A comment action (&#123;&#123;/* ... */&#125;&#125;). Produces no output.

### Properties

```csharp
public string Content { get; init; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L138`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L138)

```csharp
public bool LeftTrim { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L141`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L141)

True if the opening delimiter had a trim marker.

```csharp
public bool RightTrim { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L144`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L144)

True if the closing delimiter had a trim marker.

## `DefineNode`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateAst.cs#L198`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L198) |

```csharp
public sealed class DefineNode : TemplateNode
```

A define "name" ... end block. Extracted during parsing and stored in the global define registry.

### Properties

```csharp
public TemplateNode Body { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L204`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L204)

The body of the define block.

```csharp
public bool LeftTrim { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L207`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L207)

True if the opening delimiter had a trim marker.

```csharp
public string Name { get; init; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L201`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L201)

The template name (without quotes).

```csharp
public bool RightTrim { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L210`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L210)

True if the closing delimiter of the opening tag had a trim marker.

## `ElseIfBranch`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateAst.cs#L182`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L182) |

```csharp
public sealed class ElseIfBranch
```

A single else if condition with its body.

### Properties

```csharp
public TemplateNode Body { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L188`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L188)

The body nodes for this else-if branch.

```csharp
public string Condition { get; init; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L185`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L185)

The raw condition expression text.

```csharp
public bool TrimMarker { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L191`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L191)

True if the else-if delimiter had a trim marker.

## `HelmTemplateRenderer`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/HelmTemplateRenderer.cs#L13`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/HelmTemplateRenderer.cs#L13) |

```csharp
public sealed class HelmTemplateRenderer
```

Renders Helm chart templates to manifests with Helm CLI-compatible output. Implements HelmSharp.Engine.IEvaluationContext so extracted function helpers can evaluate tokens without holding a renderer reference.

### Constructors

```csharp
public HelmTemplateRenderer(HelmChart chart, string releaseName, string releaseNamespace, Dictionary<string, object?> values)
```

Source: [`src/HelmSharp.Engine/HelmTemplateRenderer.cs#L80`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/HelmTemplateRenderer.cs#L80)

Creates a renderer for a fresh install (revision 1, no kubeVersion/apiVersions overrides). Values are copied and merged with chart defaults by HelmSharp.Chart.HelmValues.PrepareForRender(HelmSharp.Chart.HelmChart,System.Collections.Generic.Dictionary{System.String,System.Object},HelmSharp.Chart.HelmDependencyNode@).

```csharp
public HelmTemplateRenderer(HelmChart chart, string releaseName, string releaseNamespace, Dictionary<string, object?> values, string? kubeVersion, IEnumerable<string>? apiVersions, bool isUpgrade, int revision = 1)
```

Source: [`src/HelmSharp.Engine/HelmTemplateRenderer.cs#L101`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/HelmTemplateRenderer.cs#L101)

Creates a renderer with full Helm-environment controls.

**Parameters:**

- `chart`: Chart to render, including loaded dependencies.
- `releaseName`: Exposed as .Release.Name.
- `releaseNamespace`: Exposed as .Release.Namespace.
- `values`: User-supplied values; merged over chart defaults.
- `kubeVersion`: Optional Kubernetes version for .Capabilities.KubeVersion and API-version filtering. Null uses a built-in default set.
- `apiVersions`: Extra API versions merged over the defaults.
- `isUpgrade`: When true, sets .Release.IsUpgrade and clears IsInstall.
- `revision`: Exposed as .Release.Revision.

### Methods

```csharp
public string Render()
```

Source: [`src/HelmSharp.Engine/HelmTemplateRenderer.cs#L148`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/HelmTemplateRenderer.cs#L148)

Renders all non-helper templates in the chart.

**Remarks:** Exceptions of type HelmSharp.Engine.UnsupportedTemplateFeatureException (missing template function, parser limitations) and HelmSharp.Engine.TemplateParseException (malformed template syntax) are accumulated per-template rather than failing immediately. This allows the engine to render as many templates as possible before throwing. Other exceptions (e.g. fail calls, arity errors) propagate immediately.

**Exceptions:**

- `System.InvalidOperationException`: Thrown when one or more templates fail with HelmSharp.Engine.UnsupportedTemplateFeatureException or HelmSharp.Engine.TemplateParseException. The message lists each failing template and its exception type.

```csharp
public string RenderNotes()
```

Source: [`src/HelmSharp.Engine/HelmTemplateRenderer.cs#L619`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/HelmTemplateRenderer.cs#L619)

Renders the chart's NOTES.txt (the post-install user message) and returns it trimmed. Returns empty string when the chart has no NOTES.txt. NOTES.txt is excluded from HelmSharp.Engine.HelmTemplateRenderer.Render output.

## `TemplateDocumentNode`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateAst.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L27) |

```csharp
public sealed class TemplateDocumentNode : TemplateNode
```

The root of a parsed template. Contains a flat list of top-level nodes (text, actions, blocks, defines, comments).

### Properties

```csharp
public List<TemplateNode> Children { get; init; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L30`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L30)

Top-level nodes of this document in source order (text, actions, blocks, defines, comments).

### Methods

```csharp
public string SerializeToText()
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L36`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L36)

Serializes this document back to raw template text (best-effort). Used for extracting define bodies for the template registry.

## `TemplateNode`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateAst.cs#L8`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L8) |

```csharp
public abstract class TemplateNode
```

Base class for all AST nodes in a parsed Helm/Go template.

### Properties

```csharp
public int EndLine { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L20)

Ending line number (1-based).

```csharp
public int EndOffset { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L14)

Byte offset where this node ends in the original template.

```csharp
public int StartLine { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L17)

Starting line number (1-based).

```csharp
public int StartOffset { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L11)

Byte offset where this node starts in the original template.

## `TemplateParseException`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateParseException.cs#L8`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParseException.cs#L8) |

```csharp
public sealed class TemplateParseException : Exception
```

Thrown when a template cannot be parsed because of malformed input: unclosed action delimiters, missing end keywords, or other structural errors that prevent a complete AST from being built.

### Constructors

```csharp
public TemplateParseException(string message, int line, int column, int offset)
```

Source: [`src/HelmSharp.Engine/TemplateParseException.cs#L27`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParseException.cs#L27)

Creates a parse error with a source location. The location is appended to message so the exception message alone is actionable.

**Parameters:**

- `message`: Description of the structural error.
- `line`: 1-based line where the error was detected.
- `column`: 1-based column where the error was detected.
- `offset`: Character offset into the template text where the error was detected.

### Properties

```csharp
public int Column { get; }
```

Source: [`src/HelmSharp.Engine/TemplateParseException.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParseException.cs#L14)

The 1-based column number where the error was detected.

```csharp
public int Line { get; }
```

Source: [`src/HelmSharp.Engine/TemplateParseException.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParseException.cs#L11)

The 1-based line number where the error was detected.

```csharp
public int Offset { get; }
```

Source: [`src/HelmSharp.Engine/TemplateParseException.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParseException.cs#L17)

The byte offset into the template string where the error was detected.

## `TemplateParser`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateParser.cs#L28`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParser.cs#L28) |

```csharp
public sealed class TemplateParser
```

Parses a flat token stream from HelmSharp.Engine.TemplateTokenizer into a nested AST. Uses recursive descent — block bodies are parsed by directly consuming tokens.

### Constructors

```csharp
public TemplateParser(IEnumerable<Token> tokens)
```

Source: [`src/HelmSharp.Engine/TemplateParser.cs#L41`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParser.cs#L41)

Creates a parser over a pre-tokenized template stream.

### Properties

```csharp
public IReadOnlyDictionary<string, DefineNode> Defines { get; }
```

Source: [`src/HelmSharp.Engine/TemplateParser.cs#L52`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParser.cs#L52)

Named templates (define "name" blocks) collected during parsing. Keys are template names without quotes; defines are registered globally regardless of nesting, matching Go's template-set semantics.

### Methods

```csharp
public TemplateDocumentNode Parse()
```

Source: [`src/HelmSharp.Engine/TemplateParser.cs#L59`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateParser.cs#L59)

Parses the full token stream into a document AST. Stray end/else at top level are tolerated as stop markers rather than errors, mirroring the lenient handling used by the renderer.

## `TemplateTokenizer`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateTokenizer.cs#L75`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L75) |

```csharp
public sealed class TemplateTokenizer
```

Converts raw Helm/Go template text into a flat stream of structural tokens: Text, LeftDelim, ActionContent, RightDelim, EndOfFile.

**Remarks:** Expression content inside delimiters is emitted as a single HelmSharp.Engine.TokenKind.ActionContent token — the existing evaluation engine handles expression parsing. Only structural constructs (block keywords, define, else, end) are inspected by the parser.

### Constructors

```csharp
public TemplateTokenizer(string input)
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L83`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L83)

Creates a tokenizer over the raw template text.

### Methods

```csharp
public IEnumerable<Token> TokenizeFlat()
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L94`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L94)

Yields all tokens as a flat stream (Text, LeftDelim, ActionContent, RightDelim, ..., EndOfFile).

## `TextNode`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateAst.cs#L114`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L114) |

```csharp
public sealed class TextNode : TemplateNode
```

Raw text content between template actions.

### Properties

```csharp
public string Content { get; init; }
```

Source: [`src/HelmSharp.Engine/TemplateAst.cs#L116`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateAst.cs#L116)

## `Token`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/TemplateTokenizer.cs#L32`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L32) |

```csharp
public sealed class Token
```

A single token produced by HelmSharp.Engine.TemplateTokenizer.

### Properties

```csharp
public int Column { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L47`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L47)

Starting column number (1-based).

```csharp
public TokenKind Kind { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L35`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L35)

Structural role of this token in the template.

```csharp
public bool LeftTrim { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L53`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L53)

True when the surrounding left delimiter included a trim marker (&#123;&#123;-). Only meaningful on LeftDelim tokens.

```csharp
public int Line { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L44`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L44)

Starting line number (1-based).

```csharp
public int Offset { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L41`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L41)

Byte offset where this token starts in the original template.

```csharp
public bool RightTrim { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L59`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L59)

True when the surrounding right delimiter included a trim marker (-&#125;&#125;). Only meaningful on RightDelim tokens.

```csharp
public string Value { get; set; }
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L38`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L38)

Raw text value of this token.

### Methods

```csharp
public override string ToString()
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L62`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L62)

Debug-friendly token description with its source location.

## `TokenKind`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `enum` |
| Source | [`src/HelmSharp.Engine/TemplateTokenizer.cs#L11`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L11) |

```csharp
public enum TokenKind
```

Token types produced by the template tokenizer. Kept minimal — only structural tokens. Expression content is carried as raw text.

### Enum members

```csharp
ActionContent = 2
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L20`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L20)

Raw content between delimiters. The expression is stored as-is.

```csharp
EndOfFile = 4
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L26`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L26)

End of template input.

```csharp
LeftDelim = 1
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L17`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L17)

Opening action delimiter (&#123;&#123; or &#123;&#123;-).

```csharp
RightDelim = 3
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L23`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L23)

Closing action delimiter (&#125;&#125; or -&#125;&#125;).

```csharp
Text = 0
```

Source: [`src/HelmSharp.Engine/TemplateTokenizer.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/TemplateTokenizer.cs#L14)

Raw text between actions.

## `UnsupportedTemplateFeatureException`

| Field | Value |
| --- | --- |
| Namespace | `HelmSharp.Engine` |
| Kind | `class` |
| Source | [`src/HelmSharp.Engine/UnsupportedTemplateFeatureException.cs#L10`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/UnsupportedTemplateFeatureException.cs#L10) |

```csharp
public sealed class UnsupportedTemplateFeatureException : Exception
```

The managed renderer encountered a Helm template feature that it does not implement.

**Remarks:** This is a rendering diagnostic, rather than a platform-capability exception. It is collected with the template path by HelmSharp.Engine.HelmTemplateRenderer.Render.

### Constructors

```csharp
public UnsupportedTemplateFeatureException(string message)
```

Source: [`src/HelmSharp.Engine/UnsupportedTemplateFeatureException.cs#L14`](https://github.com/GaTTGeng/HelmSharp/blob/master/src/HelmSharp.Engine/UnsupportedTemplateFeatureException.cs#L14)

Creates the exception describing the unimplemented feature.

**Parameters:**

- `message`: Which feature was unsupported and the construct that triggered it.
