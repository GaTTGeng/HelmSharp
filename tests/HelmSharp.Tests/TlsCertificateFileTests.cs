using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using HelmSharp.Registry;
using HelmSharp.Repo;

namespace HelmSharp.Tests;

/// <summary>Exercises the actual handler factories without opening a connection.</summary>
public sealed class TlsCertificateFileTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("tls-files-");
    private string CertificatePath => Path.Combine(_directory.FullName, "cert.data");

    [Theory]
    [InlineData(X509ContentType.Cert)]
    [InlineData(X509ContentType.Pkcs12)]
    public void BinaryClientFilesUseContentRatherThanExtension(X509ContentType format)
    {
        using var authority = new TestAuthority("Client");
        Assert.False(authority.Leaf.HasPrivateKey);
        File.WriteAllBytes(CertificatePath, authority.Leaf.Export(format));

        using var registry = OciRegistryTransport.CreateDefaultHandler(new OciRegistryTransportOptions
        {
            ClientCertificateFilePath = CertificatePath
        });
        using var repository = Repository(new HelmRepository { CertFile = CertificatePath });

        using var registryCert = Assert.IsType<X509Certificate2>(Assert.Single(registry.SslOptions.ClientCertificates!.Cast<X509Certificate>()));
        using var repositoryCert = Assert.IsType<X509Certificate2>(Assert.Single(repository.ClientCertificates.Cast<X509Certificate>()));
        Assert.Equal(authority.Leaf.RawData, registryCert.RawData);
        Assert.Equal(authority.Leaf.RawData, repositoryCert.RawData);
        Assert.False(registryCert.HasPrivateKey);
        Assert.False(repositoryCert.HasPrivateKey);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FileTrustIsScopedAndRegistryRootsAreAdditive(bool pemBundle)
    {
        using var first = new TestAuthority("First");
        using var second = new TestAuthority("Second");
        using var supplied = new TestAuthority("Supplied");
        using var other = new TestAuthority("Other");
        if (pemBundle)
            File.WriteAllText(CertificatePath, first.Root.ExportCertificatePem() + "\n" + second.Root.ExportCertificatePem());
        else
            File.WriteAllBytes(CertificatePath, first.Root.RawData);

        var additional = new X509Certificate2Collection(supplied.Root);
        using var registry = OciRegistryTransport.CreateDefaultHandler(new OciRegistryTransportOptions
        {
            CaFilePath = CertificatePath, CustomTrustedRoots = additional
        });
        using var repository = Repository(new HelmRepository { CaFile = CertificatePath });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://registry.example/");
        var registryCheck = registry.SslOptions.RemoteCertificateValidationCallback!;
        var repoCheck = repository.ServerCertificateCustomValidationCallback!;
        const SslPolicyErrors chain = SslPolicyErrors.RemoteCertificateChainErrors;

        Assert.True(registryCheck(registry, first.Leaf, null, chain));
        Assert.True(repoCheck(request, first.Leaf, null, chain));
        Assert.Equal(pemBundle, registryCheck(registry, second.Leaf, null, chain));
        Assert.Equal(pemBundle, repoCheck(request, second.Leaf, null, chain));
        Assert.True(registryCheck(registry, supplied.Leaf, null, chain));
        Assert.False(repoCheck(request, supplied.Leaf, null, chain));
        Assert.False(registryCheck(registry, other.Leaf, null, chain));
        Assert.False(repoCheck(request, other.Leaf, null, chain));
        Assert.False(registryCheck(registry, first.Leaf, null, SslPolicyErrors.RemoteCertificateNameMismatch));
        Assert.False(repoCheck(request, first.Leaf, null, SslPolicyErrors.RemoteCertificateNameMismatch));
        Assert.Same(supplied.Root, Assert.Single(additional.Cast<X509Certificate2>()));
    }

    [Fact]
    public void RepositoryPreservesMultipleRootsInBinaryBundles()
    {
        using var first = new TestAuthority("First");
        using var second = new TestAuthority("Second");
        var bundle = new X509Certificate2Collection { first.Root, second.Root };
        File.WriteAllBytes(CertificatePath, bundle.Export(X509ContentType.Pkcs7)!);

        using var repository = Repository(new HelmRepository { CaFile = CertificatePath });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://repository.example/");
        var check = repository.ServerCertificateCustomValidationCallback!;
        Assert.True(check(request, first.Leaf, null, SslPolicyErrors.RemoteCertificateChainErrors));
        Assert.True(check(request, second.Leaf, null, SslPolicyErrors.RemoteCertificateChainErrors));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a certificate")]
    public void InvalidCaFilesKeepTheImporterException(string content)
    {
        File.WriteAllText(CertificatePath, content);
        Assert.ThrowsAny<CryptographicException>(() => Repository(new HelmRepository { CaFile = CertificatePath }));
        Assert.ThrowsAny<CryptographicException>(() => OciRegistryTransport.CreateDefaultHandler(
            new OciRegistryTransportOptions { CaFilePath = CertificatePath }));
    }

    [Fact]
    public void MissingFilesAndUnpairedPemKeepTheirExceptionCategories()
    {
        Assert.Throws<FileNotFoundException>(() => Repository(new HelmRepository { CaFile = CertificatePath }));
        Assert.Throws<FileNotFoundException>(() => OciRegistryTransport.CreateDefaultHandler(
            new OciRegistryTransportOptions { CaFilePath = CertificatePath }));

        // A PEM certificate alone is not a certificate/key pair.
        using var authority = new TestAuthority("NoKey");
        File.WriteAllText(CertificatePath, authority.Leaf.ExportCertificatePem());
        Assert.ThrowsAny<CryptographicException>(() => Repository(new HelmRepository { CertFile = CertificatePath }));
        Assert.ThrowsAny<CryptographicException>(() => OciRegistryTransport.CreateDefaultHandler(
            new OciRegistryTransportOptions { ClientCertificateFilePath = CertificatePath }));
    }

    private static HttpClientHandler Repository(HelmRepository configuration) =>
        Assert.IsType<HttpClientHandler>(HelmChartRepository.CreateConfiguredRepositoryHandler(configuration));

    // Signing material is ephemeral. Only synthetic public certificates leave this fixture.
    private sealed class TestAuthority : IDisposable
    {
        internal X509Certificate2 Root { get; }
        internal X509Certificate2 Leaf { get; }

        internal TestAuthority(string name)
        {
            using var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var ca = new CertificateRequest("CN=" + name, signer, HashAlgorithmName.SHA256);
            ca.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            var now = DateTimeOffset.UtcNow;
            using var issuer = ca.CreateSelfSigned(now.AddDays(-2), now.AddDays(2));
            Root = X509Certificate2.CreateFromPem(issuer.ExportCertificatePem());
            using var subject = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var request = new CertificateRequest("CN=registry.example", subject, HashAlgorithmName.SHA256);
            Leaf = request.Create(issuer, now.AddDays(-1), now.AddDays(1), [1]);
        }

        public void Dispose()
        {
            Leaf.Dispose();
            Root.Dispose();
        }
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
