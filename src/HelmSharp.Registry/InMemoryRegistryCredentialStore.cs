using System.Collections.Concurrent;

namespace HelmSharp.Registry;

/// <summary>Stores registry credentials in process memory without writing them to disk.</summary>
public sealed class InMemoryRegistryCredentialStore : IRegistryCredentialStore
{
    private readonly ConcurrentDictionary<string, RegistryCredential> _credentials = new(StringComparer.Ordinal);

    /// <summary>Returns the stored credential for the normalized registry authority, or null when none exists.</summary>
    /// <param name="authority">Registry hostname or bracketed IPv6 address, optionally with a port.</param>
    /// <param name="cancellationToken">Cancellation token for the lookup.</param>
    /// <exception cref="ArgumentException">The registry authority is invalid.</exception>
    public Task<RegistryCredential?> GetAsync(string authority, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = NormalizeOrThrow(authority);
        return Task.FromResult(_credentials.TryGetValue(normalized, out var credential) ? credential : null);
    }

    /// <summary>Saves or replaces the credential for the normalized registry authority in memory.</summary>
    /// <param name="authority">Registry hostname or bracketed IPv6 address, optionally with a port.</param>
    /// <param name="credential">Credential to associate with the normalized authority.</param>
    /// <param name="cancellationToken">Cancellation token for the operation.</param>
    /// <exception cref="ArgumentException">The registry authority is invalid.</exception>
    /// <exception cref="ArgumentNullException">The credential is null.</exception>
    public Task SetAsync(string authority, RegistryCredential credential, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(credential);
        var normalized = NormalizeOrThrow(authority);
        _credentials[normalized] = credential;
        return Task.CompletedTask;
    }

    /// <summary>Removes the credential for the normalized registry authority and returns true when one was present.</summary>
    /// <param name="authority">Registry hostname or bracketed IPv6 address, optionally with a port.</param>
    /// <param name="cancellationToken">Cancellation token for the operation.</param>
    /// <exception cref="ArgumentException">The registry authority is invalid.</exception>
    public Task<bool> RemoveAsync(string authority, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = NormalizeOrThrow(authority);
        return Task.FromResult(_credentials.TryRemove(normalized, out _));
    }

    private static string NormalizeOrThrow(string authority) =>
        RegistryCredentialResolver.NormalizeAuthority(authority)
        ?? throw new ArgumentException("Invalid registry authority.", nameof(authority));
}
