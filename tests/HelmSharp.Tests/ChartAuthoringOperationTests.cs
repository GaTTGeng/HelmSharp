using HelmSharp.Action;

namespace HelmSharp.Tests;

public sealed class ChartAuthoringOperationTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("helmsharp-create-");

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public async Task Create_UsesAnExistingEmptyDirectoryAndReportsItsPath()
    {
        var target = _root.CreateSubdirectory("demo").FullName;
        var result = await ChartAuthoringOperation.CreateAsync("demo", _root.FullName);
        Assert.Equal(0, result.ExitCode);
        Assert.Empty(result.StandardError);
        Assert.Equal($"Created chart: {target}", result.StandardOutput);
        Assert.Contains("name: demo", await File.ReadAllTextAsync(Path.Combine(target, "Chart.yaml")));
        Assert.True(File.Exists(Path.Combine(target, "templates", "deployment.yaml")));
    }

    [Fact]
    public async Task Starter_RewritesContentButKeepsRelativePathsAndSource()
    {
        var starter = _root.CreateSubdirectory("sample");
        var nested = starter.CreateSubdirectory("templates").FullName;
        var file = Path.Combine(nested, "sample.yaml");
        await File.WriteAllTextAsync(file, "sample.SAMPLE.sample\n");
        var client = new HelmClient(new UnusedOptions(), (_, _, _, _) => throw new InvalidOperationException("cluster access"));

        var result = await client.CreateAsync("demo", _root.FullName, starter.FullName);

        var target = Path.Combine(_root.FullName, "demo");
        Assert.Equal($"Created chart: {target}", result.StandardOutput);
        Assert.Equal("demo.SAMPLE.demo\n", await File.ReadAllTextAsync(Path.Combine(target, "templates", "sample.yaml")));
        Assert.Equal("sample.SAMPLE.sample\n", await File.ReadAllTextAsync(file));
        Assert.False(File.Exists(Path.Combine(target, "Chart.yaml")));
    }

    [Fact]
    public async Task MissingStarter_LeavesTheCreatedTargetEmpty()
    {
        var starter = Path.Combine(_root.FullName, "missing");
        var error = await Assert.ThrowsAsync<DirectoryNotFoundException>(
            () => ChartAuthoringOperation.CreateAsync("demo", _root.FullName, starter));
        Assert.Equal($"Starter chart directory not found: {starter}", error.Message);
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(_root.FullName, "demo")));
    }

    [Fact]
    public async Task NonEmptyTarget_IsRejectedBeforeStarterLookupOrCancellation()
    {
        var target = _root.CreateSubdirectory("demo").FullName;
        var existing = Path.Combine(target, "Chart.yaml");
        await File.WriteAllTextAsync(existing, "unchanged");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ChartAuthoringOperation.CreateAsync(
            "demo", _root.FullName, Path.Combine(_root.FullName, "missing"), new CancellationToken(true)));
        Assert.Equal($"Directory '{target}' already exists and is not empty", error.Message);
        Assert.Equal("unchanged", await File.ReadAllTextAsync(existing));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancellation_StopsAtFirstFileIoWithoutRemovingDirectories(bool useStarter)
    {
        var token = new CancellationToken(true);
        var starter = _root.CreateSubdirectory("source").FullName;
        await File.WriteAllTextAsync(Path.Combine(starter, "Chart.yaml"), "name: source");
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ChartAuthoringOperation.CreateAsync("demo", _root.FullName, useStarter ? starter : null, token));
        Assert.Equal(token, error.CancellationToken);
        var target = Path.Combine(_root.FullName, "demo");
        Assert.Empty(Directory.GetFiles(target));
        Assert.Equal(!useStarter, Directory.Exists(Path.Combine(target, "templates")));
    }

    private sealed class UnusedOptions : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Chart creation does not read options.");
    }
}
