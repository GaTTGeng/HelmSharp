namespace HelmSharp.Action;

/// <summary>Reports product and environment information without accessing a cluster.</summary>
public interface IHelmMetadataClient
{
    /// <summary>Reports the HelmSharp product version.</summary>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The product name and version.</returns>
    Task<CommandResult> VersionAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Reports Helm-style environment settings.</summary>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Environment entries with defaults for unset values.</returns>
    Task<CommandResult> EnvAsync(
        CancellationToken cancellationToken = default);
}
