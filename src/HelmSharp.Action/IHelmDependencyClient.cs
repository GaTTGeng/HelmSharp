namespace HelmSharp.Action;

/// <summary>Updates, rebuilds and inspects chart dependencies without requiring other chart capabilities.</summary>
public interface IHelmDependencyClient
{
    /// <summary>Rebuilds declared dependencies from Chart.lock using explicit options.</summary>
    /// <param name="request">Chart directory and dependency build options.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Build progress or diagnostics for a missing, stale or invalid lock or failed build.</returns>
    Task<CommandResult> DependencyBuildAsync(
        HelmDependencyBuildRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Rebuilds declared dependencies from Chart.lock without resolving new versions.</summary>
    /// <param name="chartPath">Path to the local chart.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Build progress or failure diagnostics.</returns>
    Task<CommandResult> DependencyBuildAsync(
        string chartPath,
        CancellationToken cancellationToken = default);

    /// <summary>Lists the dependencies declared by the specified chart.</summary>
    /// <param name="request">Chart directory and dependency listing options.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>A dependency status table or a warning when no dependencies are declared.</returns>
    Task<CommandResult> DependencyListAsync(
        HelmDependencyListRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Reads dependency status without installing dependencies.</summary>
    /// <param name="chartPath">Path to the local chart.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>A dependency status table or a warning when no dependencies are declared.</returns>
    Task<CommandResult> DependencyListAsync(
        string chartPath,
        CancellationToken cancellationToken = default);

    /// <summary>Resolves declared dependencies with the supplied repository settings and updates Chart.lock.</summary>
    /// <param name="request">Chart directory and dependency update options.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Update progress or failure diagnostics.</returns>
    Task<CommandResult> DependencyUpdateAsync(
        HelmDependencyUpdateRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Resolves declared dependencies and updates Chart.lock.</summary>
    /// <param name="chartPath">Path to the local chart.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Update progress or failure diagnostics.</returns>
    Task<CommandResult> DependencyUpdateAsync(
        string chartPath,
        CancellationToken cancellationToken = default);
}
