using HelmSharp.Registry;
using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Coordinate registry metadata with the store selected for each call.</summary>
internal sealed class RegistryOperation(OperationContextFactory contexts)
{
    public async Task<CommandResult> LoginAsync(
        string host,
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = await contexts.GetOptionsAsync(cancellationToken).ConfigureAwait(false);
        string configPath;
        try
        {
            configPath = RegistryCredentialConfigStore.ResolveConfigPath(options.RegistryConfigPath);
        }
        catch (Exception ex) when (ex is ArgumentException or RegistryCredentialStoreException)
        {
            return Fail(ex.Message);
        }

        var store = options.RegistryCredentialStore ?? new SecureRegistryCredentialStore();
        var coordinator = new RegistryCredentialConfigStore(store, configPath);
        return await coordinator.LoginAsync(host, username, password, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CommandResult> LogoutAsync(
        string host,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = await contexts.GetOptionsAsync(cancellationToken).ConfigureAwait(false);
        string configPath;
        try
        {
            configPath = RegistryCredentialConfigStore.ResolveConfigPath(options.RegistryConfigPath);
        }
        catch (Exception ex) when (ex is ArgumentException or RegistryCredentialStoreException)
        {
            return Fail(ex.Message);
        }

        var store = options.RegistryCredentialStore ?? new SecureRegistryCredentialStore();
        var coordinator = new RegistryCredentialConfigStore(store, configPath);
        return await coordinator.LogoutAsync(host, cancellationToken).ConfigureAwait(false);
    }
}
