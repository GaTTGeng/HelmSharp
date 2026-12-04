using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace HelmSharp.ApiIndex;

/// <summary>
/// Extracts structured XML documentation comments from Roslyn symbols without inventing absent text.
/// </summary>
internal static class XmlDocumentationParser
{
    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

    public static ApiXmlDocumentation? Parse(ISymbol symbol)
    {
        var rawXml = symbol.GetDocumentationCommentXml(expandIncludes: true);
        if (string.IsNullOrWhiteSpace(rawXml))
        {
            return null;
        }

        XElement root;
        try
        {
            root = XDocument.Parse(rawXml, LoadOptions.PreserveWhitespace).Root!;
        }
        catch (XmlException)
        {
            return null;
        }

        if (root is null)
        {
            return null;
        }

        var summary = ExtractText(root.Element("summary"));
        var remarks = ExtractText(root.Element("remarks"));
        var returns = ExtractText(root.Element("returns"));
        var value = ExtractText(root.Element("value"));

        var typeParams = root.Elements("typeparam")
            .Select(e => new ApiNamedDocumentation(
                (string?)e.Attribute("name") ?? string.Empty,
                ExtractText(e) ?? string.Empty))
            .Where(d => !string.IsNullOrWhiteSpace(d.Name) && !string.IsNullOrWhiteSpace(d.Description))
            .ToArray();

        var parameters = root.Elements("param")
            .Select(e => new ApiNamedDocumentation(
                (string?)e.Attribute("name") ?? string.Empty,
                ExtractText(e) ?? string.Empty))
            .Where(d => !string.IsNullOrWhiteSpace(d.Name) && !string.IsNullOrWhiteSpace(d.Description))
            .ToArray();

        var exceptions = root.Elements("exception")
            .Select(e => new ApiExceptionDocumentation(
                StripDocIdPrefix((string?)e.Attribute("cref") ?? string.Empty),
                ExtractText(e) ?? string.Empty))
            .Where(d => !string.IsNullOrWhiteSpace(d.TypeReference) && !string.IsNullOrWhiteSpace(d.Description))
            .ToArray();

        if (summary is null &&
            remarks is null &&
            returns is null &&
            value is null &&
            typeParams.Length == 0 &&
            parameters.Length == 0 &&
            exceptions.Length == 0)
        {
            return null;
        }

        return new ApiXmlDocumentation(
            summary,
            remarks,
            returns,
            value,
            typeParams,
            parameters,
            exceptions);
    }

    private static string? ExtractText(XElement? element)
    {
        if (element is null)
        {
            return null;
        }

        var paragraphs = new List<string>();
        var current = new StringBuilder();

        void FlushParagraph()
        {
            var normalized = NormalizeInline(current.ToString());
            if (!string.IsNullOrEmpty(normalized))
            {
                paragraphs.Add(normalized);
            }

            current.Clear();
        }

        foreach (var node in element.Nodes())
        {
            if (node is XElement child && child.Name.LocalName.Equals("para", StringComparison.OrdinalIgnoreCase))
            {
                FlushParagraph();
                var paraText = ExtractInline(child);
                if (!string.IsNullOrEmpty(paraText))
                {
                    paragraphs.Add(paraText);
                }
            }
            else
            {
                AppendInlineNode(node, current);
            }
        }

        FlushParagraph();

        return paragraphs.Count == 0 ? null : string.Join("\n\n", paragraphs);
    }

    private static string ExtractInline(XElement element)
    {
        var sb = new StringBuilder();
        foreach (var node in element.Nodes())
        {
            AppendInlineNode(node, sb);
        }

        return NormalizeInline(sb.ToString());
    }

    private static void AppendInlineNode(XNode node, StringBuilder sb)
    {
        switch (node)
        {
            case XText text:
                sb.Append(text.Value);
                break;

            case XElement el:
                var name = el.Name.LocalName;
                if (name.Equals("see", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("seealso", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(el.Value))
                    {
                        sb.Append(el.Value);
                    }
                    else if ((string?)el.Attribute("langword") is { Length: > 0 } langword)
                    {
                        sb.Append(langword);
                    }
                    else if ((string?)el.Attribute("cref") is { Length: > 0 } cref)
                    {
                        sb.Append(StripDocIdPrefix(cref));
                    }
                    else if ((string?)el.Attribute("href") is { Length: > 0 } href)
                    {
                        sb.Append(href);
                    }
                }
                else if (name.Equals("paramref", StringComparison.OrdinalIgnoreCase) ||
                         name.Equals("typeparamref", StringComparison.OrdinalIgnoreCase))
                {
                    if ((string?)el.Attribute("name") is { Length: > 0 } refName)
                    {
                        sb.Append(refName);
                    }
                }
                else
                {
                    foreach (var child in el.Nodes())
                    {
                        AppendInlineNode(child, sb);
                    }
                }

                break;
        }
    }

    private static string NormalizeInline(string value)
    {
        return WhitespaceRegex.Replace(value, " ").Trim();
    }

    private static string StripDocIdPrefix(string cref)
    {
        if (cref.Length > 2 && cref[1] == ':' && char.IsLetter(cref[0]))
        {
            return cref[2..];
        }

        return cref;
    }
}
