using System.Security.Cryptography;

namespace HelmSharp.Action;

internal sealed class PluginContentVerification
{
    private readonly byte[]? _expected;
    private readonly Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask<bool>>? _verify;

    internal PluginContentVerification(HelmPluginInstallOptions options)
    {
        _verify = options.VerifyContentAsync;
        var digest = options.ExpectedSha256;
        if (digest is null)
        {
            if (options.RequireSha256)
                throw new ArgumentException("An expected plugin SHA-256 digest is required.", nameof(options));
            return;
        }

        const string prefix = "sha256:";
        if (digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            digest = digest[prefix.Length..];
        if (digest.Length != SHA256.HashSizeInBytes * 2 || !digest.All(char.IsAsciiHexDigit))
            throw new ArgumentException("Expected a 64-digit hexadecimal plugin SHA-256 digest.", nameof(options));
        _expected = Convert.FromHexString(digest);
    }

    internal bool Enabled => _expected is not null || _verify is not null;

    internal async Task VerifyAsync(byte[] bytes, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_expected is not null && !CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes), _expected))
            throw new InvalidDataException("Plugin download does not match the expected SHA-256 digest.");

        if (_verify is not null)
        {
            ct.ThrowIfCancellationRequested();
            bool accepted;
            try
            {
                // Do not expose the buffer that will be installed to a caller-provided verifier.
                accepted = await _verify(bytes.ToArray(), ct);
            }
            catch (OperationCanceledException)
            {
                throw new OperationCanceledException(ct);
            }
            catch (Exception)
            {
                // Verifier errors may contain private details. Do not retain the original exception.
                throw new InvalidDataException("Plugin content verification failed.");
            }

            if (!accepted)
                throw new InvalidDataException("Plugin content was rejected by the verifier.");
        }

        ct.ThrowIfCancellationRequested();
    }
}
