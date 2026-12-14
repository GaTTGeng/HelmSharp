using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using HelmSharp.Chart;

namespace HelmSharp.Engine;

/// <summary>
/// Renders Helm chart templates to manifests with Helm CLI-compatible output.
/// Implements <see cref="IEvaluationContext"/> so extracted function helpers can
/// evaluate tokens without holding a renderer reference.
/// </summary>
public sealed class HelmTemplateRenderer : IEvaluationContext
{
    private static readonly string HelmSharpVersion =
        typeof(HelmTemplateRenderer).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    private static readonly char[] TemplateWhitespace = [' ', '\t', '\r', '\n'];

    private static readonly Regex TokenRegex = new(
        "{{-?\\s*(?<expr>.*?)\\s*-?}}",
        RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly IReadOnlyDictionary<string, int> InstallOrder = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["PriorityClass"] = 0,
        ["Namespace"] = 1,
        ["NetworkPolicy"] = 2,
        ["ResourceQuota"] = 3,
        ["LimitRange"] = 4,
        ["PodSecurityPolicy"] = 5,
        ["PodDisruptionBudget"] = 6,
        ["ServiceAccount"] = 7,
        ["Secret"] = 8,
        ["SecretList"] = 9,
        ["ConfigMap"] = 10,
        ["StorageClass"] = 11,
        ["PersistentVolume"] = 12,
        ["PersistentVolumeClaim"] = 13,
        ["CustomResourceDefinition"] = 14,
        ["ClusterRole"] = 15,
        ["ClusterRoleList"] = 16,
        ["ClusterRoleBinding"] = 17,
        ["ClusterRoleBindingList"] = 18,
        ["Role"] = 19,
        ["RoleList"] = 20,
        ["RoleBinding"] = 21,
        ["RoleBindingList"] = 22,
        ["Service"] = 23,
        ["DaemonSet"] = 24,
        ["Pod"] = 25,
        ["ReplicationController"] = 26,
        ["ReplicaSet"] = 27,
        ["Deployment"] = 28,
        ["HorizontalPodAutoscaler"] = 29,
        ["StatefulSet"] = 30,
        ["Job"] = 31,
        ["CronJob"] = 32,
        ["IngressClass"] = 33,
        ["Ingress"] = 34,
        ["APIService"] = 35,
        ["MutatingWebhookConfiguration"] = 36,
        ["ValidatingWebhookConfiguration"] = 37,
    };

    private readonly HelmChart _chart;
    private readonly TemplateContext _root;
    private readonly HelmDependencyNode _dependencyGraph;
    private readonly Dictionary<string, string> _definedTemplates = new(StringComparer.Ordinal);

    /// <summary>
    /// Exposes the defined templates for diagnostic purposes (test infrastructure only).
    /// </summary>
    internal IReadOnlyDictionary<string, string> DefinedTemplates => _definedTemplates;

    /// <summary>
    /// Creates a renderer for a fresh install (revision 1, no kubeVersion/apiVersions
    /// overrides). Values are copied and merged with chart defaults by
    /// <see cref="HelmValues.PrepareForRender"/>.
    /// </summary>
    // ReSharper disable IntroduceOptionalParameters.Global // Keep the fresh-install overload distinct from the full environment-control constructor.
    public HelmTemplateRenderer(
        HelmChart chart,
        string releaseName,
        string releaseNamespace,
        Dictionary<string, object?> values)
        : this(chart, releaseName, releaseNamespace, values, null, null, false)
    {
    }

    /// <summary>
    /// Creates a renderer with full Helm-environment controls.
    /// </summary>
    /// <param name="chart">Chart to render, including loaded dependencies.</param>
    /// <param name="releaseName">Exposed as <c>.Release.Name</c>.</param>
    /// <param name="releaseNamespace">Exposed as <c>.Release.Namespace</c>.</param>
    /// <param name="values">User-supplied values; merged over chart defaults.</param>
    /// <param name="kubeVersion">Optional Kubernetes version for <c>.Capabilities.KubeVersion</c>
    /// and API-version filtering. Null uses a built-in default set.</param>
    /// <param name="apiVersions">Extra API versions merged over the defaults.</param>
    /// <param name="isUpgrade">When true, sets <c>.Release.IsUpgrade</c> and clears <c>IsInstall</c>.</param>
    /// <param name="revision">Exposed as <c>.Release.Revision</c>.</param>
    public HelmTemplateRenderer(
        HelmChart chart,
        string releaseName,
        string releaseNamespace,
        Dictionary<string, object?> values,
        string? kubeVersion,
        IEnumerable<string>? apiVersions,
        bool isUpgrade,
        int revision = 1)
    {
        _chart = chart;
        var renderValues = HelmValues.PrepareForRender(chart, values, out _dependencyGraph);
        _root = new TemplateContext(
            chart,
            releaseName,
            releaseNamespace,
            renderValues,
            renderValues,
            new Dictionary<string, object?>(StringComparer.Ordinal))
        {
            IsInstall = !isUpgrade,
            IsUpgrade = isUpgrade,
            Revision = revision,
            KubeVersion = kubeVersion,
            ApiVersions = BuildApiVersions(apiVersions, kubeVersion),
            Dependencies = _dependencyGraph.Dependencies.ToList(),
            DependencyNode = _dependencyGraph
        };
    }

    // ReSharper restore IntroduceOptionalParameters.Global

    /// <summary>
    /// Renders all non-helper templates in the chart.
    /// </summary>
    /// <remarks>
    /// <para>Exceptions of type <see cref="UnsupportedTemplateFeatureException"/> (missing template function,
    /// parser limitations) and <see cref="TemplateParseException"/> (malformed template syntax)
    /// are accumulated per-template rather than failing immediately.
    /// This allows the engine to render as many templates as possible before throwing.
    /// Other exceptions (e.g. <c>fail</c> calls, arity errors) propagate immediately.</para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Thrown when one or more templates fail with <see cref="UnsupportedTemplateFeatureException"/>
    /// or <see cref="TemplateParseException"/>.
    /// The message lists each failing template and its exception type.
    /// </exception>
    public string Render()
    {
        using var activity = EngineActivities.StartRender();
        if (activity is not { IsAllDataRequested: true })
            return RenderManifests();

        try
        {
            var result = RenderManifests();
            activity.SetStatus(ActivityStatusCode.Ok);
            return result;
        }
        catch
        {
            // A render exception can contain chart paths, values or arbitrary fail text.
            // Preserve it for the caller, never for the trace.
            activity.SetStatus(ActivityStatusCode.Error);
            throw;
        }
    }

    private string RenderManifests()
    {
        // Stage 1 — registration: record every template path under its
        // chart-qualified name and harvest define bodies into _definedTemplates.
        // This runs before any rendering so include/template can resolve names
        // that are declared later in the file or in another chart.
        RegisterNamedChartTemplates(_chart, _chart.Name);

        // Extract defines from main chart templates
        foreach (var content in _chart.Templates.Values)
        {
            ExtractDefines(content);
        }

        // Extract defines from every enabled descendant (shared globally).
        foreach (var (node, chartPath) in EnumerateDescendants(_dependencyGraph, _chart.Name))
        {
            RegisterNamedChartTemplates(node.Chart, chartPath);
            foreach (var content in node.Chart.Templates.Values)
            {
                ExtractDefines(content);
            }
        }

        var manifests = new List<RenderedManifest>();
        var errors = new List<(string Path, Exception Exception)>();

        var renderRoot = _root with { IntegerLiterals = new(), WideIntCasts = new() };

        // Stage 2 — main chart: render each manifest-producing template.
        // Partial templates (_*.tpl) and NOTES.txt are helpers/notes and never
        // emit manifests. Per-template parse/unsupported errors are collected so
        // one broken template does not hide the rest of the chart.
        foreach (var (path, content) in _chart.Templates)
        {
            var fileName = Path.GetFileName(path);
            if (fileName.StartsWith('_') || fileName.Equals("NOTES.txt", StringComparison.OrdinalIgnoreCase))
                continue;

            try
            {
                var withoutDefines = StripDefines(content);
                var templateContext = renderRoot with
                {
                    CurrentTemplatePath = path,
                    Variables = new Dictionary<string, object?>(_root.Variables, StringComparer.Ordinal)
                };
                // The initial dot is the complete chart root, with this template's path.
                templateContext = templateContext with { Dot = CreateRootDot(templateContext) };
                var rendered = RenderSection(withoutDefines, templateContext);
                if (string.IsNullOrWhiteSpace(rendered))
                    continue;

                AddManifestDocuments(manifests, $"{_chart.Name}/{path}", rendered);
            }
            catch (UnsupportedTemplateFeatureException ex)
            {
                // Unsupported renderer features — collect and continue.
                errors.Add((path, new UnsupportedTemplateFeatureException($"{Path.GetFileName(path)}: {ex.Message}")));
            }
            catch (TemplateParseException ex)
            {
                // Malformed template syntax — collect and continue so the remaining
                // templates in the chart can still render
                errors.Add((path, new TemplateParseException($"{Path.GetFileName(path)}: {ex.Message}", ex.Line, ex.Column, ex.Offset)));
            }
            // Other exceptions (fail, arity errors, etc.) propagate immediately
        }

        // Stage 3 — subcharts: same rules, each rendered with values scoped to
        // its dependency identity.
        RenderDescendants(_dependencyGraph, renderRoot, _chart.Name, manifests, errors);

        // Stage 4 — only after every template has been attempted do collected
        // errors surface, so the exception reports all failures at once.
        if (errors.Count > 0)
        {
            var errorSummary = string.Join("; ",
                errors.Select(e => $"{Path.GetFileName(e.Path)}: {e.Exception.GetType().Name}: {e.Exception.Message}"));
            throw new InvalidOperationException(
                $"HelmSharp template rendering failed for {errors.Count} template(s): {errorSummary}",
                errors[0].Exception);
        }

        // Stage 5 — serialize manifests in Helm install order. Helm CLI puts a
        // blank line between documents that came from different source files, but
        // only when the previous document ended with a newline and carried a kind.
        var output = new StringBuilder();
        RenderedManifest? previousManifest = null;
        foreach (var manifest in SortManifests(manifests))
        {
            if (previousManifest is not null &&
                !string.Equals(previousManifest.SourcePath, manifest.SourcePath, StringComparison.Ordinal) &&
                !string.IsNullOrEmpty(previousManifest.Kind) &&
                previousManifest.EndedWithNewline)
            {
                output.Append('\n');
            }

            output.Append("---\n");
            output.Append(manifest.Content);
            output.Append('\n');
            previousManifest = manifest;
        }

        return output.ToString();
    }

    private void RegisterNamedChartTemplates(HelmChart chart, string chartPath)
    {
        foreach (var (path, content) in chart.Templates)
        {
            var relativePath = path.StartsWith("templates/", StringComparison.Ordinal)
                ? path
                : $"templates/{path}";
            _definedTemplates[$"{chartPath}/{relativePath}"] = content;
        }
    }

    private static void AddManifestDocuments(List<RenderedManifest> manifests, string sourcePath, string rendered)
    {
        // One record per YAML document, with kind/hook metadata and the split
        // order snapshotted now so SortManifests can break ties stably later.
        foreach (var document in SplitManifestDocuments(NormalizeManifestContent(rendered)))
        {
            if (string.IsNullOrWhiteSpace(document.Content))
                continue;

            var order = manifests.Count;
            manifests.Add(new RenderedManifest(
                sourcePath,
                document.Content,
                document.EndedWithNewline,
                ExtractManifestKind(document.Content),
                IsHookManifest(document.Content),
                ExtractHookWeight(document.Content),
                order));
        }
    }

    /// <summary>
    /// Manifest ordering mirrors Helm's install kind order: hooks sort before
    /// regular manifests (by weight), then by the <see cref="InstallOrder"/> kind
    /// rank, then by source path and original document order for stability.
    /// </summary>
    private static IEnumerable<RenderedManifest> SortManifests(IEnumerable<RenderedManifest> manifests)
        => manifests
            .OrderBy(manifest => manifest.IsHook)
            .ThenBy(manifest => manifest.IsHook ? manifest.HookWeight : 0)
            .ThenBy(manifest => GetManifestKindOrder(manifest.Kind))
            .ThenBy(manifest => manifest.SourcePath, StringComparer.Ordinal)
            .ThenBy(manifest => manifest.OriginalOrder);

    private static int GetManifestKindOrder(string kind)
    {
        if (string.IsNullOrEmpty(kind))
            return int.MaxValue;

        return InstallOrder.GetValueOrDefault(kind, int.MaxValue);
    }

    /// <summary>
    /// Splits rendered output into YAML documents on <c>---</c> separator lines.
    /// Separator lines may carry trailing comments; the newline right after a
    /// separator belongs to the separator and is consumed here. The final segment
    /// keeps track of whether the source text ended with a newline so the
    /// re-serialization can reproduce Helm CLI's blank-line placement.
    /// </summary>
    private static List<ManifestDocument> SplitManifestDocuments(string manifest)
    {
        var documents = new List<ManifestDocument>();
        var separatorRegex = new Regex(@"(?m)^[ \t]*---(?:[ \t]*(?:#.*)?)?$");
        var start = 0;
        foreach (Match match in separatorRegex.Matches(manifest))
        {
            AddManifestDocumentSegment(documents, manifest[start..match.Index], forceNoTrailingNewline: true);
            start = match.Index + match.Length;
            if (start < manifest.Length && manifest[start] == '\n')
                start++;
        }

        AddManifestDocumentSegment(documents, manifest[start..], forceNoTrailingNewline: false);
        return documents;
    }

