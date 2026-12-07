using System.Text;

namespace HelmSharp.ApiIndex;

/// <summary>
/// Options controlling generation of public API index Markdown files on disk.
/// </summary>
public sealed record ApiIndexGenerationOptions(
    string RepositoryRoot,
    string EnglishOutputDirectory,
    string ChineseOutputDirectory,
    string Configuration = "Release",
    string SourceBaseUrl = ApiIndexRenderOptions.DefaultSourceBaseUrl,
    string? ProjectFilter = null);

/// <summary>
/// Result of a public API index generation run.
/// </summary>
public sealed record ApiIndexGenerationResult(
    IReadOnlyList<string> WrittenFiles,
    IReadOnlyList<string> RemovedFiles);

/// <summary>
/// Loads Roslyn public-symbol inventories for supported HelmSharp projects and writes
/// deterministic bilingual public API index Markdown files.
/// </summary>
public static class ApiIndexGenerator
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static async Task<ApiIndexGenerationResult> GenerateAsync(
        ApiIndexGenerationOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.RepositoryRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.EnglishOutputDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ChineseOutputDirectory);

        var repoRoot = Path.GetFullPath(options.RepositoryRoot);
        var loadOptions = new ProjectInventoryLoadOptions(
            Configuration: options.Configuration,
            RepositoryRoot: repoRoot);

        IReadOnlyList<ApiProjectInventory> inventories;
        var pruneStaleFiles = string.IsNullOrWhiteSpace(options.ProjectFilter);

        if (pruneStaleFiles)
        {
            inventories = await MsBuildProjectInventoryLoader
                .LoadSupportedProjectsAsync(repoRoot, loadOptions, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            var projectFiles = SupportedProjects.DiscoverProjectFiles(repoRoot);
            var matched = projectFiles
                .Where(p => string.Equals(
                    Path.GetFileNameWithoutExtension(p),
                    options.ProjectFilter,
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (matched.Length == 0)
            {
                throw new InvalidOperationException(
                    $"No supported HelmSharp project matched filter '{options.ProjectFilter}'.");
            }

            var list = new List<ApiProjectInventory>(matched.Length);
            foreach (var projectFile in matched)
            {
                var inv = await MsBuildProjectInventoryLoader
                    .LoadProjectAsync(projectFile, loadOptions, cancellationToken)
                    .ConfigureAwait(false);
                list.Add(inv);
            }

            inventories = list;
        }

        return WritePages(
            inventories,
            options.EnglishOutputDirectory,
            options.ChineseOutputDirectory,
            options.SourceBaseUrl,
            pruneStaleFiles);
    }

    public static ApiIndexGenerationResult WritePages(
        IReadOnlyList<ApiProjectInventory> inventories,
        string englishOutputDirectory,
        string chineseOutputDirectory,
        string sourceBaseUrl = ApiIndexRenderOptions.DefaultSourceBaseUrl,
        bool pruneStaleFiles = false)
    {
        ArgumentNullException.ThrowIfNull(inventories);
        ArgumentException.ThrowIfNullOrWhiteSpace(englishOutputDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(chineseOutputDirectory);

        var enDir = Path.GetFullPath(englishOutputDirectory);
        var zhDir = Path.GetFullPath(chineseOutputDirectory);
        Directory.CreateDirectory(enDir);
        Directory.CreateDirectory(zhDir);

        var enOptions = new ApiIndexRenderOptions(ApiIndexLanguage.English, sourceBaseUrl);
        var zhOptions = new ApiIndexRenderOptions(ApiIndexLanguage.Chinese, sourceBaseUrl);

        var writtenFiles = new List<string>(inventories.Count * 2);
        var expectedFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var inventory in inventories.OrderBy(i => i.ProjectName, StringComparer.Ordinal))
        {
            var fileName = $"{ApiIndexMarkdownRenderer.GetPackageSlug(inventory.ProjectName)}.md";
            expectedFileNames.Add(fileName);

            var enPath = Path.Combine(enDir, fileName);
            var zhPath = Path.Combine(zhDir, fileName);

            File.WriteAllText(enPath, ApiIndexMarkdownRenderer.Render(inventory, enOptions), Utf8NoBom);
            File.WriteAllText(zhPath, ApiIndexMarkdownRenderer.Render(inventory, zhOptions), Utf8NoBom);

            writtenFiles.Add(enPath);
            writtenFiles.Add(zhPath);
        }

        var removedFiles = new List<string>();
        if (pruneStaleFiles)
        {
            PruneStaleMarkdownFiles(enDir, expectedFileNames, removedFiles);
            PruneStaleMarkdownFiles(zhDir, expectedFileNames, removedFiles);
        }

        return new ApiIndexGenerationResult(writtenFiles, removedFiles);
    }

    private static void PruneStaleMarkdownFiles(
        string directory,
        HashSet<string> expectedFileNames,
        List<string> removedFiles)
    {
        foreach (var file in Directory.EnumerateFiles(directory, "*.md", SearchOption.TopDirectoryOnly)
            .OrderBy(p => p, StringComparer.Ordinal))
        {
            var name = Path.GetFileName(file);
            if (!expectedFileNames.Contains(name))
            {
                File.Delete(file);
                removedFiles.Add(file);
            }
        }
    }
}
