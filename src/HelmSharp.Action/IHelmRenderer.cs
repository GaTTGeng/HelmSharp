namespace HelmSharp.Action;

/// <summary>
/// Renders templates without reading or changing a release in the cluster.
/// A renderer need not implement <see cref="IHelmClient"/> or release operations.
/// </summary>
public interface IHelmRenderer
{
    /// <summary>Renders a chart without applying the resulting manifests.</summary>
    /// <param name="request">Chart, values, target capabilities and rendering options.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Rendered YAML, or an output directory confirmation when writing files.</returns>
    Task<CommandResult> TemplateAsync(
        HelmTemplateRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Renders a local chart and appends the rendered NOTES.txt.</summary>
    /// <param name="request">Rendering inputs with a directly loadable chart path.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The manifest and notes separated by the NOTES.txt heading.</returns>
    Task<CommandResult> TemplateWithNotesAsync(
        HelmTemplateRequest request,
        CancellationToken cancellationToken = default);
}
