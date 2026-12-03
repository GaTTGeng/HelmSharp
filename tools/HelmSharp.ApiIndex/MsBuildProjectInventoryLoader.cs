using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace HelmSharp.ApiIndex;

/// <summary>
/// Options controlling how MSBuild projects are loaded for Roslyn public-symbol inventory extraction.
/// </summary>
public sealed record ProjectInventoryLoadOptions(
    string Configuration = "Release",
    string? RepositoryRoot = null,
    IReadOnlyList<string>? TargetFrameworks = null);

/// <summary>
/// Loads real MSBuild C# projects across all declared target frameworks and builds
/// their deterministic Roslyn public-symbol inventories.
/// </summary>
public static class MsBuildProjectInventoryLoader
{
    private static readonly object LocatorLock = new();
    private static bool _msBuildRegistered;

    public static void EnsureMsBuildRegistered()
    {
        if (_msBuildRegistered)
        {
            return;
        }

        lock (LocatorLock)
        {
            if (_msBuildRegistered)
            {
                return;
            }

            if (!MSBuildLocator.IsRegistered)
            {
                MSBuildLocator.RegisterDefaults();
            }

            _msBuildRegistered = true;
        }
    }

    public static async Task<ApiProjectInventory> LoadProjectAsync(
        string projectFilePath,
        ProjectInventoryLoadOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectFilePath);

        var fullProjectPath = Path.GetFullPath(projectFilePath);
        if (!File.Exists(fullProjectPath))
        {
            throw new FileNotFoundException($"Project file not found: {fullProjectPath}", fullProjectPath);
        }

        EnsureMsBuildRegistered();

        options ??= new ProjectInventoryLoadOptions();
        var targetFrameworks = options.TargetFrameworks is { Count: > 0 }
            ? options.TargetFrameworks.OrderBy(t => t, TargetFrameworkComparer.Instance).ToArray()
            : SupportedProjects.ReadTargetFrameworks(fullProjectPath);

