using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using HelmSharp.Action;
using HelmSharp.Chart;

namespace HelmSharp.Tests;

public sealed class HelmPluginArchiveTests : IDisposable
{
    private const string Source = "https://packages.example.org/releases/notes";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "helmsharp-archives", Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData(".zip")]
    [InlineData(".ZIP")]
    [InlineData(".tgz")]
    [InlineData(".tar.gz")]
    public async Task InstallAsync_ValidatesAndExtractsPinnedDocuments(string suffix)
    {
        var bytes = suffix.Equals(".zip", StringComparison.OrdinalIgnoreCase) ? Zip() : TarGzip(suffix == ".tgz");
        using var handler = new FixtureHandler(bytes);
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions
        {
            HttpMessageHandler = handler,
            ExpectedSha256 = Convert.ToHexString(SHA256.HashData(bytes))
        });

        var path = await manager.InstallAsync("notes", Source + suffix);

        Assert.Equal(Path.Combine(_root, "notes"), path);
        Assert.Equal("sample text", await File.ReadAllTextAsync(Path.Combine(path, "docs", "readme.txt")));
        Assert.Empty(await File.ReadAllBytesAsync(Path.Combine(path, "empty.txt")));
        Assert.True(Directory.Exists(Path.Combine(path, "examples")));
        Assert.True(File.Exists(Path.Combine(path, "plugin.json")));
        Assert.False(File.Exists(Path.Combine(path, "plugin.sh")));
        Assert.Single(manager.List());
        Assert.Equal(path, Assert.Single(Directory.EnumerateFileSystemEntries(_root)));
    }

    [Fact]
    public async Task InstallAsync_RejectsAFormatMismatchBeforeCreatingTheDestination()
    {
        using var handler = new FixtureHandler(Zip());
        var manager = new HelmPluginManager(_root, new HelmPluginInstallOptions { HttpMessageHandler = handler });
        await Assert.ThrowsAsync<InvalidDataException>(() => manager.InstallAsync("notes", Source + ".tgz"));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
    }

    [Fact]
    public void ExpectedFormatRejectsMissingOrInconsistentSignatures()
    {
        Assert.Throws<InvalidDataException>(() => PluginArchive.CheckFormat(PluginFormat.Zip, []));
        Assert.Throws<InvalidDataException>(() => PluginArchive.CheckFormat(PluginFormat.TarGzip, "sample"u8));
        Assert.Throws<InvalidDataException>(() => PluginArchive.CheckFormat(PluginFormat.Script, Zip()));
        Assert.Throws<InvalidDataException>(() => PluginArchive.CheckFormat(PluginFormat.Zip, TarGzip()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NormalDocumentsRespectSmallResourceBudgets(bool zip)
    {
        var format = zip ? PluginFormat.Zip : PluginFormat.TarGzip;
        var bytes = zip ? Zip() : TarGzip();
        using var content = new ByteArrayContent(bytes);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            PluginSourcePolicy.ReadArchiveAsync(content, CancellationToken.None, bytes.Length - 1));

        foreach (var limits in new HelmChartArchiveLimits[]
        {
            new() { MaxCompressedBytes = bytes.Length - 1 },
            new() { MaxEntryCount = 1 },
            new() { MaxEntryBytes = 2 },
            new() { MaxTotalExtractedBytes = 2 }
        })
        {
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                PluginArchive.ReadAsync(_root, format, bytes, CancellationToken.None, limits));
        }

        Assert.False(Directory.Exists(_root));
    }

    // Exercise policy decisions directly. Archive fixtures contain only ordinary files and directories.
    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData("/")]
    [InlineData("C:")]
    [InlineData("CON")]
    [InlineData("plugin.json")]
    [InlineData("notes.")]
    public void PlanRejectsNonPortableOrReservedNames(string name)
    {
        var plan = new PluginArchivePlan(_root);
        Assert.Throws<InvalidDataException>(() => plan.Add(name, []));
        Assert.False(Directory.Exists(_root));
    }

    [Fact]
    public void PlanRejectsCollisionsAndConflictingParents()
    {
        var plan = new PluginArchivePlan(_root);
        plan.Add("docs/readme.txt", []);
        Assert.Throws<InvalidDataException>(() => plan.Add("docs/README.txt", []));
        Assert.Throws<InvalidDataException>(() => plan.Add("docs", []));
        Assert.Throws<InvalidDataException>(() => plan.Add("docs/readme.txt/page.txt", []));
        Assert.False(Directory.Exists(_root));
    }

    [Theory]
    [InlineData(TarEntryType.SymbolicLink)]
    [InlineData(TarEntryType.HardLink)]
    [InlineData(TarEntryType.BlockDevice)]
    [InlineData(TarEntryType.Fifo)]
    public void TarAllowsOnlyOrdinaryEntries(TarEntryType type) =>
        Assert.Throws<InvalidDataException>(() => PluginArchive.IsTarDirectory(type));

    [Theory]
    [InlineData((int)FileAttributes.ReparsePoint)]
    [InlineData((int)FileAttributes.Device)]
    [InlineData(unchecked((int)0xa0000000))]
    public void ZipRejectsLinksAndDeviceAttributes(int attributes) =>
        Assert.Throws<InvalidDataException>(() => PluginArchive.IsZipDirectory(attributes, false));

    private static byte[] Zip()
    {
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            zip.CreateEntry("examples/");
            zip.CreateEntry("empty.txt");
            using var text = zip.CreateEntry("docs/readme.txt").Open();
            text.Write("sample text"u8);
        }

        return output.ToArray();
    }

    private static byte[] TarGzip(bool pax = false)
    {
        TarEntry Entry(TarEntryType type, string name) =>
            pax ? new PaxTarEntry(type, name) : new UstarTarEntry(type, name);
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
        using (var tar = new TarWriter(gzip, pax ? TarEntryFormat.Pax : TarEntryFormat.Ustar))
        {
            tar.WriteEntry(Entry(TarEntryType.Directory, "examples/"));
            tar.WriteEntry(Entry(TarEntryType.RegularFile, "empty.txt"));
            using var data = new MemoryStream("sample text"u8.ToArray());
            var text = Entry(TarEntryType.RegularFile, "docs/readme.txt");
            text.DataStream = data;
            tar.WriteEntry(text);
        }

        return output.ToArray();
    }

    private sealed class FixtureHandler(byte[] bytes) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}
