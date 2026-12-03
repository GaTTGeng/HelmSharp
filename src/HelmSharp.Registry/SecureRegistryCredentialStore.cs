namespace HelmSharp.Registry;

/// <summary>
/// Stores registry credentials in an OS-backed secure credential store and fails closed when no secure store
/// is available, unless insecure plaintext fallback is explicitly enabled.
/// </summary>
public sealed class SecureRegistryCredentialStore : IRegistryCredentialStore
{
    private const string UnavailableMessage =
        "No secure OS credential store is available on this host. Use InMemoryRegistryCredentialStore, supply a custom " +
        "IRegistryCredentialStore, configure explicit or environment credentials, or explicitly enable AllowInsecurePlaintextFallback.";

    private readonly IRegistrySecretBackend _primaryBackend;
    private readonly PlaintextFileSecretBackend? _insecureFallbackBackend;

    /// <summary>Creates a credential store backed by the current operating system's secure secret store.</summary>
    /// <param name="options">Optional configuration for service scoping, storage directory, and explicit insecure fallback.</param>
    public SecureRegistryCredentialStore(SecureRegistryCredentialStoreOptions? options = null)
        : this(CreatePlatformBackend(options ?? new SecureRegistryCredentialStoreOptions()), options)
    {
    }

    internal SecureRegistryCredentialStore(
        IRegistrySecretBackend primaryBackend,
        SecureRegistryCredentialStoreOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(primaryBackend);
        var resolvedOptions = options ?? new SecureRegistryCredentialStoreOptions();
        var serviceName = resolvedOptions.GetValidatedServiceName();
        _primaryBackend = primaryBackend;

        if (resolvedOptions.AllowInsecurePlaintextFallback)
            _insecureFallbackBackend = new PlaintextFileSecretBackend(serviceName, resolvedOptions.GetResolvedStorageDirectory());
    }

    /// <summary>Returns the credential stored for the normalized registry authority, or null when none exists.</summary>
    /// <param name="authority">Registry hostname or bracketed IPv6 address, optionally with a port.</param>
    /// <param name="cancellationToken">Cancellation token for the storage lookup.</param>
    /// <exception cref="ArgumentException">The registry authority is invalid.</exception>
    /// <exception cref="RegistryCredentialStoreException">No secure OS credential store is available or the stored entry cannot be read.</exception>
    public async Task<RegistryCredential?> GetAsync(string authority, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = NormalizeOrThrow(authority);

        var payload = await ExecuteWithFallbackAsync(
            backend => backend.ReadSecretAsync(normalized, cancellationToken)).ConfigureAwait(false);
        return payload is null ? null : RegistryCredentialPayloadCodec.Deserialize(payload);
    }

    internal async Task<RegistryCredential?> TryGetIfAvailableAsync(string authority, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = NormalizeOrThrow(authority);

        try
        {
            var payload = await ExecuteWithFallbackAsync(
                backend => backend.ReadSecretAsync(normalized, cancellationToken)).ConfigureAwait(false);
            return payload is null ? null : RegistryCredentialPayloadCodec.Deserialize(payload);
        }
        catch (RegistryCredentialStoreException ex) when (ex.Message == UnavailableMessage)
        {
            return null;
        }
    }

    /// <summary>Saves or replaces the credential for the normalized registry authority.</summary>
    /// <param name="authority">Registry hostname or bracketed IPv6 address, optionally with a port.</param>
    /// <param name="credential">Credential to store for the normalized authority.</param>
    /// <param name="cancellationToken">Cancellation token for the storage write.</param>
    /// <exception cref="ArgumentException">The registry authority is invalid.</exception>
    /// <exception cref="ArgumentNullException">The credential is null.</exception>
    /// <exception cref="RegistryCredentialStoreException">No secure OS credential store is available or the credential cannot be persisted.</exception>
    public async Task SetAsync(string authority, RegistryCredential credential, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(credential);
        var normalized = NormalizeOrThrow(authority);
        var payload = RegistryCredentialPayloadCodec.Serialize(credential);

        try
        {
            await _primaryBackend.WriteSecretAsync(normalized, payload, cancellationToken).ConfigureAwait(false);
            if (_insecureFallbackBackend is not null)
                await _insecureFallbackBackend.DeleteSecretAsync(normalized, cancellationToken).ConfigureAwait(false);
        }
        catch (RegistrySecretBackendUnavailableException)
        {
            if (_insecureFallbackBackend is null)
                throw new RegistryCredentialStoreException(UnavailableMessage);

            await _insecureFallbackBackend.WriteSecretAsync(normalized, payload, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Removes the credential for the normalized registry authority and returns true when one was removed.</summary>
    /// <param name="authority">Registry hostname or bracketed IPv6 address, optionally with a port.</param>
    /// <param name="cancellationToken">Cancellation token for the storage deletion.</param>
    /// <exception cref="ArgumentException">The registry authority is invalid.</exception>
    /// <exception cref="RegistryCredentialStoreException">No secure OS credential store is available or the credential cannot be removed.</exception>
    public async Task<bool> RemoveAsync(string authority, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = NormalizeOrThrow(authority);

        try
        {
            var removedFromPrimary = await _primaryBackend.DeleteSecretAsync(normalized, cancellationToken).ConfigureAwait(false);
            var removedFromFallback = _insecureFallbackBackend is not null &&
                await _insecureFallbackBackend.DeleteSecretAsync(normalized, cancellationToken).ConfigureAwait(false);
            return removedFromPrimary || removedFromFallback;
        }
        catch (RegistrySecretBackendUnavailableException)
        {
            if (_insecureFallbackBackend is null)
                throw new RegistryCredentialStoreException(UnavailableMessage);

            return await _insecureFallbackBackend.DeleteSecretAsync(normalized, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<T> ExecuteWithFallbackAsync<T>(Func<IRegistrySecretBackend, Task<T>> operation)
    {
        try
        {
            return await operation(_primaryBackend).ConfigureAwait(false);
        }
        catch (RegistrySecretBackendUnavailableException)
        {
            // Only fall back when the OS secure store is unavailable and the caller explicitly opted in.
            if (_insecureFallbackBackend is null)
                throw new RegistryCredentialStoreException(UnavailableMessage);

            return await operation(_insecureFallbackBackend).ConfigureAwait(false);
        }
    }

    private static IRegistrySecretBackend CreatePlatformBackend(SecureRegistryCredentialStoreOptions options)
    {
        var serviceName = options.GetValidatedServiceName();

        if (OperatingSystem.IsWindows())
            return new WindowsDpapiSecretBackend(serviceName, options.GetResolvedStorageDirectory());

        if (OperatingSystem.IsMacOS())
            return new MacOsKeychainSecretBackend(serviceName);

        if (OperatingSystem.IsLinux())
            return new LinuxSecretServiceBackend(serviceName);

        return new UnavailableRegistrySecretBackend();
    }

    private static string NormalizeOrThrow(string authority) =>
        RegistryCredentialResolver.NormalizeAuthority(authority)
        ?? throw new ArgumentException("Invalid registry authority.", nameof(authority));
}
