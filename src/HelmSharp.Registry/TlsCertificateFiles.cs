using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace HelmSharp.Registry;

/// <summary>File loading only. Hostname, chain and client authentication policy stay with each handler.</summary>
internal sealed class TlsCertificateFiles
{
    // Preserve the existing PEM probes and binary trust boundaries. Repository
    // CA files may contain multiple binary roots; OCI imports only one.
    internal static TlsCertificateFiles Registry { get; } = new("-----BEGIN ", binaryBundle: false);
    internal static TlsCertificateFiles Repository { get; } = new("-----BEGIN CERTIFICATE-----", binaryBundle: true);

    private readonly string _pemMarker;
    private readonly bool _binaryBundle;

    private TlsCertificateFiles(string pemMarker, bool binaryBundle)
    {
        _pemMarker = pemMarker;
        _binaryBundle = binaryBundle;
    }

    internal X509Certificate2? LoadClient(string? path, string? keyPath)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;
        if (!string.IsNullOrWhiteSpace(keyPath))
            return X509Certificate2.CreateFromPemFile(path, keyPath);

        return File.ReadAllText(path).Contains(_pemMarker, StringComparison.Ordinal)
            ? X509Certificate2.CreateFromPemFile(path)
            : LoadSingle(path);
    }

    internal X509Certificate2Collection LoadRoots(string? path, X509Certificate2Collection? supplied = null)
    {
        var roots = new X509Certificate2Collection();
        if (supplied is not null)
            roots.AddRange(supplied);
        if (string.IsNullOrWhiteSpace(path))
            return roots;

        var content = File.ReadAllText(path);
        if (content.Contains(_pemMarker, StringComparison.Ordinal))
        {
            roots.ImportFromPem(content);
            return roots;
        }

#if NET9_0_OR_GREATER
        // Only use the format-specific API for an identified single X.509 certificate.
        // Do not route binary bundles or key-bearing containers through this loader.
        var encoded = File.ReadAllBytes(path);
        // Empty input makes GetCertContentType throw ArgumentException instead of the importer error.
        if (encoded.Length > 0 && IsCertificate(encoded))
        {
            roots.Add(X509CertificateLoader.LoadCertificate(encoded));
            return roots;
        }
#endif
        AddBinaryRoots(roots, path);
        return roots;
    }

#if NET9_0_OR_GREATER
    private static bool IsCertificate(byte[] encoded)
    {
        try
        {
            return X509Certificate2.GetCertContentType(encoded) == X509ContentType.Cert;
        }
        catch (CryptographicException)
        {
            // Leave rejection of unrecognized inputs to the original importer.
            return false;
        }
    }
#endif

    // .NET 8 has no X509CertificateLoader. Keep the original container selection,
    // key storage defaults and multi-certificate imports (including PKCS#7).
#pragma warning disable SYSLIB0057
    private static X509Certificate2 LoadSingle(string path) => new(path);

    private void AddBinaryRoots(X509Certificate2Collection roots, string path)
    {
        if (_binaryBundle)
            roots.Import(path);
        else
            roots.Add(LoadSingle(path));
    }
#pragma warning restore SYSLIB0057
}
