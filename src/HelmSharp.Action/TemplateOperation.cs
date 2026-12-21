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
        var (manifest, _, ns) = await RenderAsync(request, false, cancellationToken);

        // Output to directory if specified
        if (!string.IsNullOrWhiteSpace(request.OutputDir))
        {
            var outputDir = request.UseReleaseName
                ? Path.Combine(request.OutputDir, request.ReleaseName)
                : request.OutputDir;
            var exports = PlanOutputFiles(manifest, ns);
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(outputDir);
            foreach (var (document, fileName) in exports)
                await File.WriteAllTextAsync(Path.Combine(outputDir, fileName), document, cancellationToken);
            return Ok($"Templates written to: {outputDir}");
        }

        return Ok(manifest);
    }

    private static List<(string Document, string FileName)> PlanOutputFiles(string manifest, string defaultNamespace)
    {
        var documents = KubernetesManifestApplier.SplitDocumentsPublic(manifest)
            .Select((document, index) =>
            {
                var identity = ManifestIdentity.Parse(document, defaultNamespace);
                var stem = identity is null ? $"manifest-{index}" : $"{identity.Kind.ToLowerInvariant()}-{identity.Name}";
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
        var (manifest, notes, _) = await RenderAsync(request, true, cancellationToken);
        return Ok(manifest + "\n---\n# NOTES.txt:\n" + notes);
    }

    // Only plain template resolves remote references. Notes load the supplied path directly.
    internal async Task<(string Manifest, string Notes, string Namespace)> RenderAsync(
        HelmTemplateRequest request, bool withNotes, CancellationToken cancellationToken, RenderAttempt? attempt = null)
    {
        var context = await contexts.CreateAsync(cancellationToken);
        var ns = context.ResolveNamespace(request.Namespace);
        var chart = withNotes
            ? await charts.LoadAsync(request.Chart, cancellationToken, attempt)
            : await charts.ResolveAndLoadAsync(request.Chart, null, context.Options, cancellationToken, attempt);

        attempt?.Enter(RenderStep.Values);
        var valuesFiles = ValuesFileOrder.Combine(request.ValuesFile, request.ValuesFiles);
        var values = await HelmValues.BuildAsync(
            chart, valuesFiles, request.ValuesContent, request.SetValues, request.SetFileValues,
            request.SetStringValues, request.SetJsonValues, cancellationToken);
        attempt?.Enter(RenderStep.Render);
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

        return (manifest, withNotes ? renderer.RenderNotes() : string.Empty, ns);
    }
}
