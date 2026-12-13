using System.Net;
using System.Security.Cryptography;
using System.Text;
using HelmSharp.Action;

namespace HelmSharp.Tests;

public sealed class HelmPluginIntegrityTests : IDisposable
{
    private const string Source = "https://packages.example.org/releases/demo";
    private const string AbcDigest = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
    private const string Detail = "private fixture detail";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "helmsharp-integrity", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task ChecksFinalDownloadAfterRedirect_BeforeCreatingDestination()
    {
        using var handler = new FixtureHandler(uri => uri.AbsolutePath == "/releases/demo"
            ? new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("current", UriKind.Relative) } }
            : Text());
        var calls = 0;
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            HttpMessageHandler = handler,
            ExpectedSha256 = "sha256:" + AbcDigest.ToUpperInvariant(),
            RequireSha256 = true,
            VerifyContentAsync = (bytes, _) =>
            {
                calls++;
                return ValueTask.FromResult(bytes.Span.SequenceEqual("abc"u8) && !Directory.Exists(Path.Combine(_root, "demo")));
            }
        });

        var path = await manager.InstallAsync("demo", Source);

        Assert.Equal(2, handler.Requests);
        Assert.Equal(1, calls);
        Assert.Equal("abc"u8.ToArray(), await File.ReadAllBytesAsync(Path.Combine(path, "plugin.sh")));
        Assert.Single(manager.List());
        Assert.Equal(path, Assert.Single(Directory.EnumerateFileSystemEntries(_root)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sha256:")]
    [InlineData("1234")]
    public void MissingOrInvalidRequiredDigest_FailsBeforeTransportAndRootCreation(string? digest)
    {
        using var handler = new FixtureHandler(_ => Text());
        Assert.Throws<ArgumentException>(() => new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            HttpMessageHandler = handler,
            RequireSha256 = true,
            ExpectedSha256 = digest,
            VerifyContentAsync = (_, _) => ValueTask.FromResult(true)
        }));
        Assert.Equal(0, handler.Requests);
        Assert.False(Directory.Exists(_root));
    }

    [Theory]
    [InlineData("")]
    [InlineData(".tgz")]
    [InlineData(".tar.gz")]
    public async Task MismatchStopsBeforeVerifierOrAnyInstallationWork(string suffix)
    {
        using var handler = new FixtureHandler(_ => Text());
        var called = false;
        var wrong = Convert.ToHexString(SHA256.HashData("different fixture"u8));
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            HttpMessageHandler = handler,
            ExpectedSha256 = wrong,
            VerifyContentAsync = (_, _) => { called = true; return ValueTask.FromResult(true); }
        });

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => manager.InstallAsync("demo", Source + suffix));

        Assert.Contains("SHA-256", error.Message);
        Assert.DoesNotContain(wrong, error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(AbcDigest, error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(called);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IncompleteResponseFailsEvenIfTheReceivedBytesMatch(bool partialStatus)
    {
        using var handler = new FixtureHandler(_ =>
        {
            var response = Text();
            if (partialStatus)
                response.StatusCode = HttpStatusCode.PartialContent;
            else
                response.Content.Headers.ContentLength = 4;
            return response;
        });
        var manager = Pinned(handler);

        await Assert.ThrowsAsync<InvalidDataException>(() => manager.InstallAsync("demo", Source));

        Assert.Empty(manager.List());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VerifiedScriptPreservesOriginalBytes_AndLegacyScriptKeepsTextConversion(bool pinned)
    {
        var raw = Encoding.Unicode.GetBytes("text fixture");
        using var handler = new FixtureHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("text fixture", Encoding.Unicode)
        });
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            HttpMessageHandler = handler,
            ExpectedSha256 = pinned ? Convert.ToHexString(SHA256.HashData(raw)) : null
        });

        var path = await manager.InstallAsync("demo", Source);

        var bytes = await File.ReadAllBytesAsync(Path.Combine(path, "plugin.sh"));
        Assert.Equal(pinned ? raw : Encoding.UTF8.GetBytes("text fixture"), bytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifierRejectionOrFailureCannotApproveContent(bool throws)
    {
        using var handler = new FixtureHandler(_ => Text());
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            HttpMessageHandler = handler,
            ExpectedSha256 = throws ? null : AbcDigest,
            VerifyContentAsync = (_, _) => throws ? throw new InvalidOperationException(Detail) : ValueTask.FromResult(false)
        });

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => manager.InstallAsync("demo", Source));

        Assert.DoesNotContain(Detail, error.ToString());
        Assert.Empty(manager.List());
    }

    [Fact]
    public async Task CancellationDuringVerificationDoesNotReserveTheName()
    {
        using var handler = new FixtureHandler(_ => Text());
        using var cancellation = new CancellationTokenSource();
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            HttpMessageHandler = handler,
            ExpectedSha256 = AbcDigest,
            VerifyContentAsync = (_, _) =>
            {
                cancellation.Cancel();
                return ValueTask.FromResult(true);
            }
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            manager.InstallAsync("demo", Source, cancellation.Token));
        Assert.Empty(manager.List());
        await Pinned(handler).InstallAsync("demo", Source);
    }

    [Fact]
    public async Task TransportErrorsDoNotIncludePrivateDetails()
    {
        using var handler = new FixtureHandler(_ => throw new HttpRequestException(Detail));
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => Pinned(handler).InstallAsync("demo", Source));
        Assert.DoesNotContain(Detail, error.ToString());
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
    }

    [Fact]
    public async Task LocalDirectoriesDoNotSkipVerification()
    {
        using var handler = new FixtureHandler(_ => Text());
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            HttpMessageHandler = handler,
            ExpectedSha256 = AbcDigest,
            AllowLocalDirectories = true
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.InstallAsync("demo", _root));
        Assert.Equal(0, handler.Requests);
        Assert.Empty(manager.List());
    }

    private HelmPluginManager Pinned(HttpMessageHandler handler) => new(_root,
        new HelmPluginInstallOptions { HttpMessageHandler = handler, ExpectedSha256 = AbcDigest });

    private static HttpResponseMessage Text() => new(HttpStatusCode.OK) { Content = new StringContent("abc") };

    private sealed class FixtureHandler(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests++;
            return Task.FromResult(respond(request.RequestUri!));
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}
