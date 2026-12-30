using System.Text;
using HelmSharp.Chart;
using HelmSharp.Engine;
using HelmSharp.Kube;
using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Render templates without opening a cluster or release session.</summary>
internal sealed class TemplateOperation(OperationContextFactory contexts, ChartResolver charts)
{
    public async Task<CommandResult> TemplateAsync(
        HelmTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        var output = await RenderAsync(request, cancellationToken, resolveReference: true, renderNotes: request.ShowNotes);

        // Output to directory if specified
        if (!string.IsNullOrWhiteSpace(request.OutputDir))
        {
            var outputDir = request.UseReleaseName
                ? Path.Combine(request.OutputDir, request.ReleaseName)
                : request.OutputDir;
            var exports = PlanOutputFiles(
                output.CrdFiles.Concat(KubernetesManifestApplier.SplitDocumentsPublic(output.RenderedTemplates)),
                output.Namespace);
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(outputDir);
            foreach (var (document, fileName) in exports)
                await File.WriteAllTextAsync(Path.Combine(outputDir, fileName), document, cancellationToken);
            return Ok(output.ForDisplay($"Templates written to: {outputDir}"));
        }

        return Ok(output.ForDisplay(output.Manifest));
    }

    private static List<(string Document, string FileName)> PlanOutputFiles(IEnumerable<string> manifest, string defaultNamespace)
    {
        var documents = manifest.Select((document, index) =>
            {
                var identity = ManifestIdentity.Parse(document, defaultNamespace);
                var stem = identity is null
                    ? $"manifest-{index}"
                    : $"{identity.Kind.ToLowerInvariant()}-{identity.Name}";
                if (!stem.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_'))
                {
                    identity = null;
                    stem = $"manifest-{index}";
                }
                return (Document: document, Identity: identity, Stem: stem, Index: index);
            })
            .ToArray();

        // Treat case-only differences as collisions on all platforms. Reserve every original
        // name before assigning new ones, so neither a positional fallback nor a unique
        // name depends on document order.
        var counts = documents.GroupBy(item => item.Stem, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        var reserved = counts.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var exports = new List<(string Document, string FileName)>(documents.Length);
        foreach (var (document, identity, stem, index) in documents)
        {
            var candidate = stem;
            if (identity is not null && counts[stem] > 1)
            {
                var scope = string.IsNullOrWhiteSpace(identity.Namespace) ? "cluster" : identity.Namespace;
                // Use a numbered fallback rather than putting an unrecognized scope into a path.
                var scopedStem = scope.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-')
                    ? $"{identity.Kind.ToLowerInvariant()}-{scope}-{identity.Name}"
                    : stem;
                candidate = ReserveDisambiguatedStem(scopedStem, index, reserved);
            }
            exports.Add((document, candidate + ".yaml"));
        }

        return exports;
    }

    private static string ReserveDisambiguatedStem(string stem, int index, HashSet<string> reserved)
    {
        // Leave room for ".yaml" within a 255-byte filename component.
        const int maxStemBytes = 250;
        var candidate = stem;
        var suffix = 1;
        while (true)
        {
            if (Encoding.UTF8.GetByteCount(candidate) > maxStemBytes)
            {
                stem = $"manifest-{index}";
                candidate = stem;
                suffix = 1;
            }

            if (reserved.Add(candidate))
                return candidate;

            candidate = $"{stem}-{++suffix}";
        }
    }

    public async Task<CommandResult> TemplateWithNotesAsync(
        HelmTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        var output = await RenderAsync(request, cancellationToken, resolveReference: false, renderNotes: true);
        return Ok(output.ForDisplay(output.Manifest, includeEmptyNotes: true));
    }

    internal sealed record RenderOutput(
        string RenderedTemplates, string Notes, string Namespace, IReadOnlyList<string> CrdFiles)
    {
        internal string ForDisplay(string text, bool includeEmptyNotes = false)
            => Notes.Length > 0 || includeEmptyNotes ? text + "\n---\n# NOTES.txt:\n" + Notes : text;

        internal string Manifest
        {
            get
            {
                if (CrdFiles.Count == 0)
                    return RenderedTemplates;

                var output = new StringBuilder();
                foreach (var crd in CrdFiles)
                    AppendYaml(output, crd);
                AppendYaml(output, RenderedTemplates);
                return output.ToString();
            }
        }

        private static void AppendYaml(StringBuilder output, string yaml)
        {
            if (string.IsNullOrWhiteSpace(yaml))
                return;

            if (output.Length > 0 && output[^1] != '\n')
                output.Append('\n');

            // A BOM belonging to a standalone file cannot sit inside the combined stream.
            var source = yaml.AsSpan().TrimStart('\uFEFF');
            foreach (var line in source.EnumerateLines())
            {
                var content = line.TrimStart();
                if (content.IsEmpty || content[0] == '#')
                    continue;

                if (line.StartsWith("%", StringComparison.Ordinal))
                {
                    if (output.Length > 0)
                        output.Append("...\n");
                }
                else if (!line.StartsWith("---", StringComparison.Ordinal) ||
                         (line.Length > 3 && !char.IsWhiteSpace(line[3])))
                {
                    output.Append("---\n");
                }
                break;
            }

            output.Append(source);
        }
    }

    private static IEnumerable<string> EnumerateCrdFiles(HelmDependencyNode node)
    {
        foreach (var file in node.Chart.CrdFiles)
            yield return file;

        foreach (var child in node.Children)
        foreach (var file in EnumerateCrdFiles(child))
            yield return file;
    }

    // The dedicated WithNotes APIs load a local path; ShowNotes only changes command display.
    internal async Task<RenderOutput> RenderAsync(
        HelmTemplateRequest request, CancellationToken cancellationToken, bool resolveReference, bool renderNotes, RenderAttempt? attempt = null)
    {
        var context = await contexts.CreateAsync(cancellationToken);
        var ns = context.ResolveNamespace(request.Namespace);
        var chart = resolveReference
            ? await charts.ResolveAndLoadAsync(request.Chart, null, context.Options, cancellationToken, attempt)
            : await charts.LoadAsync(request.Chart, cancellationToken, attempt);

        attempt?.Enter(RenderStep.Values);
        var valuesFiles = ValuesFileOrder.Combine(request.ValuesFile, request.ValuesFiles);
        var values = await HelmValues.BuildAsync(
            chart, valuesFiles, request.ValuesContent, request.SetValues, request.SetFileValues,
            request.SetStringValues, request.SetJsonValues, cancellationToken);
        attempt?.Enter(RenderStep.Render);
        // Resolve this against the values used to select templates, before template
        // functions such as set can mutate those values. The files are still added
        // to output after post-rendering, as in Helm 4.
        string[] crdFiles = [];
        if (request.IncludeCRDs)
        {
            _ = HelmValues.PrepareForRender(chart, values, out var dependencies);
            crdFiles = EnumerateCrdFiles(dependencies).ToArray();
        }
        var renderer = new HelmTemplateRenderer(
            chart,
            request.ReleaseName,
            ns,
            values,
            request.KubeVersion,
            request.ApiVersions,
            request.IsUpgrade);
        var manifest = renderer.Render();
        if (request.PostRenderer is not null)
            manifest = await request.PostRenderer.RunAsync(manifest, cancellationToken);

        return new RenderOutput(manifest, renderNotes ? renderer.RenderNotes() : string.Empty, ns, crdFiles);
    }
}
