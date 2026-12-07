using System.Text;

namespace HelmSharp.ApiIndex;

/// <summary>
/// Deterministically renders a Roslyn <see cref="ApiProjectInventory"/> into a VitePress-compatible
/// Markdown public API index page.
/// </summary>
public static class ApiIndexMarkdownRenderer
{
    private static readonly ApiMemberKind[] MemberKindOrder =
    [
        ApiMemberKind.EnumMember,
        ApiMemberKind.Constant,
        ApiMemberKind.Field,
        ApiMemberKind.Constructor,
        ApiMemberKind.Property,
        ApiMemberKind.Indexer,
        ApiMemberKind.Event,
        ApiMemberKind.Method,
        ApiMemberKind.Operator,
        ApiMemberKind.ConversionOperator
    ];

    /// <summary>
    /// Computes the stable documentation filename slug for a HelmSharp project name.
    /// </summary>
    public static string GetPackageSlug(string projectName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectName);

        const string prefix = "HelmSharp.";
        var trimmed = projectName.StartsWith(prefix, StringComparison.Ordinal)
            ? projectName[prefix.Length..]
            : projectName;

        return trimmed.ToLowerInvariant();
    }

    /// <summary>
    /// Renders a project's semantic public API inventory to deterministic Markdown with LF line endings.
    /// </summary>
    public static string Render(ApiProjectInventory inventory, ApiIndexRenderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        options ??= new ApiIndexRenderOptions();
        var isZh = options.Language == ApiIndexLanguage.Chinese;
        var baseUrl = string.IsNullOrWhiteSpace(options.SourceBaseUrl)
            ? ApiIndexRenderOptions.DefaultSourceBaseUrl
            : options.SourceBaseUrl.TrimEnd('/');

        var orderedProjectTfms = OrderTargetFrameworks(inventory.TargetFrameworks);
        var orderedTypes = inventory.Types
            .OrderBy(t => t.Namespace, StringComparer.Ordinal)
            .ThenBy(t => t.FullName, StringComparer.Ordinal)
            .ThenBy(t => t.Id, StringComparer.Ordinal)
            .ToArray();

        var nameCounts = orderedTypes
            .GroupBy(t => t.Name, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var sb = new StringBuilder(capacity: Math.Max(1024, orderedTypes.Length * 512));

        // Page title and public API index notice.
        if (isZh)
        {
            AppendLine(sb, $"# {inventory.ProjectName} 公共 API 索引");
            AppendLine(sb);
            AppendLine(sb, "> 自动生成的公共 API 索引。本页由 `docs/scripts/generate-api-reference.ps1`（`tools/HelmSharp.ApiIndex`）基于 Roslyn 语义分析生成。本页是公共 API 索引，并非完整的 API 参考文档；人工整理的使用建议在对应包页面中维护。");
            AppendLine(sb);
            AppendLine(sb, "此页按命名空间和类型列出公开可调用类型、完整 C# 签名、源码位置以及源码中已编写的 XML 文档。");
        }
        else
        {
            AppendLine(sb, $"# {inventory.ProjectName} Public API index");
            AppendLine(sb);
            AppendLine(sb, "> Generated public API index. This page is generated from Roslyn semantic analysis via `docs/scripts/generate-api-reference.ps1` (`tools/HelmSharp.ApiIndex`). It is a public API index, not complete reference documentation; curated usage guidance lives in the package pages.");
            AppendLine(sb);
            AppendLine(sb, "This page lists publicly consumable types, full C# signatures, source links, and available XML documentation authored in source.");
        }

        if (orderedProjectTfms.Length > 0)
        {
            AppendLine(sb);
            var tfmList = FormatTargetFrameworkList(orderedProjectTfms, isZh);
            AppendLine(sb, isZh ? $"目标框架：{tfmList}" : $"Target frameworks: {tfmList}");
        }

        foreach (var type in orderedTypes)
        {
            RenderType(sb, type, orderedProjectTfms, nameCounts[type.Name] > 1, baseUrl, isZh);
        }

        return sb.ToString();
    }

    private static void RenderType(
        StringBuilder sb,
        ApiTypeSymbol type,
        string[] projectTfms,
        bool qualifyHeading,
        string baseUrl,
        bool isZh)
    {
        var headingName = qualifyHeading ? type.FullName : type.Name;
        var typeTfms = OrderTargetFrameworks(type.TargetFrameworks);
        var typeLocations = OrderSourceLocations(type.SourceLocations);

        AppendLine(sb);
        AppendLine(sb, $"## {EscapeInlineCode(headingName)}");
        AppendLine(sb);
        AppendLine(sb, isZh ? "| 字段 | 值 |" : "| Field | Value |");
        AppendLine(sb, "| --- | --- |");

        var namespaceValue = string.IsNullOrEmpty(type.Namespace)
            ? (isZh ? "（全局）" : "(global)")
            : EscapeInlineCode(type.Namespace);
        AppendLine(sb, isZh
            ? $"| 命名空间 | {EscapeTableCell(namespaceValue)} |"
            : $"| Namespace | {EscapeTableCell(namespaceValue)} |");

        AppendLine(sb, isZh
            ? $"| 类型类别 | {EscapeInlineCode(FormatTypeKind(type.Kind))} |"
            : $"| Kind | {EscapeInlineCode(FormatTypeKind(type.Kind))} |");

        if (typeTfms.Length > 0 && !SequenceEqualsOrdinal(typeTfms, projectTfms))
        {
            var tfmValue = FormatTargetFrameworkList(typeTfms, isZh);
            AppendLine(sb, isZh
                ? $"| 目标框架 | {EscapeTableCell(tfmValue)} |"
                : $"| Target frameworks | {EscapeTableCell(tfmValue)} |");
        }

        if (typeLocations.Length > 0)
        {
            var sourceLinks = string.Join(", ", typeLocations.Select(loc => FormatSourceLink(loc, baseUrl)));
            AppendLine(sb, isZh
                ? $"| 源文件 | {EscapeTableCell(sourceLinks)} |"
                : $"| Source | {EscapeTableCell(sourceLinks)} |");
        }

        AppendLine(sb);
        RenderTypeSignature(sb, type);

        if (type.XmlDocumentation is not null)
        {
            RenderXmlDocumentation(sb, type.XmlDocumentation, isZh);
        }

        var membersByKind = type.Members
            .GroupBy(m => m.Kind)
            .ToDictionary(
                g => g.Key,
                g => g
                    .OrderBy(m => m.Name, StringComparer.Ordinal)
                    .ThenBy(m => m.Signature, StringComparer.Ordinal)
                    .ThenBy(m => m.CanonicalSignature, StringComparer.Ordinal)
                    .ThenBy(m => m.Id, StringComparer.Ordinal)
                    .ToArray());

        foreach (var kind in MemberKindOrder)
        {
            if (!membersByKind.TryGetValue(kind, out var members) || members.Length == 0)
            {
                continue;
            }

            AppendLine(sb);
            AppendLine(sb, $"### {FormatMemberKindHeading(kind, isZh)}");

            foreach (var member in members)
            {
                RenderMember(sb, member, typeTfms, baseUrl, isZh);
            }
        }
    }

    private static void RenderTypeSignature(StringBuilder sb, ApiTypeSymbol type)
    {
        if (type.ConditionalSignatures.Count > 0)
        {
            var orderedConditional = type.ConditionalSignatures
                .Select(cs => (
                    TargetFrameworks: OrderTargetFrameworks(cs.TargetFrameworks),
                    cs.Signature,
                    cs.CanonicalSignature))
                .OrderBy(cs => cs.TargetFrameworks.FirstOrDefault() ?? string.Empty, TargetFrameworkComparer.Instance)
                .ThenBy(cs => cs.CanonicalSignature, StringComparer.Ordinal)
                .ToArray();

            for (var i = 0; i < orderedConditional.Length; i++)
            {
                if (i > 0)
                {
                    AppendLine(sb);
                }

                var entry = orderedConditional[i];
                AppendLine(sb, "```csharp");
                AppendLine(sb, $"// {string.Join(", ", entry.TargetFrameworks)}");
                AppendLine(sb, NormalizeLineEndings(entry.Signature));
                AppendLine(sb, "```");
            }

            return;
        }

        AppendLine(sb, "```csharp");
        AppendLine(sb, NormalizeLineEndings(type.Signature));
        AppendLine(sb, "```");
    }

    private static void RenderMember(
        StringBuilder sb,
        ApiMemberSymbol member,
        string[] ownerTypeTfms,
        string baseUrl,
        bool isZh)
    {
        AppendLine(sb);
        AppendLine(sb, "```csharp");
        AppendLine(sb, NormalizeLineEndings(member.Signature));
        AppendLine(sb, "```");

        var memberLocations = OrderSourceLocations(member.SourceLocations);
        var memberTfms = OrderTargetFrameworks(member.TargetFrameworks);
        var metadataParts = new List<string>(2);

        if (memberLocations.Length > 0)
        {
            var links = string.Join(", ", memberLocations.Select(loc => FormatSourceLink(loc, baseUrl)));
            metadataParts.Add(isZh ? $"源文件：{links}" : $"Source: {links}");
        }

        if (memberTfms.Length > 0 && !SequenceEqualsOrdinal(memberTfms, ownerTypeTfms))
        {
            var tfms = FormatTargetFrameworkList(memberTfms, isZh);
            metadataParts.Add(isZh ? $"目标框架：{tfms}" : $"Target frameworks: {tfms}");
        }

        if (metadataParts.Count > 0)
        {
            AppendLine(sb);
            AppendLine(sb, string.Join(" · ", metadataParts));
        }

        if (member.XmlDocumentation is not null)
        {
            RenderXmlDocumentation(sb, member.XmlDocumentation, isZh);
        }
    }

    private static void RenderXmlDocumentation(StringBuilder sb, ApiXmlDocumentation docs, bool isZh)
    {
        if (!string.IsNullOrWhiteSpace(docs.Summary))
        {
            AppendLine(sb);
            AppendParagraphs(sb, docs.Summary);
        }

        if (!string.IsNullOrWhiteSpace(docs.Remarks))
        {
            AppendLine(sb);
            AppendLabeledText(sb, isZh ? "**备注：**" : "**Remarks:**", docs.Remarks, isZh);
        }

        if (docs.TypeParameters.Count > 0)
        {
            AppendLine(sb);
            AppendLine(sb, isZh ? "**类型参数：**" : "**Type parameters:**");
            AppendLine(sb);
            foreach (var tp in docs.TypeParameters)
            {
                var desc = FormatInlineDocumentationText(tp.Description);
                AppendLine(sb, isZh
                    ? $"- {EscapeInlineCode(tp.Name)}：{desc}"
                    : $"- {EscapeInlineCode(tp.Name)}: {desc}");
            }
        }

        if (docs.Parameters.Count > 0)
        {
            AppendLine(sb);
            AppendLine(sb, isZh ? "**参数：**" : "**Parameters:**");
            AppendLine(sb);
            foreach (var param in docs.Parameters)
            {
                var desc = FormatInlineDocumentationText(param.Description);
                AppendLine(sb, isZh
                    ? $"- {EscapeInlineCode(param.Name)}：{desc}"
                    : $"- {EscapeInlineCode(param.Name)}: {desc}");
            }
        }

        if (!string.IsNullOrWhiteSpace(docs.Returns))
        {
            AppendLine(sb);
            AppendLabeledText(sb, isZh ? "**返回值：**" : "**Returns:**", docs.Returns, isZh);
        }

        if (!string.IsNullOrWhiteSpace(docs.Value))
        {
            AppendLine(sb);
            AppendLabeledText(sb, isZh ? "**值：**" : "**Value:**", docs.Value, isZh);
        }

        if (docs.Exceptions.Count > 0)
        {
            AppendLine(sb);
            AppendLine(sb, isZh ? "**异常：**" : "**Exceptions:**");
            AppendLine(sb);
            foreach (var ex in docs.Exceptions)
            {
                var desc = FormatInlineDocumentationText(ex.Description);
                AppendLine(sb, isZh
                    ? $"- {EscapeInlineCode(ex.TypeReference)}：{desc}"
                    : $"- {EscapeInlineCode(ex.TypeReference)}: {desc}");
            }
        }
    }

    private static void AppendLabeledText(StringBuilder sb, string label, string text, bool isZh)
    {
        var paragraphs = SplitParagraphs(text);
        if (paragraphs.Length == 0)
        {
            return;
        }

        var separator = isZh ? string.Empty : " ";
        AppendLine(sb, $"{label}{separator}{EscapeMarkdownProse(paragraphs[0])}");

        for (var i = 1; i < paragraphs.Length; i++)
        {
            AppendLine(sb);
            AppendLine(sb, EscapeMarkdownProse(paragraphs[i]));
        }
    }

    private static void AppendParagraphs(StringBuilder sb, string text)
    {
        var paragraphs = SplitParagraphs(text);
        for (var i = 0; i < paragraphs.Length; i++)
        {
            if (i > 0)
            {
                AppendLine(sb);
            }

            AppendLine(sb, EscapeMarkdownProse(paragraphs[i]));
        }
    }

    private static string FormatInlineDocumentationText(string text)
    {
        var paragraphs = SplitParagraphs(text);
        return EscapeMarkdownProse(string.Join(" ", paragraphs));
    }

    private static string[] SplitParagraphs(string text)
    {
        return NormalizeLineEndings(text)
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    public static string EscapeMarkdownProse(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var normalized = NormalizeLineEndings(text);
        var sb = new StringBuilder(normalized.Length + 16);
        var i = 0;

        while (i < normalized.Length)
        {
            if (normalized[i] == '`')
            {
                var tickStart = i;
                while (i < normalized.Length && normalized[i] == '`')
                {
                    i++;
                }

                var tickCount = i - tickStart;
                var closingIndex = FindClosingBackticks(normalized, i, tickCount);
                if (closingIndex >= 0)
                {
                    sb.Append(normalized, tickStart, closingIndex + tickCount - tickStart);
                    i = closingIndex + tickCount;
                    continue;
                }

                sb.Append(normalized, tickStart, tickCount);
                continue;
            }

            if (normalized[i] == '<')
            {
                sb.Append("&lt;");
                i++;
                continue;
            }

            if (normalized[i] == '>')
            {
                sb.Append("&gt;");
                i++;
                continue;
            }

            if (normalized[i] == '{' && i + 1 < normalized.Length && normalized[i + 1] == '{')
            {
                sb.Append("&#123;&#123;");
                i += 2;
                continue;
            }

            if (normalized[i] == '}' && i + 1 < normalized.Length && normalized[i + 1] == '}')
            {
                sb.Append("&#125;&#125;");
                i += 2;
                continue;
            }

            sb.Append(normalized[i]);
            i++;
        }

        return sb.ToString();
    }

    private static int FindClosingBackticks(string text, int startIndex, int tickCount)
    {
        var i = startIndex;
        while (i < text.Length)
        {
            if (text[i] == '`')
            {
                var runStart = i;
                while (i < text.Length && text[i] == '`')
                {
                    i++;
                }

                if (i - runStart == tickCount)
                {
                    return runStart;
                }
            }
            else
            {
                i++;
            }
        }

        return -1;
    }

    internal static string EscapeInlineCode(string code)
    {
        var maxRun = 0;
        var currentRun = 0;
        foreach (var ch in code)
        {
            if (ch == '`')
            {
                currentRun++;
                if (currentRun > maxRun)
                {
                    maxRun = currentRun;
                }
            }
            else
            {
                currentRun = 0;
            }
        }

        var fence = new string('`', maxRun + 1);
        var needsPadding = code.Length > 0 && (code[0] == '`' || code[^1] == '`');
        return needsPadding ? $"{fence} {code} {fence}" : $"{fence}{code}{fence}";
    }

    private static string EscapeTableCell(string value)
    {
        return value.Replace("|", "\\|", StringComparison.Ordinal);
    }

    internal static string FormatSourceLink(ApiSourceLocation location, string baseUrl)
    {
        var normalizedPath = location.FilePath.Replace('\\', '/').TrimStart('/');
        var encodedPath = string.Join(
            "/",
            normalizedPath.Split('/', StringSplitOptions.None).Select(Uri.EscapeDataString));

        var anchor = location.Line > 0 ? $"#L{location.Line}" : string.Empty;
        var label = $"{normalizedPath}{anchor}";
        var url = $"{baseUrl.TrimEnd('/')}/{encodedPath}{anchor}";

        return $"[{EscapeInlineCode(label)}]({url})";
    }

    private static string FormatTypeKind(ApiTypeKind kind) => kind switch
    {
        ApiTypeKind.Class => "class",
        ApiTypeKind.RecordClass => "record class",
        ApiTypeKind.Struct => "struct",
        ApiTypeKind.RecordStruct => "record struct",
        ApiTypeKind.Interface => "interface",
        ApiTypeKind.Enum => "enum",
        ApiTypeKind.Delegate => "delegate",
        _ => kind.ToString().ToLowerInvariant()
    };

    private static string FormatMemberKindHeading(ApiMemberKind kind, bool isZh) => (kind, isZh) switch
    {
        (ApiMemberKind.EnumMember, false) => "Enum members",
        (ApiMemberKind.EnumMember, true) => "枚举成员",
        (ApiMemberKind.Constant, false) => "Constants",
        (ApiMemberKind.Constant, true) => "常量",
        (ApiMemberKind.Field, false) => "Fields",
        (ApiMemberKind.Field, true) => "字段",
        (ApiMemberKind.Constructor, false) => "Constructors",
        (ApiMemberKind.Constructor, true) => "构造函数",
        (ApiMemberKind.Property, false) => "Properties",
        (ApiMemberKind.Property, true) => "属性",
        (ApiMemberKind.Indexer, false) => "Indexers",
        (ApiMemberKind.Indexer, true) => "索引器",
        (ApiMemberKind.Event, false) => "Events",
        (ApiMemberKind.Event, true) => "事件",
        (ApiMemberKind.Method, false) => "Methods",
        (ApiMemberKind.Method, true) => "方法",
        (ApiMemberKind.Operator, false) => "Operators",
        (ApiMemberKind.Operator, true) => "运算符",
        (ApiMemberKind.ConversionOperator, false) => "Conversion operators",
        (ApiMemberKind.ConversionOperator, true) => "转换运算符",
        _ => kind.ToString()
    };

    private static string FormatTargetFrameworkList(IReadOnlyList<string> tfms, bool isZh)
    {
        var separator = isZh ? "、" : ", ";
        return string.Join(separator, tfms.Select(EscapeInlineCode));
    }

    private static string[] OrderTargetFrameworks(IReadOnlyList<string> tfms)
    {
        return tfms
            .Distinct(StringComparer.Ordinal)
            .OrderBy(t => t, TargetFrameworkComparer.Instance)
            .ToArray();
    }

    private static ApiSourceLocation[] OrderSourceLocations(IReadOnlyList<ApiSourceLocation> locations)
    {
        return locations
            .Select(l => new ApiSourceLocation(l.FilePath.Replace('\\', '/'), l.Line))
            .Distinct()
            .OrderBy(l => l.FilePath, StringComparer.Ordinal)
            .ThenBy(l => l.Line)
            .ToArray();
    }

    private static bool SequenceEqualsOrdinal(string[] left, string[] right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        for (var i = 0; i < left.Length; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static string NormalizeLineEndings(string value)
    {
        return value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }

    private static void AppendLine(StringBuilder sb)
    {
        sb.Append('\n');
    }

    private static void AppendLine(StringBuilder sb, string line)
    {
        sb.Append(line);
        sb.Append('\n');
    }
}
