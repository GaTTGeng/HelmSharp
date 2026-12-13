namespace HelmSharp.Action;

/// <summary>
/// Compares a proposed release with stored state. Unlike <see cref="IHelmRenderer"/>,
/// this operation requires read access to release history.
/// </summary>
public interface IHelmReleaseDiff
{
    /// <summary>Renders a proposed install or upgrade without applying or persisting it.</summary>
    /// <param name="releaseName">Release whose history supplies the comparison baseline.</param>
    /// <param name="request">Chart, values, namespace and cluster connection settings.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The last deployed manifest, if any, followed by the proposed manifest, not a unified diff.</returns>
    Task<CommandResult> DiffAsync(
        string releaseName,
        HelmUpgradeInstallRequest request,
        CancellationToken cancellationToken = default);
}
