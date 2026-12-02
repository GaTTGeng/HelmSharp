namespace HelmSharp.Registry;

/// <summary>Configures OS-backed secure registry credential storage and optional insecure fallback behavior.</summary>
public sealed class SecureRegistryCredentialStoreOptions
{
    /// <summary>Default service identifier used to scope entries in the OS credential store.</summary>
    public const string DefaultServiceName = "HelmSharp.Registry";

    /// <summary>
    /// Service identifier used to scope entries in the OS credential store.
    /// Allowed characters are ASCII letters, digits, '.', '-', '_', and ':'.
    /// </summary>
    public string ServiceName { get; set; } = DefaultServiceName;

    /// <summary>
    /// Optional directory for encrypted Windows DPAPI credential blobs or explicit insecure fallback storage.
    /// Defaults to a user-local HelmSharp registry directory when omitted.
    /// </summary>
    public string? StorageDirectory { get; set; }

    /// <summary>
    /// Explicitly opts in to an unencrypted file fallback when no secure OS credential store is available.
    /// Defaults to false so unsupported hosts fail closed without writing plaintext secrets.
    /// </summary>
    public bool AllowInsecurePlaintextFallback { get; set; }

    internal string GetValidatedServiceName()
    {
        if (string.IsNullOrEmpty(ServiceName) || !ServiceName.All(IsAllowedServiceNameChar))
            throw new ArgumentException("Invalid credential store service name.", nameof(ServiceName));

        return ServiceName;
    }

    internal string GetResolvedStorageDirectory()
    {
        if (StorageDirectory is null)
        {
            var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(baseDir))
                baseDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrWhiteSpace(baseDir))
                throw new RegistryCredentialStoreException("Unable to determine a user storage directory for registry credentials.");

            return Path.Combine(baseDir, "HelmSharp", "registry");
        }

        if (string.IsNullOrWhiteSpace(StorageDirectory))
            throw new ArgumentException("Storage directory cannot be empty or whitespace.", nameof(StorageDirectory));

        return Path.GetFullPath(StorageDirectory);
    }

    private static bool IsAllowedServiceNameChar(char value) =>
        value is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '.' or '-' or '_' or ':';
}
