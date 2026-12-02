namespace HelmSharp.Registry;

/// <summary>Stores, looks up, and removes credentials for normalized registry authorities.</summary>
public interface IRegistryCredentialStore : IRegistryCredentialProvider
{
    /// <summary>Saves or replaces the credential for the registry authority.</summary>
    /// <param name="authority">Registry hostname or bracketed IPv6 address, optionally with a port.</param>
    /// <param name="credential">Credential to persist for the normalized authority.</param>
    /// <param name="cancellationToken">Cancellation token for the storage operation.</param>
    Task SetAsync(string authority, RegistryCredential credential, CancellationToken cancellationToken = default);

    /// <summary>Removes the credential for the registry authority and returns true when one was removed.</summary>
    /// <param name="authority">Registry hostname or bracketed IPv6 address, optionally with a port.</param>
    /// <param name="cancellationToken">Cancellation token for the storage operation.</param>
    Task<bool> RemoveAsync(string authority, CancellationToken cancellationToken = default);
}
