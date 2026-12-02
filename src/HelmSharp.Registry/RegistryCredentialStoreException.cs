namespace HelmSharp.Registry;

/// <summary>Thrown when a registry credential store cannot securely access, store, or remove credentials.</summary>
public sealed class RegistryCredentialStoreException : Exception
{
    /// <summary>Creates a credential store exception with a redacted diagnostic message.</summary>
    public RegistryCredentialStoreException(string message)
        : base(message)
    {
    }

    /// <summary>Creates a credential store exception with a redacted diagnostic message and inner cause.</summary>
    public RegistryCredentialStoreException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