    private static void AddManifestDocumentSegment(
        List<ManifestDocument> documents,
        string segment,
        bool forceNoTrailingNewline)
    {
        var content = segment.Trim();
        if (content.Length == 0)
            return;

        var endedWithNewline = !forceNoTrailingNewline && segment.TrimEnd(' ', '\t').EndsWith('\n');
        documents.Add(new ManifestDocument(content, endedWithNewline));
    }

    private static string ExtractManifestKind(string manifest)
    {
        var match = Regex.Match(manifest, @"(?m)^kind:\s*(.+)$");
        return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
    }

    private static bool IsHookManifest(string manifest)
        => TryGetHookAnnotation(manifest, "helm.sh/hook", out _);

    private static int ExtractHookWeight(string manifest)
    {
        return TryGetHookAnnotation(manifest, "helm.sh/hook-weight", out var hookWeight) &&
               int.TryParse(hookWeight, NumberStyles.Integer, CultureInfo.InvariantCulture, out var weight)
            ? weight
            : 0;
    }

    private static bool TryGetHookAnnotation(string manifest, string key, out string value)
    {
        value = string.Empty;
        try
        {
            var document = HelmYaml.DeserializeDictionary(manifest);
            if (!TryGetDictionary(document, "metadata", out var metadata) ||
                !TryGetDictionary(metadata, "annotations", out var annotations) ||
                !annotations.TryGetValue(key, out var annotationValue))
            {
                return false;
            }

            value = TypeConverters.ToTemplateString(annotationValue);
            return value.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryGetDictionary(
        IDictionary<string, object?> source,
        string key,
        out IDictionary<string, object?> value)
    {
        value = null!;
        if (!source.TryGetValue(key, out var candidate))
            return false;

        if (candidate is not IDictionary<string, object?> dictionary)
            return false;

        value = dictionary;
        return true;
    }

    private static string NormalizeManifestContent(string rendered)
    {
        var normalized = rendered
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal);
        return Regex.Replace(normalized, @"(?m)^---\n[ \t]*\n", "---\n");
    }

    private sealed record ManifestDocument(string Content, bool EndedWithNewline);

    private sealed record RenderedManifest(
        string SourcePath,
        string Content,
        bool EndedWithNewline,
        string Kind,
        bool IsHook,
        int HookWeight,
        int OriginalOrder);

    private static IEnumerable<(HelmDependencyNode Node, string ChartPath)> EnumerateDescendants(
        HelmDependencyNode parent,
        string parentPath)
    {
        foreach (var child in parent.Children)
        {
            var chartPath = $"{parentPath}/charts/{child.Identity}";
            yield return (child, chartPath);
            foreach (var descendant in EnumerateDescendants(child, chartPath))
                yield return descendant;
        }
    }

    private void RenderDescendants(
        HelmDependencyNode parent,
        TemplateContext parentContext,
        string parentPath,
        List<RenderedManifest> manifests,
        List<(string Path, Exception Exception)> errors)
    {
        foreach (var child in parent.Children)
        {
            var chartPath = $"{parentPath}/charts/{child.Identity}";
            // A subchart only sees the values under its identity key in the
            // parent's values ("my-subchart:" / alias); a missing key means empty
            // values rather than inheriting the parent's.
            var childValues = parentContext.Values.TryGetValue(child.Identity, out var scoped) &&
                              scoped is Dictionary<string, object?> scopedValues
                ? scopedValues
                : new Dictionary<string, object?>(StringComparer.Ordinal);
            var childContext = CreateChildContext(parentContext, child, childValues, chartPath);

            foreach (var (path, content) in child.Chart.Templates)
            {
                var fileName = Path.GetFileName(path);
                if (fileName.StartsWith('_') || fileName.Equals("NOTES.txt", StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    var templateContext = childContext with
                    {
                        CurrentTemplatePath = path,
                        Variables = new Dictionary<string, object?>(childContext.Variables, StringComparer.Ordinal)
                    };
                    templateContext = templateContext with { Dot = CreateRootDot(templateContext) };
                    var rendered = RenderSection(StripDefines(content), templateContext);
                    if (!string.IsNullOrWhiteSpace(rendered))
                        AddManifestDocuments(manifests, $"{chartPath}/{path}", rendered);
                }
                catch (UnsupportedTemplateFeatureException ex)
                {
                    errors.Add((path, new UnsupportedTemplateFeatureException(
                        $"{Path.GetFileName(path)} (subchart: {child.Identity}): {ex.Message}")));
                }
                catch (TemplateParseException ex)
                {
                    errors.Add((path, new TemplateParseException(
                        $"{Path.GetFileName(path)} (subchart: {child.Identity}): {ex.Message}",
                        ex.Line,
                        ex.Column,
                        ex.Offset)));
                }
            }

            RenderDescendants(child, childContext, chartPath, manifests, errors);
        }
    }

    private static TemplateContext CreateChildContext(
        TemplateContext parentContext,
        HelmDependencyNode child,
        Dictionary<string, object?> childValues,
        string chartPath)
        => new(
            child.Chart,
            parentContext.ReleaseName,
            parentContext.ReleaseNamespace,
            childValues,
            childValues,
            new Dictionary<string, object?>(parentContext.Variables, StringComparer.Ordinal))
        {
            IntegerLiterals = parentContext.IntegerLiterals,
            WideIntCasts = parentContext.WideIntCasts,
            IsInstall = parentContext.IsInstall,
            IsUpgrade = parentContext.IsUpgrade,
            Revision = parentContext.Revision,
            KubeVersion = parentContext.KubeVersion,
            ApiVersions = parentContext.ApiVersions,
            TemplateChartName = child.Identity,
            TemplateChartPath = chartPath,
            Dependencies = child.Dependencies.ToList(),
            DependencyNode = child
        };

    private void ExtractDefines(string content)
    {
        var defineOpenRegex = new Regex(
            "{{-?\\s*define\\s+(?<quote>[\"`])(?<name>[^\"`]+)\\k<quote>\\s*-?}}",
            RegexOptions.Singleline);

        var matches = defineOpenRegex.Matches(content);
        foreach (Match openMatch in matches)
        {
            var name = openMatch.Groups["name"].Value;
            var bodyStart = openMatch.Index + openMatch.Length;
            var tokenMatches = TokenRegex.Matches(content, bodyStart);
            // Track nesting so an 'end' belonging to an inner if/range/define does
            // not close the define body early. Regex-based depth counting is used
            // here (rather than the AST parser) because defines are harvested from
            // raw template text before any render pass.
            var depth = 1;

            foreach (Match token in tokenMatches)
            {
                var tokenExpr = token.Groups["expr"].Value.Trim();
                if (tokenExpr.StartsWith("define ", StringComparison.Ordinal) ||
                    tokenExpr.StartsWith("if ", StringComparison.Ordinal) ||
                    tokenExpr == "if" ||
                    tokenExpr.StartsWith("with ", StringComparison.Ordinal) ||
                    tokenExpr.StartsWith("range ", StringComparison.Ordinal))
                    depth++;
                else if (tokenExpr == "end")
                {
                    depth--;
                    if (depth == 0)
                    {
                        var body = content[bodyStart..token.Index];

                        // Only the markers facing into the definition touch its source.
                        // Go trim markers consume ASCII space, tab, CR and LF, not NBSP.
                        if (openMatch.Value.EndsWith("-}}", StringComparison.Ordinal))
                            body = body.TrimStart(TemplateWhitespace);
                        if (token.Value.StartsWith("{{-", StringComparison.Ordinal))
                            body = body.TrimEnd(TemplateWhitespace);

                        _definedTemplates[name] = body;
                        break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Removes all <c>define</c> blocks from a template before rendering it.
    /// Go ignores define bodies at their declaration site — they only produce output
    /// when invoked via <c>template</c>/<c>include</c> — so leaving them in would
    /// duplicate the body text into the manifest.
    /// </summary>
    private static string StripDefines(string content)
    {
        var defineOpenRegex = new Regex(
            "{{-?\\s*define\\s+\"[^\"]+\"\\s*-?}}",
            RegexOptions.Singleline);

        var result = content;
        var matches = defineOpenRegex.Matches(result);

        for (var i = matches.Count - 1; i >= 0; i--)
        {
            var openMatch = matches[i];
            var bodyStart = openMatch.Index + openMatch.Length;
            var tokenMatches = TokenRegex.Matches(result, bodyStart);
            var depth = 1;
            var endPos = -1;

            foreach (Match token in tokenMatches)
            {
                var tokenExpr = token.Groups["expr"].Value.Trim();
                if (tokenExpr.StartsWith("define ", StringComparison.Ordinal) ||
                    tokenExpr.StartsWith("if ", StringComparison.Ordinal) ||
                    tokenExpr == "if" ||
                    tokenExpr.StartsWith("with ", StringComparison.Ordinal) ||
                    tokenExpr.StartsWith("range ", StringComparison.Ordinal))
                    depth++;
                else if (tokenExpr == "end")
                {
                    depth--;
                    if (depth == 0)
                    {
                        endPos = token.Index + token.Length;
                        break;
                    }
                }
            }

            if (endPos > 0)
                result = result[..openMatch.Index] + result[endPos..];
        }

        return result;
    }

    /// <summary>
    /// Renders the chart's <c>NOTES.txt</c> (the post-install user message) and
    /// returns it trimmed. Returns empty string when the chart has no NOTES.txt.
    /// NOTES.txt is excluded from <see cref="Render"/> output.
    /// </summary>
    public string RenderNotes()
    {
        foreach (var (path, content) in _chart.Templates)
        {
            var fileName = Path.GetFileName(path);
            if (!fileName.Equals("NOTES.txt", StringComparison.OrdinalIgnoreCase))
                continue;

            var withoutDefines = StripDefines(content);
            var notesContext = _root with
            {
                IntegerLiterals = new(),
                WideIntCasts = new(),
                CurrentTemplatePath = path,
                Variables = new Dictionary<string, object?>(_root.Variables, StringComparer.Ordinal)
            };
            notesContext = notesContext with { Dot = CreateRootDot(notesContext) };
            var rendered = RenderSection(withoutDefines, notesContext);
            return rendered.Trim();
        }
        return string.Empty;
    }

    /// <summary>
    /// Parses template text into an AST document.
    /// </summary>
    private static TemplateDocumentNode ParseTemplate(string content)
    {
        var tokenizer = new TemplateTokenizer(content);
        var parser = new TemplateParser(tokenizer.TokenizeFlat());
        return parser.Parse();
    }

    /// <summary>
    /// Renders an AST document by walking its children and evaluating actions.
    /// </summary>
    private string RenderDocument(TemplateDocumentNode doc, TemplateContext context)
    {
        var output = new StringBuilder();

        // Go trim semantics are applied to the text nodes next to an action or
        // block, not to that node's own output: a previous node's `-}}` strips the
        // text's leading whitespace, and a next node's `{{-` strips its trailing
        // whitespace.
        for (var i = 0; i < doc.Children.Count; i++)
        {
            var node = doc.Children[i];

            switch (node)
            {
                case TextNode text:
                {
                    var content = text.Content;

                    // When a pure-whitespace text node sits between a previous action/block
                    // and a right-trim block, it is template-formatting whitespace that Go trims.
                    // Suppress the text node to avoid double-indentation.
                    if (IsFormattingWhitespace(i, doc.Children))
                    {
                        // skip entirely
                    }
                    else
                    {
                        // Apply right trim from previous sibling (trim leading whitespace)
                        if (i > 0 && HasRightTrim(doc.Children[i - 1]))
                            content = TrimLeadingForRightTrim(content);

                        // Apply left trim from next sibling (trim trailing whitespace)
                        if (i + 1 < doc.Children.Count && HasLeftTrim(doc.Children[i + 1]))
                            content = TrimTrailingWhitespace(content);

                        output.Append(content);
                    }
                    break;
                }

                case ActionNode action:
                {
                    output.Append(RenderActionNode(action, context));
                    break;
                }

                case BlockNode block:
                {
                    if (block.RightTrim)
                        TrimCurrentLineIndent(output);
                    output.Append(RenderBlockNode(block, context));
                    break;
                }

                case CommentNode:
                case DefineNode:
                    // Comments produce no output; defines are extracted before rendering
                    break;
            }
        }

        return output.ToString();
    }

    /// <summary>
    /// Returns true when the text node at <paramref name="i"/> should be silently
    /// dropped.  This happens when a pure-whitespace text node sits between a
    /// previous action/block and a right-trim block — template-formatting whitespace
    /// that Go consumes.
    /// </summary>
    private static bool IsFormattingWhitespace(int i, List<TemplateNode> children)
    {
        if (i + 1 >= children.Count)
            return false;
        if (children[i + 1] is not BlockNode block || !block.RightTrim)
            return false;
        if (children[i] is not TextNode text)
            return false;
        if (!IsAllWhitespace(text.Content))
            return false;
        // Never suppress whitespace that contains newlines — newlines are structural
        // YAML separators. The renderer's trim logic (HasRightTrim/HasLeftTrim) already
        // handles newline trimming correctly based on each node's trim markers.
        if (text.Content.Contains('\n'))
            return false;
        // Only suppress when flanked by template directives (action/block on both sides).
        // Standalone whitespace before a block in a YAML content context is preserved.
        if (i > 0 && children[i - 1] is not (ActionNode or BlockNode))
            return false;

        return true;
    }

    private static bool IsAllWhitespace(string value)
    {
        foreach (var character in value)
            if (!char.IsWhiteSpace(character))
                return false;
        return true;
    }

    /// <summary>
    /// Trims trailing spaces/tabs from the current output line when the line so far
    /// is pure indentation (ends at a newline). Used when a right-trim block follows
    /// text whose trailing indent would otherwise duplicate the body indentation.
    /// </summary>
    private static void TrimCurrentLineIndent(StringBuilder output)
    {
        var index = output.Length - 1;
        while (index >= 0 && output[index] is ' ' or '\t')
            index--;

        if (index >= 0 && output[index] != '\n')
            return;

        output.Length = index + 1;
    }

    /// <summary>
    /// Renders a single action node (expression inside delimiters).
    /// </summary>
    private string RenderActionNode(ActionNode action, TemplateContext context)
    {
        var expr = action.Expression;

        // Handle comment actions
        if (expr.StartsWith("/*", StringComparison.Ordinal))
            return string.Empty;

        // Handle else/end pass-through (should not appear in properly parsed AST)
        if (expr is "else" or "else if" or "end")
            return $"{{{{ {expr} }}}}";

        var rendered = TryAssignVariable(expr, context, out var assigned)
            ? assigned
            : TypeConverters.ToTemplateString(EvaluatePipeline(expr, context));

        return rendered;
    }

    /// <summary>
    /// Renders a block node (if/with/range) by evaluating the condition and
    /// walking the appropriate body.
    /// </summary>
    private string RenderBlockNode(BlockNode block, TemplateContext context)
    {
        return block.Keyword switch
        {
            "if" => RenderIfBlock(block, context),
            // `with` rebinds dot to the truthy value; `if` leaves dot untouched.
            "with" => RenderWithBlock(block, context),
            "range" => RenderRangeBlock(block, context),
            _ => string.Empty,
        };
    }

    private string RenderIfBlock(BlockNode block, TemplateContext context)
    {
        // Go's `if` never rebinds `.` — every branch sees the caller's context
        // unchanged (contrast with `with`/`range`).
        if (TypeConverters.IsTruthy(EvaluatePipeline(block.Expression, context)))
        {
            return block.TrueBody is TemplateDocumentNode trueDoc
                ? RenderDocument(trueDoc, context)
                : string.Empty;
        }

        // Else-if chain: first truthy condition wins, evaluated in source order.
        foreach (var elseIf in block.ElseIfChain)
        {
            if (TypeConverters.IsTruthy(EvaluatePipeline(elseIf.Condition, context)))
            {
                return elseIf.Body is TemplateDocumentNode eiDoc
                    ? RenderDocument(eiDoc, context)
                    : string.Empty;
            }
        }

        // Else body
        return block.FalseBody is TemplateDocumentNode falseDoc
            ? RenderDocument(falseDoc, context)
            : string.Empty;
    }

    private string RenderWithBlock(BlockNode block, TemplateContext context)
    {
        var value = EvaluatePipeline(block.Expression, context);

        if (TypeConverters.IsTruthy(value))
        {
            // Truthy branch: `.` is rebound to the value (and only `.` — `$` stays
            // the root), which is the whole point of `with`.
            return block.TrueBody is TemplateDocumentNode trueDoc
                ? RenderDocument(trueDoc, context with { Dot = value })
                : string.Empty;
        }

        // Else branch keeps the original `.`; the falsy value is never bound.
        return block.FalseBody is TemplateDocumentNode falseDoc
            ? RenderDocument(falseDoc, context)
            : string.Empty;
    }

    private string RenderRangeBlock(BlockNode block, TemplateContext context)
    {
        // Range bodies are re-rendered per iteration via RenderSection, so the
        // true-body AST is serialized back to template text first.
        var bodyText = block.TrueBody is TemplateDocumentNode trueDoc
            ? trueDoc.SerializeToText()
            : string.Empty;

        var rendered = RenderRangeExpression(block.Expression, bodyText, context);

        // range … else: render else body when the range value has no elements.
        // The check is whether any output was produced; a non-empty collection whose
        // every element renders to an empty string would hit the else branch — which
        // matches Helm CLI's semantics (the range iterated zero times).
        if (rendered.Length == 0 && block.FalseBody is TemplateDocumentNode elseDoc)
            return RenderDocument(elseDoc, context);

        return rendered;
    }

    private string RenderSection(string template, TemplateContext context)
    {
        // AST-based rendering: parse template into AST, then walk and evaluate.
        // Block boundaries are determined by parser structure rather than regex depth counting.
        // Named templates handle their source trim markers in ParseIncludedTemplate.
        var doc = ParseTemplate(template);
        return RenderDocument(doc, context);
    }


    private static string TrimTrailingWhitespace(string value)
    {
        var end = value.Length;
        while (end > 0 && char.IsWhiteSpace(value[end - 1]))
            end--;
        return value[..end];
    }

    /// <summary>
    /// Applies right-trim to leading text content: removes leading horizontal whitespace
    /// and consumes the first newline if present (matching Helm CLI behavior).
    /// </summary>
    private static string TrimLeadingForRightTrim(string content)
    {
        if (content.Length == 0)
            return content;

        var newStart = 0;
        while (newStart < content.Length && char.IsWhiteSpace(content[newStart]) && content[newStart] != '\n')
            newStart++;
        if (newStart < content.Length && content[newStart] == '\n')
            newStart++;
        return content[newStart..];
    }

    /// <summary>Returns true if the node has a left-trim marker on its opening delimiter.</summary>
    private static bool HasLeftTrim(TemplateNode node)
        => node switch
        {
            ActionNode a => a.LeftTrim,
            BlockNode b => b.LeftTrim,
            CommentNode c => c.LeftTrim,
            _ => false,
        };

    /// <summary>Returns true if the node has a right-trim marker on its closing delimiter.</summary>
    private static bool HasRightTrim(TemplateNode node)
        => node switch
        {
            ActionNode a => a.RightTrim,
            BlockNode b => b.EndRightTrim,
            CommentNode c => c.RightTrim,
            _ => false,
        };

    /// <summary>
    /// Executes a <c>range</c> body over a collection or map.
    /// Accepts <c>range EXPR</c>, <c>range $v := EXPR</c>, and
    /// <c>range $k, $v := EXPR</c>. Each iteration runs in a context whose
    /// <c>.</c> is the current element and whose variables are copies —
    /// Go's <c>range</c> does not leak loop variables into the outer scope.
    /// </summary>
    private string RenderRangeExpression(string expression, string body, TemplateContext context)
    {
        // Three forms, checked in this order:
        //   range $k, $v := EXPR — two vars: map gives key+value, slice gives index+element
        //   range $v := EXPR     — one var: map gives the value, slice gives the element
        //   range EXPR           — rebinds `.` only
        // Handle: range $k, $v := expr
        var assignIndex = expression.IndexOf(":=", StringComparison.Ordinal);
        if (assignIndex > 0)
        {
            var varPart = expression[..assignIndex].Trim();
            var exprPart = expression[(assignIndex + 2)..].Trim();
            var vars = varPart.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (vars.Length == 2)
            {
                var value = EvaluatePipeline(exprPart, context);
                if (value is IDictionary<string, object?> dict)
                {
                    var builder = new StringBuilder();
                    foreach (var kvp in dict)
                    {
                        // Map iteration: first variable gets the key, second the value,
                        // and dot is the value (Go's range-over-map convention).
                        var iterCtx = CreateRangeContext(context, kvp.Value);
                        iterCtx.Variables[vars[0]] = kvp.Key;
                        iterCtx.Variables[vars[1]] = kvp.Value;
                        builder.Append(RenderSection(body, iterCtx));
                    }
                    return builder.ToString();
                }

                if (value is IEnumerable<object?> items)
                {
                    var builder = new StringBuilder();
                    var index = 0;
                    foreach (var item in items)
                    {
                        // Slice iteration: first variable is the 0-based index,
                        // second is the element, matching Go's for-range.
                        var iterCtx = CreateRangeContext(context, item);
                        iterCtx.Variables[vars[0]] = index;
                        iterCtx.Variables[vars[1]] = item;
                        builder.Append(RenderSection(body, iterCtx));
                        index++;
                    }
                    return builder.ToString();
                }
            }
            else if (vars.Length == 1)
            {
                var value = EvaluatePipeline(exprPart, context);
                return RenderRangeWithVar(vars[0], value, body, context);
            }
        }

        // Simple range: range expr
        var conditionValue = EvaluatePipeline(expression, context);
        return RenderRange(conditionValue, body, context);
    }

    private string RenderRangeWithVar(string varName, object? value, string body, TemplateContext context)
    {
        if (value is IDictionary<string, object?> dict)
        {
            var builder = new StringBuilder();
            foreach (var kvp in dict)
            {
                // One-variable range over a map binds the VALUE (Go's for-range
                // with a single variable yields values, not keys); `.` is the value too.
                var iterCtx = CreateRangeContext(context, kvp.Value);
                iterCtx.Variables[varName] = kvp.Value;
                builder.Append(RenderSection(body, iterCtx));
            }
            return builder.ToString();
        }

        if (value is IEnumerable<object?> items)
        {
            var builder = new StringBuilder();
            foreach (var item in items)
            {
                var iterCtx = CreateRangeContext(context, item);
                iterCtx.Variables[varName] = item;
                builder.Append(RenderSection(body, iterCtx));
            }
            return builder.ToString();
        }

        return string.Empty;
    }

    private static TemplateContext CreateRangeContext(TemplateContext context, object? dot)
        => context with
        {
            Dot = dot,
            Variables = new Dictionary<string, object?>(context.Variables, StringComparer.Ordinal)
        };

    private string RenderRange(object? value, string body, TemplateContext context)
    {
        if (value is IDictionary<string, object?> dict)
        {
            var builder = new StringBuilder();
            foreach (var kvp in dict)
            {
                // Without an explicit variable, a map iteration sets dot to a
                // two-field dict so {{ .Key }} / {{ .Value }} work — Go templates
                // expose these as struct fields on the iteration value.
                var pair = new Dictionary<string, object?>(StringComparer.Ordinal) { ["Key"] = kvp.Key, ["Value"] = kvp.Value };
                builder.Append(RenderSection(body, context with { Dot = pair }));
            }
            return builder.ToString();
        }

        if (value is IEnumerable<object?> items)
        {
            var builder = new StringBuilder();
            foreach (var item in items)
                builder.Append(RenderSection(body, context with { Dot = item }));
            return builder.ToString();
        }

        return string.Empty;
    }

    /// <summary>
    /// Handles <c>$var := expr</c> / <c>$var = expr</c> actions. Both forms assign
    /// into the current scope's variables (Go's <c>=</c> requires prior declaration,
    /// but this renderer accepts either — Helm charts almost always use <c>:=</c>).
    /// Returns false when the expression is not a <c>$</c>-variable assignment.
    /// </summary>
    private bool TryAssignVariable(string expr, TemplateContext context, out string output)
    {
        output = string.Empty;
        var marker = expr.Contains(":=", StringComparison.Ordinal) ? ":=" : "=";
        var index = expr.IndexOf(marker, StringComparison.Ordinal);
        if (index <= 0)
            return false;

        var name = expr[..index].Trim();
        if (!name.StartsWith('$'))
            return false;

        var valueExpr = expr[(index + marker.Length)..].Trim();
        context.Variables[name] = EvaluatePipeline(valueExpr, context);
        return true;
    }

    /// <summary>
    /// Evaluates a Go pipeline: each stage receives the previous stage's result as
    /// its final argument (or as the implicit first value for single-arg functions).
    /// The value of the whole pipeline is the last stage's result.
    /// </summary>
    private object? EvaluatePipeline(string expression, TemplateContext context)
    {
        var parts = SplitPipeline(expression);
        object? value = null;
        for (var i = 0; i < parts.Count; i++)
        {
            // Parse numeric literals in the receiving helper's domain only. In
            // particular, 010 and "010" are distinct operands for Sprig floats.
            if (i == 0 && parts.Count > 1 && SprigFloat.IsLiteral(parts[0]))
            {
                var receiver = SplitArguments(parts[1]).FirstOrDefault();
                if (receiver is "seq" or "toStrings" or "mustSlice")
                {
                    value = SequenceFunctions.Literal(parts[0]);
                    continue;
                }
                if (receiver is "all" or "any" || SprigFloat.IsHelper(receiver))
                {
                    value = SprigFloat.Literal(parts[0]);
                    continue;
                }
            }
            value = i == 0
                ? EvaluateExpression(parts[i], context, null, hasPipelineValue: false)
                : EvaluateExpression(parts[i], context, value, hasPipelineValue: true, pipelineSource: parts[i - 1]);
        }

        return value;
    }

    /// <summary>
    /// Dispatches one pipeline stage to the matching template function. Unknown
    /// function names throw <see cref="UnsupportedTemplateFeatureException"/> so
    /// Render() can collect them per-template rather than aborting the chart.
    /// </summary>
    private object? EvaluateExpression(
        string expression,
        TemplateContext context,
        object? pipelineValue,
        bool hasPipelineValue,
        string? pipelineSource = null)
    {
        expression = expression.Trim();
        if (expression.Length == 0)
            return pipelineValue;

        var tokens = SplitArguments(expression);
        if (tokens.Count == 0)
            return pipelineValue;

        var head = tokens[0];
        if (head.StartsWith(".Files.", StringComparison.Ordinal))
            return EvaluateFilesMethod(head, tokens, context);
        if (TryDispatchApiVersionsHas(head, tokens, context, pipelineValue, hasPipelineValue, out var methodResult))
            return methodResult;

        return head switch
        {
            // Template inclusion. `include` and `template` share one implementation:
            // the optional second argument rebinds the nested render's dot.
            "include" => IncludeTemplate(tokens, context),
            "template" => IncludeTemplate(tokens, context),

            // Default / required / tpl. These take the raw token list because the
            // piped value is the subject/fallback rather than a leading positional
            // argument — they resolve their own arguments against that rule.
            "default" => CoreFunctions.Default(tokens, context, pipelineValue, this),
            "required" => CoreFunctions.Required(tokens, context, pipelineValue, this),
            "tpl" => CoreFunctions.Tpl(tokens, context, pipelineValue, this),
            "fail" => CoreFunctions.FnFail(tokens, context, pipelineValue, this),

            // String functions
            "quote" => StringHelpers.Quote(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "squote" => StringFunctions.Squote(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "cat" => CoreFunctions.Cat(tokens, context, pipelineValue, this),
            "indent" => StringHelpers.Indent(TypeConverters.ToTemplateString(pipelineValue), GetInt(tokens, 1, context), false),
            "nindent" => StringHelpers.Indent(TypeConverters.ToTemplateString(pipelineValue), GetInt(tokens, 1, context), true),
            "replace" => CoreFunctions.Replace(tokens, context, pipelineValue, this),
            "plural" => TextFunctions.Plural(tokens, context, pipelineValue, this),
            "snakecase" => StringFunctions.Snakecase(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "camelcase" => StringFunctions.Camelcase(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "kebabcase" => StringFunctions.Kebabcase(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "wrap" => TextFunctions.Wrap(tokens, context, pipelineValue, this),
            "wrapWith" => TextFunctions.WrapWith(tokens, context, pipelineValue, this),
            "initials" => StringFunctions.Initials(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "abbrev" => TextFunctions.Abbrev(tokens, context, pipelineValue, this),
            "abbrevboth" or "splitn" => BoundedText.Evaluate(tokens, context, pipelineValue, hasPipelineValue, this),
            "trunc" => CoreFunctions.Trunc(tokens, context, pipelineValue, this),
            "untitle" => TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)).ToLowerInvariant(),
            "title" => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "upper" => TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)).ToUpperInvariant(),
            "lower" => TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)).ToLowerInvariant(),
            "trim" => TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)).Trim(),
            "trimAll" => TextFunctions.TrimAll(tokens, context, pipelineValue, this),
            "trimSuffix" => CoreFunctions.TrimSuffix(tokens, context, pipelineValue, this),
            "trimPrefix" => CoreFunctions.TrimPrefix(tokens, context, pipelineValue, this),
            "contains" => CoreFunctions.Contains(tokens, context, pipelineValue, this),
            "hasPrefix" => TextFunctions.HasPrefix(tokens, context, pipelineValue, this),
            "hasSuffix" => TextFunctions.HasSuffix(tokens, context, pipelineValue, this),
            "repeat" => TextFunctions.Repeat(tokens, context, pipelineValue, this),
            "substr" => TextFunctions.Substr(tokens, context, pipelineValue, this),
            "toString" => TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "atoi" => int.TryParse(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)), out var ai) ? ai : 0,
            "nospace" => StringFunctions.Nospace(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "swapcase" => StringFunctions.Swapcase(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "shuffle" => StringFunctions.Shuffle(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "urlParse" => UrlFunctions.Parse(ResolveUrlArgument(tokens, context, pipelineValue, hasPipelineValue)),
            "urlJoin" => UrlFunctions.Join(ResolveUrlArgument(tokens, context, pipelineValue, hasPipelineValue)),
            "regexQuoteMeta" or "mustRegexFind" or "mustRegexFindAll" or "mustRegexMatch" or
            "mustRegexReplaceAll" or "mustRegexSplit" =>
                StrictRegex.Evaluate(tokens, context, pipelineValue, pipelineSource, this),

            // Sprig regex forms are `fn PATTERN INPUT …`: the pattern is the first
            // explicit argument and the subject comes from the pipeline (or the
            // next argument), so the calls below pass the subject before the pattern.
            "regexFind" => StringFunctions.RegexFind(
                TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(2), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "regexFindAll" => StringFunctions.RegexFindAll(
                TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(2), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "regexMatch" => StringFunctions.RegexMatch(
                TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(2), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            // Sprig: regexReplaceAll PATTERN INPUT REPLACEMENT
            "regexReplaceAll" => StringFunctions.RegexReplaceAll(
                TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(2), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(pipelineValue != null ? 2 : 3), context))),
            "regexReplaceAllLiteral" => StringFunctions.RegexReplaceAllLiteral(
                TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(2), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(pipelineValue != null ? 2 : 3), context))),
            "mustRegexReplaceAllLiteral" => StringFunctions.RegexReplaceAllLiteral(
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(2), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context)),
                TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(3), context))),
            "regexSplit" => StringFunctions.RegexSplit(
                TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(2), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "printf" => CoreFunctions.Printf(tokens, context, this),
            "println" => PrintArgs(tokens, context, pipelineValue, newline: true),
            "print" => PrintArgs(tokens, context, pipelineValue),

            // Math functions. add/sub/mul/div/mod left-fold their arguments through
            // the operator; a piped value is inserted as the first (leftmost) operand.
            "add" => FoldMathArgs(tokens, context, pipelineValue, "+"),
            "add1" => Add1(tokens, context, pipelineValue, hasPipelineValue),
            "sub" => FoldMathArgs(tokens, context, pipelineValue, "-"),
            "mul" => FoldMathArgs(tokens, context, pipelineValue, "*"),
            "div" => FoldMathArgs(tokens, context, pipelineValue, "/"),
            "mod" => FoldMathArgs(tokens, context, pipelineValue, "%"),
            "add1f" or "addf" or "subf" or "mulf" or "divf" or "maxf" or "minf" =>
                SprigFloat.Evaluate(tokens, context, pipelineValue, pipelineSource, this),
            "biggest" => Biggest(tokens, context, pipelineValue, pipelineSource),
            "max" => MathFunctions.MathMax(ResolveIntegerMathList(tokens, context, pipelineValue)),
            "min" => MathFunctions.MathMin(ResolveIntegerMathList(tokens, context, pipelineValue)),
            "ceil" => MathFunctions.Ceil(ResolveDoubleArg(tokens, context, pipelineValue, 1)),
            "floor" => MathFunctions.Floor(ResolveDoubleArg(tokens, context, pipelineValue, 1)),
            "round" => MathFunctions.Round(ResolveDoubleArg(tokens, context, pipelineValue, 1),
                tokens.Count > 2 ? (int)TypeConverters.ToLong(EvaluateToken(tokens.ElementAtOrDefault(2), context)) : 0),
            "int64" => SprigInteger.ToInt64(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "int" => CastInt(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context), context),
            "float64" => TypeConverters.ToDouble(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),

            // Date/time functions
            "now" => DateTimeOffset.UtcNow,
            "toDate" or "mustToDate" or "htmlDate" or "htmlDateInZone" or "ago" or
            "dateModify" or "date_modify" or "mustDateModify" or "must_date_modify" or "date_in_zone" =>
                EvaluateDate(tokens, context, pipelineValue, hasPipelineValue),
            "date" => DateTimeFunctions.Format(
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context)),
                pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(2), context)),
            "dateInZone" => DateTimeFunctions.FormatInZone(
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context)),
                EvaluateToken(tokens.ElementAtOrDefault(2), context),
                pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(3), context)),
            "duration" => DateTimeFunctions.Duration(
                TypeConverters.ToLong(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "durationRound" => DateTimeFunctions.DurationRound(
                TypeConverters.ToLong(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "unixEpoch" => DateTimeFunctions.UnixEpoch(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),

            // Crypto / random functions
            "sha256sum" => StringHelpers.Sha256Sum(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "sha512sum" => EncodingHelpers.Sha512Sum(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "sha1sum" => EncodingHelpers.Sha1Sum(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "adler32sum" => EncodingHelpers.Adler32Sum(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "bcrypt" => EncodingHelpers.BCryptHash(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "uuidv4" => EncodingHelpers.UuidV4(),
            "randAlphaNum" => TextFunctions.RandString(tokens, context, "alphanum", this),
            "randAlpha" => TextFunctions.RandString(tokens, context, "alpha", this),
            "randNumeric" => TextFunctions.RandString(tokens, context, "numeric", this),
            "randAscii" => TextFunctions.RandString(tokens, context, "ascii", this),
            "randInt" => TextFunctions.RandInt(tokens, context, this),
            "genPrivateKey" => TextFunctions.GenPrivateKey(tokens, context, this),

            // Encoding functions
            "b64enc" => EncodingHelpers.Base64Encode(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "b64dec" => Encoding.UTF8.GetString(Convert.FromBase64String(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)))),
            "b32enc" => EncodingHelpers.Base32Encode(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "b32dec" => EncodingHelpers.Base32Decode(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),

            // Path functions
            "osBase" or "osClean" or "osDir" or "osExt" or "osIsAbs" =>
                OsPath.Evaluate(tokens, context, pipelineValue, pipelineSource, this),
            "dir" => Path.GetDirectoryName(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))) ?? string.Empty,
            "base" => Path.GetFileName(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "ext" => Path.GetExtension(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "clean" => Path.GetFullPath(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "isAbs" => Path.IsPathRooted(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),

            // Semantic versioning
            "semver" => TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "semverCompare" => SemverFunctions.Satisfies(
                TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(2), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context))),

            // Type / reflection
            "typeOf" => TypeFunctions.TypeOf(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "typeIs" => TypeFunctions.TypeIs(tokens, context, pipelineValue),
            "typeIsLike" => TypeFunctions.TypeIsLike(tokens, context, pipelineValue),
            "kindOf" => TypeFunctions.KindOf(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "kindIs" => TypeFunctions.KindIs(tokens, context, pipelineValue),
            "deepEqual" => TypeFunctions.DeepEquals(
                pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context),
                EvaluateToken(tokens.ElementAtOrDefault(2), context)),

            // List functions
            "list" => tokens.Skip(1).Select(t => EvaluateToken(t, context)).ToList(),
            "tuple" => tokens.Skip(1).Select(t => EvaluateToken(t, context)).ToList(),
            "chunk" or "mustChunk" or "mustFirst" or "mustInitial" or "mustLast" or "mustRest" or "mustSlice"
                => StrictCollections.Evaluate(tokens, context, pipelineValue, pipelineSource, this),
            "first" => CollectionsHelpers.First(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "last" => CollectionsHelpers.Last(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "rest" => CollectionsHelpers.Rest(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "initial" => CollectionsHelpers.Initial(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "prepend" => CoreFunctions.Prepend(tokens, context, pipelineValue, this),
            "append" => CoreFunctions.Append(tokens, context, pipelineValue, this),
            "mustAppend" => CoreFunctions.Append(tokens, context, pipelineValue, this),
            "join" => CollectionsHelpers.Join(
                pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(2), context),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            // Sprig: split returns dict {_0, _1, …}; splitList returns list
            "split" => CollectionsHelpers.Split(
                TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(2), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "splitList" => CollectionsHelpers.SplitList(
                TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(2), context)),
                TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "slice" => CollectionsHelpers.Slice(
                pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context),
                (int)TypeConverters.ToLong(EvaluateToken(tokens.ElementAtOrDefault(pipelineValue != null ? 1 : 2), context)),
                tokens.Count > (pipelineValue != null ? 2 : 3)
                    ? (int)TypeConverters.ToLong(EvaluateToken(tokens.ElementAtOrDefault(pipelineValue != null ? 2 : 3), context))
                    : null),
            "seq" or "toStrings" => SequenceFunctions.Evaluate(tokens, context, pipelineValue, pipelineSource, this),
            "until" => TextFunctions.Until(
                (int)TypeConverters.ToLong(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "untilStep" => ResolveUntilStep(tokens, context, pipelineValue),
            "reverse" => CollectionsHelpers.Reverse(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "mustReverse" => CollectionsHelpers.MustReverse(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "sortAlpha" => CollectionsHelpers.SortAlpha(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "mustSortAlpha" => CollectionsHelpers.MustSortAlpha(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "compact" => CollectionsHelpers.Compact(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "mustCompact" => CollectionsHelpers.MustCompact(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "uniq" => CollectionsHelpers.Uniq(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "mustUniq" => CollectionsHelpers.MustUniq(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "without" => CoreFunctions.Without(tokens, context, pipelineValue, this),
            "mustWithout" => CoreFunctions.Without(tokens, context, pipelineValue, this),
            "has" => CoreFunctions.Has(tokens, context, pipelineValue, this),
            "mustHas" => CoreFunctions.Has(tokens, context, pipelineValue, this),
            "concat" => CoreFunctions.Concat(tokens, context, pipelineValue, this),
            "mustPrepend" => CoreFunctions.Prepend(tokens, context, pipelineValue, this),

            // Dict functions
            "dict" => DictFunctions.Dict(tokens, context, this),
            "get" => DictFunctions.Get(tokens, context, pipelineValue, this),
            "set" => DictFunctions.Set(tokens, context, pipelineValue, this),
            "unset" => DictFunctions.Unset(tokens, context, pipelineValue, this),
            "hasKey" => DictFunctions.HasKey(tokens, context, pipelineValue, this),
            "keys" => CollectionsHelpers.Keys(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "values" => CollectionsHelpers.Values(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "merge" => DictFunctions.MergeDicts(tokens, context, this),
            "mustMerge" => DictFunctions.MergeDicts(tokens, context, this),
            "mergeOverwrite" => CollectionsHelpers.MergeOverwrite(
                EvaluateFunctionArguments(tokens, context, pipelineValue)),
            "mustMergeOverwrite" => CollectionsHelpers.MergeOverwrite(
                EvaluateFunctionArguments(tokens, context, pipelineValue)),
            "deepCopy" => CollectionsHelpers.DeepCopy(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "mustDeepCopy" => CollectionsHelpers.DeepCopy(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "toDecimal" => SerializationFunctions.ToDecimal(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "toRawJson" => SerializationFunctions.ToRawJson(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "pick" => DictFunctions.Pick(tokens, context, pipelineValue, this),
            "omit" => DictFunctions.Omit(tokens, context, pipelineValue, this),
            "pluck" => DictFunctions.Pluck(tokens, context, pipelineValue, this),
            "dig" => DictFunctions.Dig(tokens, context, pipelineValue, this),

            // Index (list/dict access)
            "index" => DictFunctions.Index(tokens, context, pipelineValue, this),

            // Ternary / coalesce / logic
            "ternary" => CoreFunctions.Ternary(tokens, context, pipelineValue, this),
            "coalesce" => tokens.Skip(1).Select(t => EvaluateToken(t, context)).FirstOrDefault(TypeConverters.IsTruthy),
            "empty" => !TypeConverters.IsTruthy(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "not" => !TypeConverters.IsTruthy(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "all" or "any" => EvaluateAllAny(tokens, context, pipelineValue, pipelineSource),
            "and" => tokens.Skip(1).All(t => TypeConverters.IsTruthy(EvaluateToken(t, context))),
            "or" => tokens.Skip(1).Any(t => TypeConverters.IsTruthy(EvaluateToken(t, context))),

            // Comparison
            "eq" => CoreFunctions.Eq(tokens, context, pipelineValue, this),
            "ne" => !TypeConverters.IsTruthy(CoreFunctions.Eq(tokens, context, pipelineValue, this)),
            "lt" => CoreFunctions.CompareOp(tokens, context, pipelineValue, (a, _) => a < 0, this),
            "gt" => CoreFunctions.CompareOp(tokens, context, pipelineValue, (a, _) => a > 0, this),
            "le" => CoreFunctions.CompareOp(tokens, context, pipelineValue, (a, _) => a <= 0, this),
            "ge" => CoreFunctions.CompareOp(tokens, context, pipelineValue, (a, _) => a >= 0, this),

            // JSON / YAML / TOML
            "fromToml" or "toToml" or "fromJsonArray" or "fromYamlArray" or "mustFromJson" or "mustToPrettyJson" or "mustToRawJson"
                => EvaluateSerialization(tokens, context, pipelineValue, hasPipelineValue),
            "toJson" => SerializationFunctions.ToJson(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "mustToJson" => SerializationFunctions.ToJson(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "fromJson" => SerializationFunctions.FromJson(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),
            "toPrettyJson" => SerializationFunctions.ToPrettyJson(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),
            "toYaml" => HelmYaml.Serialize(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)).TrimEnd(),
            "toYamlPretty" => ToYamlPretty(tokens, context, pipelineValue, hasPipelineValue),
            "fromYaml" => HelmYaml.DeserializeDictionary(TypeConverters.ToTemplateString(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context))),

            // Lookup
            "lookup" => DictFunctions.Lookup(tokens, context, this),

            // Len
            "len" => TypeFunctions.GetLength(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(1), context)),

            _ => pipelineValue is not null && tokens.Count == 1
                ? ApplySimpleFunction(head, pipelineValue)
                : tokens.Count > 1
                    ? throw new UnsupportedTemplateFeatureException($"Helm template function '{head}' is not supported by the managed renderer.")
                    : IsResolvableTokenExpression(expression)
                        ? EvaluateToken(expression, context)
                        : throw new UnsupportedTemplateFeatureException($"Helm template function '{head}' is not supported by the managed renderer.")
        };
    }

    private static object CastInt(object? operand, TemplateContext context)
    {
        var result = SprigInteger.ToInt(operand);
        if (result is long) context.WideIntCasts.Add(result, null);
        return result;
    }

    private object EvaluateDate(IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue, bool hasPipelineValue)
    {
        var function = tokens[0];
        var expected = function switch { "ago" or "htmlDate" => 1, "date_in_zone" => 3, _ => 2 };
        var count = tokens.Count - 1 + (hasPipelineValue ? 1 : 0);
        if (count != expected)
            throw new InvalidOperationException($"wrong number of args for {function}: want {expected} got {count}");

        object? Argument(int index) => index == tokens.Count ? pipelineValue
            : tokens[index] == "now" ? DateTimeOffset.UtcNow : EvaluateToken(tokens[index], context);
        static string Text(object? value) => value as string
            ?? throw new InvalidOperationException("wrong type for value; expected string");

        var first = Argument(1);
        return function switch
        {
            "htmlDate" => TemplateDate.HtmlDate(first, "Local"),
            "htmlDateInZone" => TemplateDate.HtmlDate(first, Text(Argument(2))),
            "ago" => TemplateDate.Ago(first, DateTimeOffset.UtcNow),
            "date_in_zone" => TemplateDate.FormatInZone(Text(first), Argument(2), Text(Argument(3))),
            "dateModify" or "date_modify" or "mustDateModify" or "must_date_modify" =>
                TemplateDate.Modify(function, Text(first), Argument(2)),
            _ => GoDateLayout.Parse(Text(first), Text(Argument(2)), function == "mustToDate")
        };
    }

    private object? ResolveUrlArgument(IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue, bool hasPipelineValue)
    {
        if (tokens.Count - 1 + (hasPipelineValue ? 1 : 0) != 1)
            throw new InvalidOperationException($"wrong number of args for {tokens[0]}: want 1");
        return hasPipelineValue ? pipelineValue : EvaluateToken(tokens[1], context);
    }

    private object? EvaluateSerialization(
        IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue, bool hasPipelineValue)
    {
        var function = tokens[0];
        var count = tokens.Count - 1 + (hasPipelineValue ? 1 : 0);
        if (count != 1)
            throw new InvalidOperationException($"wrong number of args for {function}: want 1 got {count}");

        // A missing value still occupies a pipeline argument. Evaluate before decoding:
        // only parse failures, not upstream template errors, become diagnostic lists.
        var value = hasPipelineValue ? pipelineValue : EvaluateToken(tokens[1], context);
        if (function == "toToml") return TemplateTomlWriter.Encode(value);
        if (function is "mustToPrettyJson" or "mustToRawJson")
            return MustJson.Encode(function, value);
        if (!hasPipelineValue && tokens[1] == "nil")
            throw new InvalidOperationException("cannot assign nil to string");
        return TemplateData.Decode(function, value);
    }

    private string ToYamlPretty(
        IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue, bool hasPipelineValue)
    {
        var count = tokens.Count - 1 + (hasPipelineValue ? 1 : 0);
        if (count != 1)
            throw new InvalidOperationException($"wrong number of args for toYamlPretty: want 1 got {count}");
        return PrettyYaml.Serialize(hasPipelineValue ? pipelineValue : EvaluateToken(tokens[1], context));
    }

    private bool EvaluateAllAny(
        IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue, string? pipelineSource)
    {
        // These are ordinary Sprig functions, not the short-circuiting Go built-ins.
        // Evaluate every argument first: a later call can fail or mutate an earlier map.
        var values = new object?[tokens.Count - 1 + (pipelineSource is null ? 0 : 1)];
        if (pipelineSource is not null)
        {
            RejectNilCommand(pipelineSource);
            values[^1] = pipelineValue; // A missing key still supplies one empty operand.
        }
        for (var i = 1; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token[0] == '(') RejectNilCommand(token);
            // Resolve bare zero-argument calls (e.g. list), not just literal and path tokens.
            values[i - 1] = SprigFloat.IsLiteral(token)
                ? SprigFloat.Literal(token)
                : EvaluateExpression(token, context, null, hasPipelineValue: false);
        }
        return tokens[0] == "all" ? values.All(Nonempty) : values.Any(Nonempty);

        static bool Nonempty(object? value) => value switch
        {
            // Sprig checks length, not the content of a string or its elements.
            string text => text.Length != 0,
            UrlByteString raw => raw.Bytes.Length != 0,
            TemplateFiles files => files.HasEntries,
            System.Collections.ICollection items => items.Count != 0,
            System.Collections.IEnumerable items => items.Cast<object?>().Any(),
            _ => TypeConverters.IsTruthy(value)
        };

        static void RejectNilCommand(string command)
        {
            // nil is a valid argument but cannot be executed as a pipeline stage.
            var text = command.AsSpan();
            while (text.Length > 1 && text[0] == '(' && text[^1] == ')')
                text = text[1..^1].Trim();
            if (text.SequenceEqual("nil")) throw new InvalidOperationException("nil is not a command");
        }
    }

    private List<object?> EvaluateFunctionArguments(
        IReadOnlyList<string> tokens,
        TemplateContext context,
        object? pipelineValue)
    {
        var args = tokens.Skip(1).Select(token => EvaluateToken(token, context)).ToList();
        // Pipeline value is the LAST argument for these helpers (Go appends the
        // piped value after the explicit arguments).
        if (pipelineValue is not null)
            args.Add(pipelineValue);
        return args;
    }

    /// <summary>
    /// True when an unrecognized expression is a literal/path token that can be
    /// evaluated as a value (quoted string, number, boolean, nil, dot path, or
    /// parenthesized expression) rather than an unsupported function call.
    /// </summary>
    private static bool IsResolvableTokenExpression(string expression)
    {
        var token = expression.Trim();
        if (token.Length == 0)
            return true;
        if (token is "true" or "false" or "nil")
            return true;
        if (token.StartsWith('"') || token.StartsWith('\'') || token.StartsWith('`') || token.StartsWith('.') || token.StartsWith('$') || token.StartsWith('('))
            return true;
        return long.TryParse(token, out _) ||
               double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
    }

    /// <summary>
    /// Renders a named template via <c>include</c>/<c>template</c>. The optional
    /// second argument becomes the nested render's dot context. Return the rendered
    /// buffer verbatim: trim markers affect source text, not generated output.
    /// </summary>
    private object IncludeTemplate(IReadOnlyList<string> tokens, TemplateContext context)
    {
        var name = TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context));
        if (!_definedTemplates.TryGetValue(name, out var body))
            throw new UnsupportedTemplateFeatureException($"Included template '{name}' was not found.");

        try
        {
            var child = CreateTemplateInvocationContext(tokens, context);
            return RenderDocument(ParseIncludedTemplate(body), child);
        }
        catch (TemplateParseException)
        {
            // Preserve the exception type so the per-template error collection
            // in Render() can catch and collect it, rather than aborting the
            // entire chart render. See #63.
            throw;
        }
        catch (UnsupportedTemplateFeatureException)
        {
            // Likewise: unsupported renderer features are collected per-template
            // in Render() for engine-level gaps.
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Error rendering included template '{name}': {ex.Message}", ex);
        }
    }

    private static TemplateDocumentNode ParseIncludedTemplate(string body)
    {
        // A helper may contain indented control flow. Apply each marker once to the
        // adjacent literal before evaluating branches, never to another action's result.
        var tokens = new TemplateTokenizer(body).TokenizeFlat().ToArray();
        for (var i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            if (token.Kind == TokenKind.LeftDelim && token.LeftTrim &&
                i > 0 && tokens[i - 1] is { Kind: TokenKind.Text } before)
                before.Value = before.Value.TrimEnd(TemplateWhitespace);
            if (token.Kind == TokenKind.RightDelim && token.RightTrim &&
                i + 1 < tokens.Length && tokens[i + 1] is { Kind: TokenKind.Text } after)
                after.Value = after.Value.TrimStart(TemplateWhitespace);
            token.LeftTrim = token.RightTrim = false;
        }

        return new TemplateParser(tokens).Parse();
    }

    private TemplateContext CreateTemplateInvocationContext(IReadOnlyList<string> tokens, TemplateContext context)
    {
        // No second argument: the caller's context (including `.`) is reused as-is.
        if (tokens.Count <= 2)
            return context;

        // Second argument rebinds `.` for the nested render. Variables are copied
        // so `$x :=` inside the included body cannot leak back into the caller.
        return context with
        {
            Dot = EvaluateToken(tokens[2], context),
            Variables = new Dictionary<string, object?>(context.Variables, StringComparer.Ordinal)
        };
    }

    /// <summary>
    /// Applies a single-argument function when the value arrives via the pipeline
    /// and no explicit arguments are present (e.g. <c>.Name | quote</c>). This is the
    /// pipeline-only fast path; the main dispatch handles the positional form.
    /// </summary>
    private object? ApplySimpleFunction(string function, object? value)
    {
        return function switch
        {
            "quote" => StringHelpers.Quote(value),
            "squote" => StringFunctions.Squote(value),
            "toYaml" => HelmYaml.Serialize(value).TrimEnd(),
            "toJson" => SerializationFunctions.ToJson(value),
            "mustToJson" => SerializationFunctions.ToJson(value),
            "lower" => TypeConverters.ToTemplateString(value).ToLowerInvariant(),
            "upper" => TypeConverters.ToTemplateString(value).ToUpperInvariant(),
            "b64enc" => EncodingHelpers.Base64Encode(value),
            "b64dec" => Encoding.UTF8.GetString(Convert.FromBase64String(TypeConverters.ToTemplateString(value))),
            "trim" => TypeConverters.ToTemplateString(value).Trim(),
            "sha256sum" => StringHelpers.Sha256Sum(TypeConverters.ToTemplateString(value)),
            "sha512sum" => EncodingHelpers.Sha512Sum(TypeConverters.ToTemplateString(value)),
            "sha1sum" => EncodingHelpers.Sha1Sum(TypeConverters.ToTemplateString(value)),
            "not" => !TypeConverters.IsTruthy(value),
            "empty" => !TypeConverters.IsTruthy(value),
            "len" => TypeFunctions.GetLength(value),
            "keys" => CollectionsHelpers.Keys(value),
            "values" => CollectionsHelpers.Values(value),
            "first" => CollectionsHelpers.First(value),
            "last" => CollectionsHelpers.Last(value),
            "rest" => CollectionsHelpers.Rest(value),
            "initial" => CollectionsHelpers.Initial(value),
            "reverse" => CollectionsHelpers.Reverse(value),
            "mustReverse" => CollectionsHelpers.MustReverse(value),
            "sortAlpha" => CollectionsHelpers.SortAlpha(value),
            "mustSortAlpha" => CollectionsHelpers.MustSortAlpha(value),
            "compact" => CollectionsHelpers.Compact(value),
            "mustCompact" => CollectionsHelpers.MustCompact(value),
            "uniq" => CollectionsHelpers.Uniq(value),
            "mustUniq" => CollectionsHelpers.MustUniq(value),
            "deepCopy" => CollectionsHelpers.DeepCopy(value),
            "mustDeepCopy" => CollectionsHelpers.DeepCopy(value),
            "nospace" => StringFunctions.Nospace(TypeConverters.ToTemplateString(value)),
            "swapcase" => StringFunctions.Swapcase(TypeConverters.ToTemplateString(value)),
            "shuffle" => StringFunctions.Shuffle(TypeConverters.ToTemplateString(value)),
            "uuidv4" => EncodingHelpers.UuidV4(),
            "toDecimal" => SerializationFunctions.ToDecimal(value),
            "toRawJson" => SerializationFunctions.ToRawJson(value),
            "typeOf" => TypeFunctions.TypeOf(value),
            "kindOf" => TypeFunctions.KindOf(value),
            "toString" => TypeConverters.ToTemplateString(value),
            "int64" => SprigInteger.ToInt64(value),
            "int" => SprigInteger.ToInt(value),
            "float64" => TypeConverters.ToDouble(value),
            "title" => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(TypeConverters.ToTemplateString(value)),
            "untitle" => TypeConverters.ToTemplateString(value).ToLowerInvariant(),
            "snakecase" => StringFunctions.Snakecase(TypeConverters.ToTemplateString(value)),
            "camelcase" => StringFunctions.Camelcase(TypeConverters.ToTemplateString(value)),
            "kebabcase" => StringFunctions.Kebabcase(TypeConverters.ToTemplateString(value)),
            "print" => TypeConverters.ToTemplateString(value),
            "tuple" => value,
            _ => throw new UnsupportedTemplateFeatureException($"Helm template function '{function}' is not supported by the managed renderer.")
        };
    }

    // Go fmt.Sprint spacing: adjacent strings concatenate without spaces;
    // non-string operands get spaces between them. Pipeline value is LAST.
    // e.g. {{ print .Release.Name "-svc" }} → "rel-svc" (string+string)
    // e.g. {{ print 1 2 }} → "1 2" (non-string+non-string)
    private string PrintArgs(IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue, bool newline = false)
    {
        var values = new List<object?>();
        foreach (var t in tokens.Skip(1))
            values.Add(EvaluateToken(t, context));
        if (pipelineValue != null)
            values.Add(pipelineValue);

        if (values.Count == 0)
            return newline ? "\n" : string.Empty;

        var sb = new StringBuilder();
        sb.Append(TypeConverters.ToTemplateString(values[0]));
        for (var i = 1; i < values.Count; i++)
        {
            var prevIsString = values[i - 1] is string;
            var currIsString = values[i] is string;
            if (!prevIsString && !currIsString)
                sb.Append(' ');
            sb.Append(TypeConverters.ToTemplateString(values[i]));
        }
        if (newline) sb.Append('\n');
        return sb.ToString();
    }

    /// <summary>
    /// Evaluates a single expression token: string literals (with quote unescaping),
    /// <c>(parenthesized)</c> sub-expressions, <c>.</c>/<c>$</c> paths, boolean/nil
    /// keywords, numbers, and <c>$variable</c> references.
    /// Unrecognized bare words are returned as strings — Go would treat them as
    /// function names, so this is a deliberate lenient fallback for value-like tokens.
    /// Missing map keys yield null rather than an error (Go's missing-key behavior).
    /// </summary>
    private object? EvaluateToken(string? token, TemplateContext context)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        token = token.Trim();
        if (token.StartsWith('"') && token.EndsWith('"'))
            return StringHelpers.Unquote(token);
        if (token.StartsWith('\'') && token.EndsWith('\''))
            return token[1..^1];
        if (token.StartsWith('`') && token.EndsWith('`'))
            return token[1..^1].Replace("\r", string.Empty, StringComparison.Ordinal);
        if (token.StartsWith('('))
        {
            var depth = 0;
            var quote = '\0';
            var escaped = false;
            for (var i = 0; i < token.Length; i++)
            {
                var ch = token[i];
                if (quote != '\0')
                {
                    if (escaped) escaped = false;
                    else if (ch == '\\' && quote != '`') escaped = true;
                    else if (ch == quote) quote = '\0';
                    continue;
                }
                if (ch is '"' or '\'' or '`') quote = ch;
                else if (ch == '(') depth++;
                else if (ch == ')' && --depth == 0)
                {
                    var value = EvaluatePipeline(token[1..i].Trim(), context);
                    if (i == token.Length - 1) return value;
                    if (token[i + 1] == '.') return ResolveMembers(value, token[(i + 2)..]);
                    break;
                }
            }
        }
        // Path resolution order: bare `.` is the current dot; `$` is the root
        // object; `$.x` is rewritten to a root path; `$name` goes through the
        // scoped variable table (missing → null); `.x` tries the well-known root
        // names first, then fields of the current dot.
        if (token == ".")
            return context.Dot;
        if (token == "true") return true;
        if (token == "false") return false;
        if (token == "nil") return null;
        // A bare zero-argument function in an argument position is evaluated by Go templates.
        if (token == "now") return DateTimeOffset.UtcNow;
        if (token is "chunk" or "mustChunk" or "mustFirst" or "mustInitial" or "mustLast" or "mustRest" or "mustSlice")
            return StrictCollections.Evaluate([token], context, null, null, this);
        if (token is "seq" or "toStrings") return SequenceFunctions.Evaluate([token], context, null, null, this);
        if (token is "all" or "any") return EvaluateAllAny([token], context, null, null);
        if (SprigFloat.IsHelper(token)) return SprigFloat.Evaluate([token], context, null, null, this);
        if (token is "osBase" or "osClean" or "osDir" or "osExt" or "osIsAbs")
            return OsPath.Evaluate([token], context, null, null, this);
        if (token == "dict") return new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (long.TryParse(token, out var l))
        {
            // Retain the existing boxed long for equality and conversion. Its identity
            // travels through assignments and collections, but not an int64 cast.
            object literal = l;
            context.IntegerLiterals.Add(literal, null);
            return literal;
        }
        if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
        if (token == "$")
            return CreateRootDot(context);
        if (token.StartsWith("$.", StringComparison.Ordinal))
            return ResolvePath("." + token[2..], context);
        if (token.StartsWith('$'))
            return ResolveVariable(token, context);
        if (token.StartsWith('.'))
            return ResolvePath(token, context);

        return token;
    }

    /// <summary>
    /// Builds the full root dictionary for <c>$</c> lookups, matching Helm's
    /// top-level template object ($.Values, $.Release, $.Chart, $.Capabilities,
    /// $.Files, $.Template).
    /// </summary>
    private static Dictionary<string, object?> CreateRootDot(TemplateContext context)
        => new(StringComparer.Ordinal)
        {
            ["Values"] = context.Values,
            ["Release"] = BuildReleaseDict(context),
            ["Chart"] = BuildChartDict(context),
            ["Capabilities"] = new Dictionary<string, object?>
            {
                ["KubeVersion"] = ToTemplateKubeVersion(context.KubeVersion),
                ["APIVersions"] = context.ApiVersions ?? GetDefaultApiVersions(context.KubeVersion),
                ["HelmVersion"] = BuildHelmVersionDict()
            },
            ["Files"] = new TemplateFiles(context.Chart.Files),
            ["Subcharts"] = BuildSubchartsDict(context),
            ["Template"] = new Dictionary<string, object?>
            {
                ["Name"] = $"{context.TemplateChartPath ?? context.Chart.Name}/{context.CurrentTemplatePath}",
                ["BasePath"] = $"{context.TemplateChartPath ?? context.Chart.Name}/templates"
            }
        };

    /// <summary>
    /// Resolves a dotted path starting with a root name (<c>.Values.x</c>,
    /// <c>.Release.Name</c>, …) or a bare member of dot (<c>.metadata.name</c>).
    /// Recognized roots are materialized on demand so templates see fresh objects;
    /// anything else is looked up as a field of the current dot.
    /// </summary>
    private object? ResolvePath(string token, TemplateContext context)
    {
        var parts = token.TrimStart('.').Split('.', StringSplitOptions.RemoveEmptyEntries);
        object? current = parts.FirstOrDefault() switch
        {
            "Values" => context.Values,
            "Chart" => BuildChartDict(context),
            "Release" => BuildReleaseDict(context),
            "Capabilities" => new Dictionary<string, object?>
            {
                ["KubeVersion"] = ToTemplateKubeVersion(context.KubeVersion),
                ["APIVersions"] = context.ApiVersions ?? GetDefaultApiVersions(context.KubeVersion),
                ["HelmVersion"] = BuildHelmVersionDict()
            },
            "Files" => new TemplateFiles(context.Chart.Files),
            "Subcharts" => BuildSubchartsDict(context),
            "Template" => new Dictionary<string, object?>
            {
                ["Name"] = $"{context.TemplateChartPath ?? context.Chart.Name}/{context.CurrentTemplatePath}",
                ["BasePath"] = $"{context.TemplateChartPath ?? context.Chart.Name}/templates"
            },
            _ => context.Dot
        };

        var skip = parts.FirstOrDefault() is "Values" or "Chart" or "Release" or "Capabilities" or "Files" or "Subcharts" or "Template" ? 1 : 0;
        return ResolveMembers(current, parts.Skip(skip));
    }

    private static Dictionary<string, object?> BuildSubchartsDict(TemplateContext context)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var child in context.DependencyNode?.Children ?? [])
        {
            var values = context.Values.TryGetValue(child.Identity, out var scoped) &&
                         scoped is Dictionary<string, object?> scopedValues
                ? scopedValues
                : new Dictionary<string, object?>(StringComparer.Ordinal);
            var childContext = CreateChildContext(
                context,
                child,
                values,
                $"{context.TemplateChartPath ?? context.Chart.Name}/charts/{child.Identity}");
            result[child.Identity] = CreateRootDot(childContext);
        }
        return result;
    }

    private static Dictionary<string, object?> BuildHelmVersionDict()
        => new(StringComparer.Ordinal)
        {
            ["Version"] = $"HelmSharp {HelmSharpVersion}",
            ["GitCommit"] = "managed",
            ["GitTreeState"] = "clean",
            ["GoVersion"] = $"dotnet/{Environment.Version.Major}.{Environment.Version.Minor}"
        };

    private static Dictionary<string, object?> BuildChartDict(TemplateContext context)
        => new(StringComparer.Ordinal)
        {
            ["APIVersion"] = context.Chart.ApiVersion,
            ["Name"] = context.TemplateChartName ?? context.Chart.Name,
            ["Version"] = context.Chart.Version,
            ["AppVersion"] = context.Chart.AppVersion ?? string.Empty,
            ["Description"] = context.Chart.Description ?? string.Empty,
            ["Home"] = context.Chart.Home ?? string.Empty,
            ["Sources"] = context.Chart.Sources ?? new List<object?>(),
            ["Keywords"] = context.Chart.Keywords ?? new List<object?>(),
            ["Maintainers"] = context.Chart.Maintainers?
                .Select(ToTemplateMaintainer)
                .Cast<object?>()
                .ToList() ?? new List<object?>(),
            ["Type"] = context.Chart.Type ?? "application",
            ["Deprecated"] = context.Chart.Deprecated,
            ["KubeVersion"] = context.Chart.KubeVersion ?? string.Empty,
            ["Annotations"] = context.Chart.Annotations ?? new Dictionary<string, object?>(StringComparer.Ordinal),
            ["Dependencies"] = context.Dependencies.Select(ToTemplateDependency).ToList()
        };

    private static Dictionary<string, object?> BuildReleaseDict(TemplateContext context)
        => new(StringComparer.Ordinal)
        {
            ["Name"] = context.ReleaseName,
            ["Namespace"] = context.ReleaseNamespace,
            ["Service"] = "Helm",
            ["IsInstall"] = context.IsInstall,
            ["IsUpgrade"] = context.IsUpgrade,
            ["Revision"] = context.Revision
        };

    private static object? ResolveMembers(object? current, string path)
        => ResolveMembers(current, path.Split('.', StringSplitOptions.RemoveEmptyEntries));

    private static object? ResolveMembers(object? current, IEnumerable<string> parts)
    {
        // Any missing member at any depth yields null — Go's missing-key behavior.
        // Templates probe with if/default rather than erroring on absent fields.
        foreach (var part in parts)
        {
            current = current switch
            {
                ApiVersionSet => null,
                TemplateFiles files when part.Equals("AsConfig", StringComparison.Ordinal) => files.AsConfig(),
                TemplateFiles files when part.Equals("AsSecrets", StringComparison.Ordinal) => files.AsSecrets(),
                Dictionary<string, object?> dict when dict.TryGetValue(part, out var next) => next,
                IDictionary<string, object?> dict when dict.TryGetValue(part, out var next) => next,
                _ => null
            };
        }

        return current;
    }

    private object EvaluateFilesMethod(
        string head,
        IReadOnlyList<string> tokens,
        TemplateContext context)
    {
        var path = TypeConverters.ToTemplateString(EvaluateToken(tokens.ElementAtOrDefault(1), context));
        return head switch
        {
            ".Files.Get" => context.Chart.Files.TryGetValue(path, out var content)
                ? Encoding.UTF8.GetString(content)
                : string.Empty,
            ".Files.GetBytes" => context.Chart.Files.TryGetValue(path, out var content)
                ? content
                : Array.Empty<byte>(),
            ".Files.Lines" => context.Chart.Files.TryGetValue(path, out var content)
                ? HelmCliRunnerCompatibleLines(Encoding.UTF8.GetString(content))
                : new List<object?>(),
            ".Files.Glob" => new TemplateFiles(context.Chart.Files).Glob(path),
            ".Files.AsConfig" => new TemplateFiles(context.Chart.Files).AsConfig(),
            ".Files.AsSecrets" => new TemplateFiles(context.Chart.Files).AsSecrets(),
            _ => throw new UnsupportedTemplateFeatureException($"Helm files method '{head}' is not supported by the managed renderer.")
        };
    }

    private static List<object?> HelmCliRunnerCompatibleLines(string content)
    {
        var normalized = content
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal);
        return normalized.TrimEnd('\n').Split('\n').Cast<object?>().ToList();
    }

    /// <summary>
    /// Implements the <c>.Files</c> object (Get/GetBytes/Lines/Glob/AsConfig/AsSecrets).
    /// File keys are normalized to forward slashes with no leading slash so charts
    /// can reference them the same way on every platform.
    /// </summary>
    private sealed class TemplateFiles
    {
        private static readonly Regex NumericScalarRegex = new(
            @"^[+-]?(?:[0-9][0-9_]*)(?:\.[0-9_]+)?(?:[eE][+-]?[0-9]+)?$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex DateLikeScalarRegex = new(
            "^[0-9]{4}-[0-9]{2}-[0-9]{2}(?:[Tt ].*)?$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private readonly Dictionary<string, byte[]> _files;
        internal bool HasEntries => _files.Count != 0;

        public TemplateFiles(IDictionary<string, byte[]> files)
        {
            _files = files.ToDictionary(
                pair => NormalizeFilePath(pair.Key),
                pair => pair.Value,
                StringComparer.Ordinal);
        }

        private TemplateFiles(Dictionary<string, byte[]> files)
        {
            _files = files;
        }

        public TemplateFiles Glob(string pattern)
        {
            var regex = GlobToRegex(NormalizeFilePath(pattern));
            var matches = _files
                .Where(pair => regex.IsMatch(pair.Key))
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            return new TemplateFiles(matches);
        }

        public string AsConfig()
            => RenderYamlMap(encodeValues: false);

        public string AsSecrets()
            => RenderYamlMap(encodeValues: true);

        /// <summary>
        /// Renders the files as a YAML map. Keys are file basenames (Helm parity).
        /// Values are base64-encoded when <paramref name="encodeValues"/> is true
        /// (<c>AsSecrets</c>), matching Helm's secret-data behavior. LF-only
        /// multi-line values use block scalars; CR-containing values use quoted
        /// scalars with escapes — both reproduce Helm CLI's exact YAML shape.
        /// </summary>
        private string RenderYamlMap(bool encodeValues)
        {
            var builder = new StringBuilder();
            foreach (var (path, content) in _files.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                var key = Path.GetFileName(path);
                var value = encodeValues
                    ? Convert.ToBase64String(content)
                    : Encoding.UTF8.GetString(content);
                AppendYamlEntry(builder, key, value);
            }

            return builder.ToString().TrimEnd();
        }

        private static void AppendYamlEntry(StringBuilder builder, string key, string value)
        {
            if (value.Length == 0)
            {
                builder.Append(key).AppendLine(": \"\"");
                return;
            }

            // Files with CR (\r\n or \r) → quoted scalar with escaped control chars (Helm parity)
            if (value.Contains('\r', StringComparison.Ordinal))
            {
                builder.Append(key).Append(": ").AppendLine(EscapeYamlScalar(value));
                return;
            }

            // Files with LF only → block scalar (Helm parity)
            if (value.Contains('\n', StringComparison.Ordinal))
            {
                builder.Append(key).AppendLine(": |");
                var lines = value.Split('\n');
                if (lines.Length > 0 && lines[^1].Length == 0)
                    lines = lines[..^1];
                foreach (var line in lines)
                    builder.Append("  ").AppendLine(line);
                return;
            }

            builder.Append(key).Append(": ").AppendLine(EscapeYamlScalar(value));
        }

        private static string EscapeYamlScalar(string value)
            => NeedsQuotedScalar(value)
                ? "\"" + value
                    .Replace("\\", "\\\\", StringComparison.Ordinal)
                    .Replace("\"", "\\\"", StringComparison.Ordinal)
                    .Replace("\r", "\\r", StringComparison.Ordinal)
                    .Replace("\n", "\\n", StringComparison.Ordinal)
                    .Replace("\t", "\\t", StringComparison.Ordinal) + "\""
                : value;

        private static bool NeedsQuotedScalar(string value)
            => value.Length == 0 ||
               char.IsWhiteSpace(value[0]) ||
               char.IsWhiteSpace(value[^1]) ||
               value.Contains('\r', StringComparison.Ordinal) ||
               value.Contains('\n', StringComparison.Ordinal) ||
               value.Contains('\t', StringComparison.Ordinal) ||
               value.Contains(':', StringComparison.Ordinal) ||
               value.Contains('#', StringComparison.Ordinal) ||
               value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("false", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("null", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("~", StringComparison.Ordinal) ||
               value.Equals(".inf", StringComparison.OrdinalIgnoreCase) ||
               value.Equals(".nan", StringComparison.OrdinalIgnoreCase) ||
               NumericScalarRegex.IsMatch(value) ||
               DateLikeScalarRegex.IsMatch(value);

        private static Regex GlobToRegex(string pattern)
        {
            var builder = new StringBuilder("^");
            for (var i = 0; i < pattern.Length; i++)
            {
                var ch = pattern[i];
                if (ch == '*')
                {
                    if (i + 1 < pattern.Length && pattern[i + 1] == '*')
                    {
                        builder.Append(".*");
                        i++;
                    }
                    else
                    {
                        builder.Append("[^/]*");
                    }
                    continue;
                }

                if (ch == '?')
                {
                    builder.Append("[^/]");
                    continue;
                }

                builder.Append(Regex.Escape(ch.ToString()));
            }

            builder.Append('$');
            return new Regex(builder.ToString(), RegexOptions.CultureInvariant);
        }

        private static string NormalizeFilePath(string path)
            => path.Replace('\\', '/').TrimStart('/');
    }


    private bool TryDispatchApiVersionsHas(
        string head,
        IReadOnlyList<string> tokens,
        TemplateContext context,
        object? pipelineValue,
        bool hasPipelineValue,
        out object? result)
    {
        result = null;
        var lastDot = head.LastIndexOf('.');
        if (lastDot <= 0)
            return false;

        var method = head[(lastDot + 1)..];
        if (!method.Equals("Has", StringComparison.Ordinal))
            return false;

        var receiverToken = head[..lastDot];
        var receiver = EvaluateToken(receiverToken, context);
        if (receiver is not ApiVersionSet versionSet)
            return false;

        var explicitArgCount = tokens.Count - 1;
        var totalArgCount = explicitArgCount + (hasPipelineValue ? 1 : 0);
        if (totalArgCount != 1)
            throw new InvalidOperationException(
                $"wrong number of args for Has: want 1 got {totalArgCount}");

        var argToken = explicitArgCount == 1 ? tokens[1] : null;
        var argValue = argToken is null ? pipelineValue : EvaluateToken(argToken, context);
        if (argValue is null)
            throw new InvalidOperationException("invalid value; expected string");
        result = versionSet.Has(TypeConverters.ToTemplateString(argValue));
        return true;
    }

    private static ApiVersionSet BuildApiVersions(IEnumerable<string>? apiVersions, string? kubeVersion)
    {
        var defaultVersions = GetDefaultApiVersions(kubeVersion);
        var customVersions = apiVersions ?? [];
        var versions = defaultVersions
            .Concat(customVersions)
            .DistinctBy(static v => v?.ToString(), StringComparer.Ordinal)
            .ToList();
        return new ApiVersionSet(versions);
    }

    private static Dictionary<string, object?> ToTemplateKubeVersion(string? version)
    {
        var normalized = NormalizeKubeVersion(version);
        var coreVersion = normalized.TrimStart('v');
        var suffixIndex = coreVersion.IndexOfAny(['-', '+']);
        if (suffixIndex >= 0)
            coreVersion = coreVersion[..suffixIndex];
        var parts = coreVersion.Split('.');

        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["Version"] = normalized,
            ["Major"] = parts[0],
            ["Minor"] = parts[1],
            ["GitVersion"] = normalized
        };
    }

    private static string NormalizeKubeVersion(string? version)
    {
        const string defaultVersion = "v1.29.0";
        if (string.IsNullOrWhiteSpace(version))
            return defaultVersion;

        var match = Regex.Match(
            version.Trim(),
            @"^[vV]?(?<major>0|[1-9]\d*)(?:\.(?<minor>0|[1-9]\d*))?(?:\.(?<patch>0|[1-9]\d*))?(?<prerelease>-[0-9A-Za-z.-]+)?(?<build>\+[0-9A-Za-z.-]+)?$",
            RegexOptions.CultureInvariant);
        if (!match.Success)
            throw new ArgumentException(
                $"Kubernetes version '{version}' is not a valid semantic version.",
                nameof(version));

        var major = match.Groups["major"].Value;
        var minor = match.Groups["minor"].Success ? match.Groups["minor"].Value : "0";
        var patch = match.Groups["patch"].Success ? match.Groups["patch"].Value : "0";
        return $"v{major}.{minor}.{patch}"
               + match.Groups["prerelease"].Value
               + match.Groups["build"].Value;
    }

    private static Dictionary<string, object?> ToTemplateDependency(HelmChartDependency dependency)
        => new(StringComparer.Ordinal)
        {
            ["Name"] = dependency.Name,
            ["Version"] = dependency.Version ?? string.Empty,
            ["Repository"] = dependency.Repository ?? string.Empty,
            ["Condition"] = dependency.Condition ?? string.Empty,
            ["Tags"] = dependency.Tags ?? new List<string>(),
            ["Enabled"] = dependency.Enabled,
            ["ImportValues"] = dependency.ImportValues ?? new List<object?>(),
            ["Alias"] = dependency.Alias ?? string.Empty
        };

    private static Dictionary<string, object?> ToTemplateMaintainer(object? maintainer)
    {
        if (maintainer is not IDictionary<string, object?> fields)
            return new Dictionary<string, object?>(StringComparer.Ordinal);

        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["Name"] = fields.TryGetValue("name", out var name) ? name : string.Empty,
            ["Email"] = fields.TryGetValue("email", out var email) ? email : string.Empty,
            ["URL"] = fields.TryGetValue("url", out var url) ? url : string.Empty
        };
    }

    /// <summary>
    /// Catalog of Kubernetes API versions with removal metadata.
    /// Each entry maps an API version string to the Kubernetes minor version
    /// where it was removed (or null if still available in the latest release).
    /// This is used to derive the default API version list for a given kubeVersion.
    /// </summary>
    private static readonly (string Version, int? RemovedMinor)[] ApiVersionCatalog =
    [
        ("v1", null),
        ("admissionregistration.k8s.io/v1", null),
        ("admissionregistration.k8s.io/v1alpha1", null),
        ("admissionregistration.k8s.io/v1beta1", 22),
        ("internal.apiserver.k8s.io/v1alpha1", null),
        ("apps/v1", null),
        ("apps/v1beta1", 16),
        ("apps/v1beta2", 16),
        ("authentication.k8s.io/v1", null),
        ("authentication.k8s.io/v1alpha1", null),
        ("authentication.k8s.io/v1beta1", 22),
        ("authorization.k8s.io/v1", null),
        ("authorization.k8s.io/v1beta1", 22),
        ("autoscaling/v1", null),
        ("autoscaling/v2", null),
        ("autoscaling/v2beta1", 26),
        ("autoscaling/v2beta2", 26),
        ("batch/v1", null),
        ("batch/v1beta1", 25),
        ("certificates.k8s.io/v1", null),
        ("certificates.k8s.io/v1beta1", 22),
        ("certificates.k8s.io/v1alpha1", null),
        ("coordination.k8s.io/v1beta1", 22),
        ("coordination.k8s.io/v1", null),
        ("discovery.k8s.io/v1", null),
        ("discovery.k8s.io/v1beta1", 25),
        ("events.k8s.io/v1", null),
        ("events.k8s.io/v1beta1", 25),
        ("extensions/v1beta1", 22),
        ("flowcontrol.apiserver.k8s.io/v1", null),
        ("flowcontrol.apiserver.k8s.io/v1alpha1", null),
        ("flowcontrol.apiserver.k8s.io/v1beta1", 26),
        ("flowcontrol.apiserver.k8s.io/v1beta2", 29),
        ("flowcontrol.apiserver.k8s.io/v1beta3", 32),
        ("networking.k8s.io/v1", null),
        ("networking.k8s.io/v1alpha1", 27),
        ("networking.k8s.io/v1beta1", 22),
        ("node.k8s.io/v1", null),
        ("node.k8s.io/v1alpha1", null),
        ("node.k8s.io/v1beta1", 25),
        ("policy/v1", null),
        ("policy/v1beta1", 25),
        ("rbac.authorization.k8s.io/v1", null),
        ("rbac.authorization.k8s.io/v1beta1", 22),
        ("rbac.authorization.k8s.io/v1alpha1", 25),
        ("scheduling.k8s.io/v1alpha1", 25),
        ("scheduling.k8s.io/v1beta1", 22),
        ("scheduling.k8s.io/v1", null),
        ("storage.k8s.io/v1beta1", 22),
        ("storage.k8s.io/v1", null),
        ("storage.k8s.io/v1alpha1", 27),
        ("apiextensions.k8s.io/v1beta1", 22),
        ("apiextensions.k8s.io/v1", null),
    ];

    /// <summary>
    /// Cached unfiltered set of all known API versions.
    /// Used when kubeVersion is null or empty (backward-compatible path).
    /// </summary>
    private static readonly ApiVersionSet AllApiVersions =
        new(ApiVersionCatalog.Select(x => (object?)x.Version));

    /// <summary>
    /// Returns the default API version set filtered by the configured Kubernetes
    /// version. When <paramref name="kubeVersion"/> is null or empty, all known
    /// API versions are included (backward-compatible behavior). When a version
    /// is specified, API versions that were removed at or before that version
    /// are excluded.
    /// </summary>
    private static ApiVersionSet GetDefaultApiVersions(string? kubeVersion)
    {
        if (string.IsNullOrWhiteSpace(kubeVersion))
            return AllApiVersions;

        var minor = ParseKubeMinorVersion(kubeVersion);
        var versions = ApiVersionCatalog
            .Where(x => x.RemovedMinor == null || minor < x.RemovedMinor.Value)
            .Select(x => (object?)x.Version)
            .ToList();
        return new ApiVersionSet(versions);
    }

    /// <summary>
    /// Extracts the minor version number from a kubeVersion string like
    /// "v1.29.0" or "1.30.5", returning 29 or 30 respectively.
    /// </summary>
    private static int ParseKubeMinorVersion(string kubeVersion)
    {
        var normalized = NormalizeKubeVersion(kubeVersion);
        var core = normalized.TrimStart('v');
        var dotIndex = core.IndexOf('.');
        var secondDotIndex = core.IndexOf('.', dotIndex + 1);
        var minorSlice = secondDotIndex > dotIndex
            ? core[(dotIndex + 1)..secondDotIndex]
            : core[(dotIndex + 1)..];
        if (int.TryParse(minorSlice, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minor))
            return minor;
        throw new ArgumentException(
            $"Cannot parse minor version from kubeVersion '{kubeVersion}'.",
            nameof(kubeVersion));
    }

    private static object? ResolveVariable(string token, TemplateContext context)
    {
        // An unknown `$name` (or a missing member along its path) yields null,
        // not an error — the same missing-key rule as ResolvePath.
        var parts = token.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !context.Variables.TryGetValue(parts[0], out var current))
            return null;

        foreach (var part in parts.Skip(1))
        {
            current = current switch
            {
                Dictionary<string, object?> dict when dict.TryGetValue(part, out var next) => next,
                IDictionary<string, object?> dict when dict.TryGetValue(part, out var next) => next,
                _ => null
            };
        }

        return current;
    }

    private static List<string> SplitPipeline(string expression)
        => SplitByTopLevel(expression, '|');

    /// <summary>
    /// Splits a call's argument list on top-level whitespace. Quoted strings and
    /// parenthesized groups are kept intact so spaces inside them do not split args.
    /// </summary>
    private static List<string> SplitArguments(string expression)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuote = false;
        var quote = '\0';
        var parenDepth = 0;
        foreach (var ch in expression)
        {
            if ((ch == '"' || ch == '\'' || ch == '`') && (!inQuote || quote == ch))
            {
                inQuote = !inQuote;
                quote = inQuote ? ch : '\0';
                current.Append(ch);
                continue;
            }

            if (ch == '(' && !inQuote)
            {
                parenDepth++;
                current.Append(ch);
                continue;
            }
            if (ch == ')' && !inQuote)
            {
                parenDepth--;
                current.Append(ch);
                continue;
            }

            if (char.IsWhiteSpace(ch) && !inQuote && parenDepth == 0)
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }

            current.Append(ch);
        }

        if (current.Length > 0)
            result.Add(current.ToString());
        return result;
    }

    /// <summary>
    /// Splits on a separator character, ignoring separators inside quoted strings
    /// or parenthesized groups (used for pipeline <c>|</c> splitting).
    /// </summary>
    private static List<string> SplitByTopLevel(string expression, char separator)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuote = false;
        var quote = '\0';
        var parenDepth = 0;
        foreach (var ch in expression)
        {
            if ((ch == '"' || ch == '\'' || ch == '`') && (!inQuote || quote == ch))
            {
                inQuote = !inQuote;
                quote = inQuote ? ch : '\0';
            }

            if (!inQuote)
            {
                if (ch == '(')
                    parenDepth++;
                else if (ch == ')')
                    parenDepth--;
            }

            if (ch == separator && !inQuote && parenDepth == 0)
            {
                result.Add(current.ToString().Trim());
                current.Clear();
                continue;
            }

            current.Append(ch);
        }

        result.Add(current.ToString().Trim());
        return result;
    }

    // ────────────────────────────────────────────────────────────
    //  HELPER: parse int from token list
    // ────────────────────────────────────────────────────────────
    private int GetInt(IReadOnlyList<string> tokens, int index, TemplateContext context)
        => (int)TypeConverters.ToLong(EvaluateToken(tokens.ElementAtOrDefault(index), context));

    /// <summary>
    /// Static token evaluator accessible to extracted function helpers in the same assembly.
    /// </summary>
    internal static object? EvaluateTokenStatic(string? token, TemplateContext context)
    {
        // Minimal static version for use in helpers
        if (string.IsNullOrWhiteSpace(token)) return null;
        token = token.Trim();
        if (token.StartsWith('"') && token.EndsWith('"'))
            return StringHelpers.Unquote(token);
        if (token.StartsWith('\'') && token.EndsWith('\''))
            return token[1..^1];
        if (token.StartsWith('`') && token.EndsWith('`'))
            return token[1..^1].Replace("\r", string.Empty, StringComparison.Ordinal);
        if (token == ".") return context.Dot;
        if (token == "true") return true;
        if (token == "false") return false;
        if (token == "nil") return null;
        if (long.TryParse(token, out var l)) return l;
        if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
        if (token.StartsWith('$'))
        {
            var parts = token.Split('.', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0 && context.Variables.TryGetValue(parts[0], out var current))
            {
                foreach (var part in parts.Skip(1))
                {
                    current = current switch
                    {
                        Dictionary<string, object?> dict when dict.TryGetValue(part, out var next) => next,
                        IDictionary<string, object?> dict when dict.TryGetValue(part, out var next) => next,
                        _ => null
                    };
                }
                return current;
            }
            return null;
        }
        return token;
    }




    // Sprig: untilStep START STOP STEP (defaults: start=0, step=1)
    // Sprig accepts the start as the pipeline value: STOP STEP | untilStep START
    // or all three as arguments; step defaults to 1 and a 0 step is coerced to 1
    // (the helper's empty-list case is unreachable from template calls).
    private object ResolveUntilStep(IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue)
    {
        long start, stop, step;
        if (pipelineValue != null)
        {
            start = TypeConverters.ToLong(pipelineValue);
            stop = TypeConverters.ToLong(EvaluateToken(tokens.ElementAtOrDefault(1), context));
            step = tokens.Count > 2 ? TypeConverters.ToLong(EvaluateToken(tokens[2], context)) : 1L;
        }
        else
        {
            start = tokens.Count > 1 ? TypeConverters.ToLong(EvaluateToken(tokens[1], context)) : 0L;
            stop = TypeConverters.ToLong(EvaluateToken(tokens.ElementAtOrDefault(2), context));
            step = tokens.Count > 3 ? TypeConverters.ToLong(EvaluateToken(tokens[3], context)) : 1L;
        }
        if (step == 0) step = 1;
        return TextFunctions.UntilStep((int)start, (int)stop, (int)step);
    }

    // ────────────────────────────────────────────────────────────
    //  MATH FUNCTIONS
    // ────────────────────────────────────────────────────────────
    //  MATH HELPERS — resolve args here, compute in MathFunctions
    // ────────────────────────────────────────────────────────────
    private long Biggest(
        IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue, string? pipelineSource)
    {
        if (tokens.Count == 1 && pipelineSource is null)
            throw new InvalidOperationException("wrong number of args for biggest: want at least 1 got 0");

        if (pipelineSource == "nil")
            throw new InvalidOperationException("nil is not a command");

        // Sprig aliases biggest to its integer max. The managed max has legacy
        // double semantics; don't round a 64-bit operand through that helper.
        var largest = long.MinValue;
        for (var i = 1; i < tokens.Count; i++)
            largest = Math.Max(largest, Operand(EvaluateToken(tokens[i], context), tokens[i]));

        // A missing key yields null, but still supplies an operand.
        return pipelineSource is null ? largest : Math.Max(largest, Operand(pipelineValue, pipelineSource));

        static long Operand(object? value, string source)
        {
            // EvaluateToken falls back to double for oversized decimal literals.
            // Go rejects these before conversion, unlike overflowing quoted strings.
            if (value is long or double)
            {
                var literal = source.AsSpan().Trim();
                while (literal.Length > 1 && literal[0] == '(' && literal[^1] == ')')
                    literal = literal[1..^1].Trim();
                var digits = !literal.IsEmpty && (literal[0] is '+' or '-') ? literal[1..] : literal;
                if (!digits.IsEmpty && digits.IndexOfAnyExceptInRange('0', '9') < 0)
                {
                    if (digits.Length > 1 && digits[0] == '0')
                    {
                        if (digits.ContainsAny('8', '9'))
                            throw new InvalidOperationException($"invalid octal literal: {literal}");
                        return SprigInteger.ToInt64(literal.ToString());
                    }
                    if (value is double)
                        throw new InvalidOperationException($"{literal} overflows int");
                }
            }

            // Match the pinned 64-bit Helm CLI even on runtimes that saturate a
            // floating-point conversion to long.MaxValue.
            if (value is double d && !(d >= long.MinValue && d < -(double)long.MinValue))
                return long.MinValue;
            return SprigInteger.ToInt64(value);
        }
    }

    private long Add1(IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue, bool hasPipelineValue)
    {
        var count = tokens.Count - 1 + (hasPipelineValue ? 1 : 0);
        if (count != 1)
            throw new ArgumentException($"wrong number of args for add1: want 1 got {count}");
        var value = hasPipelineValue ? pipelineValue : EvaluateToken(tokens[1], context);
        return unchecked(SprigInteger.ToInt64(value) + 1);
    }

    /// <summary>
    /// Left-folds arguments through a binary operator for Sprig's
    /// <c>add</c>/<c>sub</c>/<c>mul</c>/<c>div</c>/<c>mod</c>. When invoked through a
    /// pipeline this fold still treats the piped value as the first operand,
    /// unlike Go templates, which append it after the explicit arguments.
    /// </summary>
    private object FoldMathArgs(IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue, string op)
    {
        var args = tokens.Skip(1).Select(t => EvaluateToken(t, context)).ToList();
        if (pipelineValue != null) args.Insert(0, pipelineValue);
        if (args.Count == 0) return 0L;

        var result = SprigInteger.ToArithmeticOperand(args[0]);
        for (var i = 1; i < args.Count; i++)
            result = (double)MathFunctions.MathOp(result, SprigInteger.ToArithmeticOperand(args[i]), op);

        // Exact equality with the floor detects integral results without rounding.
        // ReSharper disable once CompareOfFloatsByEqualityOperator
        return result == Math.Floor(result) ? (long)result : result;
    }

    private List<double> ResolveIntegerMathList(IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue)
    {
        var args = tokens.Skip(1).Select(t => SprigInteger.ToArithmeticOperand(EvaluateToken(t, context))).ToList();
        if (pipelineValue != null) args.Insert(0, SprigInteger.ToArithmeticOperand(pipelineValue));
        return args;
    }

    private double ResolveDoubleArg(IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue, int index)
        => TypeConverters.ToDouble(pipelineValue ?? EvaluateToken(tokens.ElementAtOrDefault(index), context));





    // ────────────────────────────────────────────────────────────
    //  TYPE / REFLECTION




    // ────────────────────────────────────────────────────────────
    //  COMPARE OPS (lt, gt, le, ge)
    // ────────────────────────────────────────────────────────────

    // ────────────────────────────────────────────────────────────
    // ────────────────────────────────────────────────────────────


    // ── IEvaluationContext explicit implementation ──────────────
    object? IEvaluationContext.EvaluateToken(string? token, TemplateContext context)
        => EvaluateToken(token, context);

    string IEvaluationContext.RenderSection(string template, TemplateContext context)
        => RenderSection(template, context);
}
