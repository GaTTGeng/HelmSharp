namespace HelmSharp.Action;

/// <summary>Inspects chart metadata and contents and checks templates, without release operations.</summary>
public interface IHelmChartClient
{
    /// <summary>Checks chart metadata and renders templates for lint diagnostics.</summary>
    /// <param name="chartPath">Path to the local chart.</param>
    /// <param name="valuesContent">Optional inline YAML values.</param>
    /// <param name="setValues">Optional value overrides keyed by path.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Warnings and errors. Warnings alone do not fail the command.</returns>
    Task<CommandResult> LintAsync(
        string chartPath,
        string? valuesContent = null,
        Dictionary<string, string>? setValues = null,
        CancellationToken cancellationToken = default);

    /// <summary>Renders the chart under the fixed release name <c>show</c> without installing it.</summary>
    /// <param name="chartPath">Chart path or supported remote reference.</param>
    /// <param name="version">Optional version for remote chart resolution.</param>
    /// <param name="valuesContent">Optional inline YAML values.</param>
    /// <param name="setValues">Optional value overrides keyed by path.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The rendered manifest, not a stored release manifest.</returns>
    Task<CommandResult> ShowManifestAsync(
        string chartPath,
        string? version = null,
        string? valuesContent = null,
        Dictionary<string, string>? setValues = null,
        CancellationToken cancellationToken = default);

    /// <summary>Reads chart metadata and template names.</summary>
    /// <param name="chartPath">Path to the local chart.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Chart metadata as JSON.</returns>
    Task<CommandResult> ShowChartAsync(
        string chartPath,
        CancellationToken cancellationToken = default);

    /// <summary>Reads the chart's default values without applying overrides.</summary>
    /// <param name="chartPath">Path to the local chart.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The chart's values.yaml content.</returns>
    Task<CommandResult> ShowValuesAsync(
        string chartPath,
        CancellationToken cancellationToken = default);

    /// <summary>Reads the README for the chart.</summary>
    /// <param name="chartPath">Path to the local chart.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>README content or a message indicating that no README was found.</returns>
    Task<CommandResult> ShowReadmeAsync(
        string chartPath,
        CancellationToken cancellationToken = default);

    /// <summary>Lists custom resource definitions included in the chart.</summary>
    /// <param name="chartPath">Path to the local chart.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>YAML documents or a message indicating that no CRDs were found.</returns>
    Task<CommandResult> ShowCrdsAsync(
        string chartPath,
        CancellationToken cancellationToken = default);

    /// <summary>Inspects the chart in a single combined listing.</summary>
    /// <param name="chartPath">Path to the local chart.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Metadata, default values, templates, CRDs and rendered notes.</returns>
    Task<CommandResult> ShowAllAsync(
        string chartPath,
        CancellationToken cancellationToken = default);
}

/// <summary>Scaffolds new charts independently of inspection, distribution and publication.</summary>
public interface IHelmChartCreator
{
    /// <summary>Creates a chart directory from the built-in scaffold or a supplied starter.</summary>
    /// <param name="chartName">Name of the new chart and directory.</param>
    /// <param name="destination">Output directory, or null for the current directory.</param>
    /// <param name="starter">Optional starter chart directory to copy.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Confirmation with the path to the created chart.</returns>
    Task<CommandResult> CreateAsync(
        string chartName,
        string? destination = null,
        string? starter = null,
        CancellationToken cancellationToken = default);
}
