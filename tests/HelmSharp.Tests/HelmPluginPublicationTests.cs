using HelmSharp.Action;

namespace HelmSharp.Tests;

public sealed class HelmPluginPublicationTests : IDisposable
{
    private readonly string _work = Path.Combine(Path.GetTempPath(), "helmsharp-publish", Guid.NewGuid().ToString("N"));
    private string Root => Path.Combine(_work, "plugins");
    private string Target => Path.Combine(Root, "notes");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InterruptedWriteIsInvisibleAndLeavesNoReservation(bool cancel)
    {
        using var cancellation = new CancellationTokenSource();
        var manager = new HelmPluginManager(Root);
        var observer = new HelmPluginManager(Root);
        async Task WritePart(string stage)
        {
            Assert.Equal(Root, Path.GetDirectoryName(stage));
            await File.WriteAllTextAsync(Path.Combine(stage, "notes.txt"), "partial document");
            Assert.False(Directory.Exists(Target));
            Assert.Empty(observer.List());

            // The final name is absent and the stage is not a valid plugin name.
            var missing = await observer.RunAsync("notes", []);
            Assert.Equal(1, missing.ExitCode);
            Assert.Contains("not installed", missing.StandardError);
            await Assert.ThrowsAsync<ArgumentException>(() => observer.RunAsync(Path.GetFileName(stage), []));

            if (cancel)
                cancellation.Cancel();
            else
                throw new IOException("Interrupted fixture write.");
        }

        var install = manager.PublishAsync("notes", WritePart, cancellation.Token);
        if (cancel)
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => install);
        else
            Assert.Equal("Interrupted fixture write.", (await Assert.ThrowsAsync<IOException>(() => install)).Message);

        Assert.Empty(Directory.EnumerateFileSystemEntries(Root));
        Assert.Equal(Target, await manager.InstallAsync("notes", await CreateSourceAsync()));
        AssertCompleteInstall(observer);
    }

    [Fact]
    public async Task ContendingWritersKeepOnlyTheFirstCompleteInstall()
    {
        var first = new HelmPluginManager(Root);
        var second = new HelmPluginManager(Root);
        var source = await CreateSourceAsync();

        // Deterministically interleave two installs without depending on task scheduling.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            first.PublishAsync("notes", async stage =>
            {
                await File.WriteAllTextAsync(Path.Combine(stage, "other.txt"), "other document");
                await second.InstallAsync("notes", source);
                Assert.Equal(Target, Assert.Single(first.List()).Path);
                Assert.True(Directory.Exists(stage));
            }, CancellationToken.None));

        AssertCompleteInstall(first);
        Assert.False(File.Exists(Path.Combine(Target, "other.txt")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => first.InstallAsync("notes", source));
        AssertCompleteInstall(second);
    }

    [Fact]
    public async Task FailedRenamePreservesExistingFileAndRemovesOnlyTheStage()
    {
        var manager = new HelmPluginManager(Root);
        await File.WriteAllTextAsync(Target, "existing document");
        var source = await CreateSourceAsync();

        await Assert.ThrowsAnyAsync<IOException>(() => manager.InstallAsync("notes", source));

        Assert.Equal("existing document", await File.ReadAllTextAsync(Target));
        Assert.Equal(Target, Assert.Single(Directory.EnumerateFileSystemEntries(Root)));
        Assert.Empty(manager.List());
    }

    private async Task<string> CreateSourceAsync()
    {
        var path = Directory.CreateDirectory(Path.Combine(_work, "source"));
        var docs = path.CreateSubdirectory("docs");
        await File.WriteAllTextAsync(Path.Combine(docs.FullName, "notes.txt"), "complete document");
        return path.FullName;
    }

    private void AssertCompleteInstall(HelmPluginManager manager)
    {
        Assert.Equal(Target, Assert.Single(Directory.EnumerateFileSystemEntries(Root)));
        var installed = Assert.Single(manager.List());
        Assert.Equal(Target, installed.Path);
        Assert.Equal("1.0.0", installed.Version);
        Assert.Equal("complete document", File.ReadAllText(Path.Combine(Target, "docs", "notes.txt")));
    }

    public void Dispose()
    {
        if (Directory.Exists(_work))
            Directory.Delete(_work, recursive: true);
    }
}
