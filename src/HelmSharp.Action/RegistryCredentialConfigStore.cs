using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using HelmSharp.Registry;

namespace HelmSharp.Action;

/// <summary>
/// Coordinates host-scoped registry login and logout across an <see cref="IRegistryCredentialStore"/>
/// and an atomically updated, secret-free metadata config file.
/// </summary>
internal sealed class RegistryCredentialConfigStore
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> PathLocks =
        new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    private static readonly JsonSerializerOptions IndentedJsonOptions = new() { WriteIndented = true };

    private readonly IRegistryCredentialStore _credentialStore;
    private readonly string _configPath;
    private readonly Func<string, byte[], CancellationToken, Task> _writeAtomicBytesAsync;

    public RegistryCredentialConfigStore(
        IRegistryCredentialStore credentialStore,
        string configPath,
        Func<string, byte[], CancellationToken, Task>? writeAtomicBytesAsync = null)
    {
        ArgumentNullException.ThrowIfNull(credentialStore);
        _credentialStore = credentialStore;
        _configPath = Path.GetFullPath(configPath);
        _writeAtomicBytesAsync = writeAtomicBytesAsync ?? AtomicCredentialFileHelper.WriteAllBytesAtomicallyAsync;
    }

    public static string ResolveConfigPath(string? configuredPath)
    {
        if (configuredPath is not null)
        {
            if (string.IsNullOrWhiteSpace(configuredPath))
                throw new ArgumentException("Registry config path cannot be empty or whitespace.", nameof(configuredPath));

            return Path.GetFullPath(configuredPath);
        }

        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(userProfile))
            throw new RegistryCredentialStoreException("Unable to determine the registry config directory.");

        return Path.Combine(userProfile, ".helmsharp", "registry", "config.json");
    }

    /// <summary>
    /// Normalizes a registry host or root HTTPS URL into a canonical authority, or returns null when invalid.
    /// </summary>
    public static string? NormalizeRegistryHost(string? host)
    {
        if (string.IsNullOrEmpty(host))
            return null;

        var candidate = host;
        if (candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            candidate = candidate[8..];
            if (candidate.EndsWith('/'))
                candidate = candidate[..^1];
        }

        return RegistryCredentialResolver.NormalizeAuthority(candidate);
    }

    /// <summary>
    /// Stores the credential in the configured <see cref="IRegistryCredentialStore"/> and atomically updates
    /// the secret-free registry metadata file while preserving unrelated entries and top-level metadata.
    /// </summary>
    public async Task<CommandResult> LoginAsync(
        string host,
        string username,
        string password,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var authority = NormalizeRegistryHost(host);
        if (authority is null)
            return Fail("Invalid registry host.");

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            return Fail("Registry login requires both a username and a password.");

        var gate = PathLocks.GetOrAdd(_configPath, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // --- 1. Validate existing metadata config before mutating the secret store ---
            if (!TryLoadConfig(out var config, out var loadError))
                return Fail(loadError!);

            // --- 2. Persist secret in the credential store (never plaintext in config.json) ---
            RegistryCredential? previousCredential;
            try
            {
                previousCredential = await _credentialStore.GetAsync(authority, cancellationToken).ConfigureAwait(false);
                await _credentialStore.SetAsync(authority, new RegistryCredential(username, password), cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (RegistryCredentialStoreException ex)
            {
                return Fail(ex.Message);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return Fail("Unable to store registry credentials.");
            }

            // --- 3. Atomically update secret-free metadata, preserving unrelated entries ---
            var auths = GetOrCreateAuthsObject(config!);
            RemoveMatchingAuthorityEntries(auths, authority);
            auths[authority] = new JsonObject();

            try
            {
                await SaveConfigAtomicallyAsync(config!, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                await CompensateStoreAsync(authority, previousCredential).ConfigureAwait(false);
                throw;
            }
            catch (Exception)
            {
                await CompensateStoreAsync(authority, previousCredential).ConfigureAwait(false);
                return Fail("Unable to update registry config metadata.");
            }

            return Ok($"Login Succeeded for: https://{authority}");
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Removes the credential for the normalized registry authority from both the credential store and
    /// metadata config file without modifying unrelated registries or metadata.
    /// </summary>
    public async Task<CommandResult> LogoutAsync(string host, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var authority = NormalizeRegistryHost(host);
        if (authority is null)
            return Fail("Invalid registry host.");

        var gate = PathLocks.GetOrAdd(_configPath, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // --- 1. Validate existing metadata config before mutating the secret store ---
            if (!TryLoadConfig(out var config, out var loadError))
                return Fail(loadError!);

            // --- 2. Remove secret from credential store ---
            bool removedFromStore;
            try
            {
                removedFromStore = await _credentialStore.RemoveAsync(authority, cancellationToken).ConfigureAwait(false);
            }
            catch (RegistryCredentialStoreException ex)
            {
                return Fail(ex.Message);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return Fail("Unable to remove registry credentials.");
            }

            // --- 3. Remove only matching authority entries from metadata config ---
            var removedFromConfig = false;
            if (config!.TryGetPropertyValue("auths", out var authsNode) && authsNode is JsonObject auths)
            {
                removedFromConfig = RemoveMatchingAuthorityEntries(auths, authority) > 0;
                if (removedFromConfig)
                {
                    try
                    {
                        await SaveConfigAtomicallyAsync(config, cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        return Fail("Unable to update registry config metadata.");
                    }
                }
            }

            return removedFromStore || removedFromConfig
                ? Ok($"Removed login credentials for: https://{authority}")
                : Ok($"Not logged in to: https://{authority}");
        }
        finally
        {
            gate.Release();
        }
    }

    private bool TryLoadConfig(out JsonObject? config, out string? error)
    {
        if (!File.Exists(_configPath))
        {
            config = new JsonObject();
            error = null;
            return true;
        }

        try
        {
            var bytes = File.ReadAllBytes(_configPath);
            var parsed = JsonNode.Parse(bytes);
            if (parsed is not JsonObject root)
            {
                config = null;
                error = "Registry config file is malformed.";
                return false;
            }

            if (root.TryGetPropertyValue("auths", out var authsNode) && authsNode is not JsonObject)
            {
                config = null;
                error = "Registry config file is malformed.";
                return false;
            }

            // JsonNode materializes nested objects lazily; walk the tree now so duplicate JSON keys
            // fail validation before the credential store is mutated.
            MaterializeJsonNode(root);

            config = root;
            error = null;
            return true;
        }
        catch (FileNotFoundException)
        {
            config = new JsonObject();
            error = null;
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            config = new JsonObject();
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            config = null;
            error = "Registry config file is malformed.";
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            config = null;
            error = "Unable to read registry config metadata.";
            return false;
        }
    }

    private static void MaterializeJsonNode(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var entry in obj)
                    MaterializeJsonNode(entry.Value);
                break;
            case JsonArray array:
                foreach (var item in array)
                    MaterializeJsonNode(item);
                break;
        }
    }

    private static JsonObject GetOrCreateAuthsObject(JsonObject root)
    {
        if (root.TryGetPropertyValue("auths", out var existing) && existing is JsonObject auths)
            return auths;

        var created = new JsonObject();
        root["auths"] = created;
        return created;
    }

    private static int RemoveMatchingAuthorityEntries(JsonObject auths, string normalizedAuthority)
    {
        var keysToRemove = new List<string>();
        foreach (var entry in auths)
        {
            if (NormalizeRegistryHost(entry.Key) == normalizedAuthority)
                keysToRemove.Add(entry.Key);
        }

        foreach (var key in keysToRemove)
            auths.Remove(key);

        return keysToRemove.Count;
    }

    private Task SaveConfigAtomicallyAsync(JsonObject config, CancellationToken cancellationToken)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(config, IndentedJsonOptions);
        return _writeAtomicBytesAsync(_configPath, bytes, cancellationToken);
    }

    private async Task CompensateStoreAsync(string authority, RegistryCredential? previousCredential)
    {
        try
        {
            if (previousCredential is not null)
                await _credentialStore.SetAsync(authority, previousCredential, CancellationToken.None).ConfigureAwait(false);
            else
                await _credentialStore.RemoveAsync(authority, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Best-effort rollback only; never mask the primary metadata write error or leak secrets.
        }
    }

    private static CommandResult Ok(string output) => new()
    {
        ExitCode = 0,
        StandardOutput = output,
        StandardError = string.Empty
    };

    private static CommandResult Fail(string error) => new()
    {
        ExitCode = 1,
        StandardOutput = string.Empty,
        StandardError = error
    };
}
