namespace HelmSharp.ApiIndex;

/// <summary>
/// Command-line entry point for generating deterministic Roslyn public API index pages.
/// </summary>
public static class Program
{
    public static Task<int> Main(string[] args)
    {
        return RunAsync(args, Console.Out, Console.Error);
    }

    public static async Task<int> RunAsync(
        string[] args,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        string? repoRoot = null;
        string? outputEn = null;
        string? outputZh = null;
        string configuration = "Release";
        string sourceBaseUrl = ApiIndexRenderOptions.DefaultSourceBaseUrl;
        string? projectFilter = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "-h":
                case "--help":
                    WriteUsage(stdout);
                    return 0;

                case "--repo-root":
                    if (!TryReadOptionValue(args, ref i, arg, stderr, out repoRoot))
                    {
                        return 2;
                    }

                    break;

                case "--output-en":
                    if (!TryReadOptionValue(args, ref i, arg, stderr, out outputEn))
                    {
                        return 2;
                    }

                    break;

                case "--output-zh":
                    if (!TryReadOptionValue(args, ref i, arg, stderr, out outputZh))
                    {
                        return 2;
                    }

                    break;

                case "--configuration":
                    if (!TryReadOptionValue(args, ref i, arg, stderr, out var cfg))
                    {
                        return 2;
                    }

                    configuration = cfg!;
                    break;

                case "--source-base-url":
                    if (!TryReadOptionValue(args, ref i, arg, stderr, out var url))
                    {
                        return 2;
                    }

                    sourceBaseUrl = url!;
                    break;

                case "--project":
                    if (!TryReadOptionValue(args, ref i, arg, stderr, out projectFilter))
                    {
                        return 2;
                    }

                    break;

                default:
                    await stderr.WriteLineAsync($"Unknown argument: '{arg}'.").ConfigureAwait(false);
                    WriteUsage(stderr);
                    return 2;
            }
        }

        try
        {
            var resolvedRepoRoot = string.IsNullOrWhiteSpace(repoRoot)
                ? FindRepositoryRoot(Directory.GetCurrentDirectory())
                : Path.GetFullPath(repoRoot);

            var resolvedEn = string.IsNullOrWhiteSpace(outputEn)
                ? Path.Combine(resolvedRepoRoot, "docs", "api", "generated")
                : Path.GetFullPath(outputEn);

            var resolvedZh = string.IsNullOrWhiteSpace(outputZh)
                ? Path.Combine(resolvedRepoRoot, "docs", "zh", "api", "generated")
                : Path.GetFullPath(outputZh);

            var options = new ApiIndexGenerationOptions(
                RepositoryRoot: resolvedRepoRoot,
                EnglishOutputDirectory: resolvedEn,
                ChineseOutputDirectory: resolvedZh,
                Configuration: configuration,
                SourceBaseUrl: sourceBaseUrl,
                ProjectFilter: projectFilter);

            var result = await ApiIndexGenerator.GenerateAsync(options, cancellationToken).ConfigureAwait(false);
            await stdout.WriteLineAsync(
                $"Generated {result.WrittenFiles.Count} API index page(s) in {resolvedEn} and {resolvedZh}.")
                .ConfigureAwait(false);

            return 0;
        }
        catch (Exception ex)
        {
            await stderr.WriteLineAsync($"Error generating API index: {ex.Message}").ConfigureAwait(false);
            return 1;
        }
    }

    private static bool TryReadOptionValue(
        string[] args,
        ref int index,
        string optionName,
        TextWriter stderr,
        out string? value)
    {
        if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
        {
            stderr.WriteLine($"Option '{optionName}' requires a value.");
            value = null;
            return false;
        }

        index++;
        value = args[index];
        return true;
    }

    private static string FindRepositoryRoot(string startDirectory)
    {
        var current = new DirectoryInfo(Path.GetFullPath(startDirectory));
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "HelmSharp.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            $"Could not locate HelmSharp.sln above '{startDirectory}'. Pass --repo-root explicitly.");
    }

    private static void WriteUsage(TextWriter writer)
    {
        writer.WriteLine("Usage: dotnet run --project tools/HelmSharp.ApiIndex -- [options]");
        writer.WriteLine();
        writer.WriteLine("Options:");
        writer.WriteLine("  --repo-root <path>         Repository root containing HelmSharp.sln (auto-detected by default)");
        writer.WriteLine("  --output-en <path>         English output directory (default: <repo-root>/docs/api/generated)");
        writer.WriteLine("  --output-zh <path>         Chinese output directory (default: <repo-root>/docs/zh/api/generated)");
        writer.WriteLine("  --configuration <config>   MSBuild configuration (default: Release)");
        writer.WriteLine($"  --source-base-url <url>    Source link base URL (default: {ApiIndexRenderOptions.DefaultSourceBaseUrl})");
        writer.WriteLine("  --project <name>           Optional single project name filter (e.g. HelmSharp.Action)");
        writer.WriteLine("  -h, --help                 Show this help message");
    }
}