        return await LoadProjectCoreAsync(fullProjectPath, targetFrameworks, options, cancellationToken)
            .ConfigureAwait(false);
    }

    public static async Task<IReadOnlyList<ApiProjectInventory>> LoadSupportedProjectsAsync(
        string repositoryRoot,
        ProjectInventoryLoadOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);

        var fullRoot = Path.GetFullPath(repositoryRoot);
        var projectFiles = SupportedProjects.DiscoverProjectFiles(fullRoot);
        if (projectFiles.Count == 0)
        {
            return Array.Empty<ApiProjectInventory>();
        }

        EnsureMsBuildRegistered();

        var effectiveOptions = (options ?? new ProjectInventoryLoadOptions()) with { RepositoryRoot = fullRoot };
        return await LoadProjectsCoreAsync(projectFiles, effectiveOptions, cancellationToken)
            .ConfigureAwait(false);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<ApiProjectInventory> LoadProjectCoreAsync(
        string fullProjectPath,
        IReadOnlyList<string> targetFrameworks,
        ProjectInventoryLoadOptions options,
        CancellationToken cancellationToken)
    {
        var projectName = Path.GetFileNameWithoutExtension(fullProjectPath);
        var compilations = new List<TargetCompilation>(targetFrameworks.Count);

        foreach (var tfm in targetFrameworks)
        {
            using var workspace = CreateWorkspace(options.Configuration, tfm, out var workspaceFailures);
            var project = await workspace.OpenProjectAsync(fullProjectPath, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            var compilation = await GetValidatedCompilationAsync(project, projectName, tfm, workspaceFailures, cancellationToken)
                .ConfigureAwait(false);

            compilations.Add(new TargetCompilation(tfm, compilation));
        }

        return RoslynApiInventoryBuilder.Build(
            projectName,
            fullProjectPath,
            compilations,
            options.RepositoryRoot);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<IReadOnlyList<ApiProjectInventory>> LoadProjectsCoreAsync(
        IReadOnlyList<string> projectFiles,
        ProjectInventoryLoadOptions options,
        CancellationToken cancellationToken)
    {
        var fullPaths = projectFiles.Select(Path.GetFullPath).ToArray();
        var projectTfms = fullPaths.ToDictionary(
            p => p,
            p => options.TargetFrameworks is { Count: > 0 }
                ? options.TargetFrameworks.OrderBy(t => t, TargetFrameworkComparer.Instance).ToArray()
                : SupportedProjects.ReadTargetFrameworks(p),
            StringComparer.OrdinalIgnoreCase);

        var distinctTfms = projectTfms.Values
            .SelectMany(t => t)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(t => t, TargetFrameworkComparer.Instance)
            .ToArray();

        var compilationsByProject = fullPaths.ToDictionary(
            p => p,
            _ => new List<TargetCompilation>(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var tfm in distinctTfms)
        {
            using var workspace = CreateWorkspace(options.Configuration, tfm, out var workspaceFailures);

            foreach (var fullProjectPath in fullPaths)
            {
                if (!projectTfms[fullProjectPath].Contains(tfm, StringComparer.Ordinal))
                {
                    continue;
                }

                var projectName = Path.GetFileNameWithoutExtension(fullProjectPath);
                workspaceFailures.Clear();

                var existing = workspace.CurrentSolution.Projects.FirstOrDefault(
                    p => !string.IsNullOrWhiteSpace(p.FilePath) &&
                         string.Equals(Path.GetFullPath(p.FilePath), fullProjectPath, StringComparison.OrdinalIgnoreCase));

                var project = existing ?? await workspace.OpenProjectAsync(fullProjectPath, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);

                var compilation = await GetValidatedCompilationAsync(project, projectName, tfm, workspaceFailures, cancellationToken)
                    .ConfigureAwait(false);

                compilationsByProject[fullProjectPath].Add(new TargetCompilation(tfm, compilation));
            }
        }

        return fullPaths
            .Select(p => RoslynApiInventoryBuilder.Build(
                Path.GetFileNameWithoutExtension(p),
                p,
                compilationsByProject[p],
                options.RepositoryRoot))
            .ToArray();
    }

    private static MSBuildWorkspace CreateWorkspace(
        string configuration,
        string targetFramework,
        out ConcurrentQueue<string> workspaceFailures)
    {
        var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Configuration"] = configuration,
            ["TargetFramework"] = targetFramework,
            ["GenerateDocumentationFile"] = "true"
        };

        var workspace = MSBuildWorkspace.Create(properties);
        var failures = new ConcurrentQueue<string>();
        workspace.RegisterWorkspaceFailedHandler(args =>
        {
            if (args.Diagnostic.Kind == WorkspaceDiagnosticKind.Failure)
            {
                failures.Enqueue(args.Diagnostic.Message);
            }
        });

        workspaceFailures = failures;
        return workspace;
    }

    private static async Task<Compilation> GetValidatedCompilationAsync(
        Project project,
        string projectName,
        string tfm,
        ConcurrentQueue<string> workspaceFailures,
        CancellationToken cancellationToken)
    {
        var compilation = await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Roslyn returned a null compilation for '{projectName}' ({tfm}).");

        var errors = compilation.GetDiagnostics(cancellationToken)
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToArray();

        if (errors.Length > 0)
        {
            var summary = string.Join(Environment.NewLine, errors.Take(10).Select(e => e.ToString()));
            var failureSnapshot = workspaceFailures.ToArray();
            var wsInfo = failureSnapshot.Length > 0
                ? $"{Environment.NewLine}MSBuild workspace diagnostics:{Environment.NewLine}{string.Join(Environment.NewLine, failureSnapshot.Take(5))}"
                : string.Empty;

            throw new InvalidOperationException(
                $"Compilation failed for '{projectName}' ({tfm}) with {errors.Length} error(s):{Environment.NewLine}{summary}{wsInfo}");
        }

        return compilation;
    }
}
