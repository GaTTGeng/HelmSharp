namespace HelmSharp.Action;

/// <summary>Manages registry credentials. Login does not test connectivity or imply OCI pull or push support.</summary>
public interface IHelmRegistryClient
{
    /// <summary>Stores credentials for a normalized registry host and updates registry metadata.</summary>
    /// <param name="host">Registry host, including its port when applicable.</param>
    /// <param name="username">Registry username.</param>
    /// <param name="password">Registry password or token.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Confirmation or diagnostics from credential storage, not a registry authentication check.</returns>
    Task<CommandResult> RegistryLoginAsync(
        string host,
        string username,
        string password,
        CancellationToken cancellationToken = default);

    /// <summary>Removes stored credentials and metadata for a normalized registry host.</summary>
    /// <param name="host">Registry host, including its port when applicable.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Confirmation, including when no credentials were stored, or failure diagnostics.</returns>
    Task<CommandResult> RegistryLogoutAsync(
        string host,
        CancellationToken cancellationToken = default);
}
