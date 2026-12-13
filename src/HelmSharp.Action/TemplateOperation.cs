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
        var context = await contexts.CreateAsync(cancellationToken);
        var ns = context.ResolveNamespace(request.Namespace);
        var chart = await charts.ResolveAndLoadAsync(request.Chart, null, context.Options, cancellationToken);
        return await RenderAsync(chart, request, ns, withNotes: false, cancellationToken);
    }

    // Only plain template resolves remote references. Notes load the supplied path directly.
    public async Task<CommandResult> TemplateWithNotesAsync(
        HelmTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await contexts.CreateAsync(cancellationToken);
        var ns = context.ResolveNamespace(request.Namespace);
        var chart = await charts.LoadAsync(request.Chart, cancellationToken);
        return await RenderAsync(chart, request, ns, withNotes: true, cancellationToken);
    }

    private static async Task<CommandResult> RenderAsync(
        HelmChart chart,
        HelmTemplateRequest request,
        string ns,
        bool withNotes,
        CancellationToken cancellationToken)
    {
        var valuesFiles = ValuesFileOrder.Combine(request.ValuesFile, request.ValuesFiles);
        var values = await HelmValues.BuildAsync(
            chart, valuesFiles, request.ValuesContent, request.SetValues, request.SetFileValues,
            request.SetStringValues, request.SetJsonValues, cancellationToken);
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

        if (withNotes)
            return Ok(manifest + "\n---\n# NOTES.txt:\n" + renderer.RenderNotes());

        // Output to directory if specified
        if (!string.IsNullOrWhiteSpace(request.OutputDir))
        {
            var outputDir = request.UseReleaseName
                ? Path.Combine(request.OutputDir, request.ReleaseName)
                : request.OutputDir;
            Directory.CreateDirectory(outputDir);

            // One file per manifest document: {kind}-{name}.yaml when the document has a
            // parseable identity, otherwise a positional manifest-{n}.yaml fallback.
            var docs = KubernetesManifestApplier.SplitDocumentsPublic(manifest);
            var fileIndex = 0;
            foreach (var doc in docs)
            {
                var identity = ManifestIdentity.Parse(doc, ns);
                var fileName = identity is not null
                    ? $"{identity.Kind.ToLower()}-{identity.Name}.yaml"
                    : $"manifest-{fileIndex}.yaml";
                var filePath = Path.Combine(outputDir, fileName);
                await File.WriteAllTextAsync(filePath, doc, cancellationToken);
                fileIndex++;
            }
            return Ok($"Templates written to: {outputDir}");
        }

        return Ok(manifest);
    }
}
