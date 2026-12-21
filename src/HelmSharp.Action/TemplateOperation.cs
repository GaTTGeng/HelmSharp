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
            Directory.CreateDirectory(outputDir);

            // One file per manifest document: {kind}-{name}.yaml when the document has a
            // unique identity. If multiple namespaces contain the same kind/name, include the
            // namespace to avoid overwriting a previously rendered document. Unparseable
            // documents retain the positional manifest-{n}.yaml fallback.
            var docs = KubernetesManifestApplier.SplitDocumentsPublic(manifest)
                .Select((document, index) => (Document: document, Index: index,
                    Identity: ManifestIdentity.Parse(document, ns)))
                .ToArray();
            var duplicateNames = docs
                .Where(item => item.Identity is not null)
                .Select(item => $"{item.Identity!.Kind.ToLowerInvariant()}-{item.Identity.Name}.yaml")
                .GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var usedFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in docs)
            {
                var fileName = GetOutputFileName(item.Identity, item.Index, duplicateNames, usedFileNames);
                var filePath = Path.Combine(outputDir, fileName);
                await File.WriteAllTextAsync(filePath, item.Document, cancellationToken);
            }
            return Ok($"Templates written to: {outputDir}");
        }

        return Ok(manifest);
    }

    private static string GetOutputFileName(
        ManifestIdentity? identity,
        int index,
        IReadOnlySet<string> duplicateNames,
        HashSet<string> usedFileNames)
    {
        if (identity is null)
            return $"manifest-{index}.yaml";

        var kind = identity.Kind.ToLowerInvariant();
        var fileName = $"{kind}-{identity.Name}.yaml";
        if (duplicateNames.Contains(fileName))
        {
            var scope = string.IsNullOrWhiteSpace(identity.Namespace) ? "cluster" : identity.Namespace;
            fileName = $"{kind}-{scope}-{identity.Name}.yaml";
        }

        var candidate = fileName;
        var suffix = 2;
        while (!usedFileNames.Add(candidate))
            candidate = $"{Path.GetFileNameWithoutExtension(fileName)}-{suffix++}.yaml";
        return candidate;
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
