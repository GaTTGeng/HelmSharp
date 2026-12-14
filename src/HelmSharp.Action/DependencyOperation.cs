using System.Text;
using HelmSharp.Chart;
using HelmSharp.Repo;
using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Resolve, rebuild and list chart dependencies. Each write owns its repository and staging directory.</summary>
internal sealed class DependencyOperation(
    OperationContextFactory contexts,
    ChartResolver charts,
    Func<HelmRepositoryOptions?, HelmChartRepository> createChartRepository)
{
    public async Task<CommandResult> UpdateAsync(
        string chartPath,
        CancellationToken cancellationToken = default)
        => await UpdateAsync(
            new HelmDependencyUpdateRequest { ChartPath = chartPath },
            cancellationToken);

    public async Task<CommandResult> UpdateAsync(
        HelmDependencyUpdateRequest request,
        CancellationToken cancellationToken = default)
        => (await UpdateCoreAsync(request, cancellationToken)).ToCommand();

    internal async Task<DependencyRun> UpdateCoreAsync(
        HelmDependencyUpdateRequest request, CancellationToken cancellationToken, DistributionAttempt? attempt = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var chartPath = Path.GetFullPath(request.ChartPath);
        var options = await contexts.GetOptionsAsync(cancellationToken);
        var chart = await charts.LoadAsync(chartPath, cancellationToken, distribution: attempt);
        if (chart.Dependencies.Count == 0)
            return DependencyRun.Empty();

        var chartsDir = Path.Combine(chartPath, "charts");
        attempt?.Enter(DistributionStep.Resolve);
        var stagingDirectory = Path.Combine(chartPath, $".helmsharp-dependency-update-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDirectory);
        var output = attempt is null ? new StringBuilder() : null;
        var run = new DependencyRun();
        var resolvedDependencies = new List<HelmResolvedDependency>(chart.Dependencies.Count);
        var stagedArchives = new List<string>(chart.Dependencies.Count);
        var localDependencyNames = chart.Dependencies
            .Where(dependency => string.IsNullOrWhiteSpace(dependency.Repository))
            .Select(dependency => dependency.Name)
            .ToHashSet(StringComparer.Ordinal);
        var errors = new List<string>();

        try
        {
            using var repo = OpenRepository(
                request.RepositoryConfigPath, request.RepositoryCachePath, options.ArchiveLimits);
            var configuredRepositories = await repo.ListRepositoriesAsync(cancellationToken);
            var refreshedRepositories = new HashSet<string>(StringComparer.Ordinal);

            // Resolve every dependency before changing charts/ or Chart.lock.
            foreach (var dependency in chart.Dependencies)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    // Local/vendored deps (empty repository) are validated in place and never
                    // staged or deleted; only remote deps produce staged archives.
                    if (string.IsNullOrWhiteSpace(dependency.Repository))
                    {
                        var local = await ResolveVendoredDependencyAsync(
                            chartPath,
                            dependency.Name,
                            dependency.Version,
                            exactVersion: false,
                            options.ArchiveLimits,
                            cancellationToken);
                        output?.AppendLine(
                            $"Resolved local dependency: {dependency.Name} ({local.Version}) from charts/{dependency.Name}");
                        if (attempt is not null)
                            run.Dependencies.Add(new(dependency.Name, local.Version, dependency.Version ?? local.Version, null));
                        resolvedDependencies.Add(new HelmResolvedDependency(
                            dependency.Name,
                            dependency.Version ?? local.Version,
                            string.Empty));
                        continue;
                    }

                    var staged = await HelmDependencySource.StageAsync(
                        repo,
                        configuredRepositories,
                        refreshedRepositories,
                        chartPath,
                        dependency.Name,
                        dependency.Version,
                        dependency.Repository,
                        stagingDirectory,
                        verifyDigest: true,
                        refreshConfiguredRepository: !request.SkipRepositoryRefresh,
                        requireConfiguredCache: request.SkipRepositoryRefresh,
                        exactVersion: false,
                        options.ArchiveLimits,
                        cancellationToken);
                    output?.AppendLine(
                        $"Resolved dependency: {dependency.Name} ({staged.Version}) from {dependency.Repository}");

                    resolvedDependencies.Add(new HelmResolvedDependency(
                        dependency.Name,
                        staged.Version,
                        dependency.Repository));
                    if (attempt is not null)
                        run.Dependencies.Add(new(dependency.Name, staged.Version, staged.Version,
                            DependencyRun.Identity(dependency.Repository)));
                    stagedArchives.Add(staged.ArchivePath);
                }
                catch (Exception ex) when (attempt is null && ex is not OperationCanceledException)
                {
                    errors.Add($"Dependency '{dependency.Name}' failed: {ex.Message}");
                }
            }

            if (errors.Count > 0)
            {
                foreach (var error in errors)
                    output?.AppendLine($"Error: {error}");
                return DependencyRun.Failure(output!.ToString());
            }

            // Install archives before writing the new lock.
            var requestedDependencies = await HelmDependencyLockFile.LoadRequestedDependenciesAsync(
                chartPath,
                cancellationToken);
            var digest = HelmDependencyLockFile.ComputeDigest(requestedDependencies, resolvedDependencies);
            attempt?.Enter(DistributionStep.Install);
            await InstallStagedDependencyArchivesAsync(
                chartsDir,
                stagedArchives,
                localDependencyNames,
                output,
                attempt is null ? null : run.Archives,
                options.ArchiveLimits,
                cancellationToken);

            attempt?.Enter(DistributionStep.WriteLock);
            var lockChanged = await HelmDependencyLockFile.WriteIfChangedAsync(
                chartPath,
                resolvedDependencies,
                digest,
                cancellationToken);
            output?.AppendLine(lockChanged ? "Chart.lock updated." : "Chart.lock is already up to date.");
            return run.Complete(output?.ToString(), digest, lockChanged);
        }
        catch (Exception ex) when (attempt is null && ex is not OperationCanceledException)
        {
            return DependencyRun.Failure($"Dependency update failed: {ex.Message}{Environment.NewLine}{output}");
        }
        finally
        {
            if (Directory.Exists(stagingDirectory))
                Directory.Delete(stagingDirectory, recursive: true);
        }
    }

    public async Task<CommandResult> BuildAsync(
        string chartPath,
        CancellationToken cancellationToken = default)
        => await BuildAsync(
            new HelmDependencyBuildRequest { ChartPath = chartPath },
            cancellationToken);

    public async Task<CommandResult> BuildAsync(
        HelmDependencyBuildRequest request,
        CancellationToken cancellationToken = default)
        => (await BuildCoreAsync(request, cancellationToken)).ToCommand();

    internal async Task<DependencyRun> BuildCoreAsync(
        HelmDependencyBuildRequest request, CancellationToken cancellationToken, DistributionAttempt? attempt = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var chartPath = Path.GetFullPath(request.ChartPath);
        var options = await contexts.GetOptionsAsync(cancellationToken);

        attempt?.Enter(DistributionStep.Chart);
        // Validate Chart.lock against Chart.yaml before opening a repository or staging files.
        IReadOnlyList<Dictionary<string, object?>> requestedDependencies;
        HelmDependencyLock? lockFile;
        try
        {
            requestedDependencies = await HelmDependencyLockFile.LoadRequestedDependenciesAsync(
                chartPath,
                cancellationToken);
            if (requestedDependencies.Count == 0)
                return DependencyRun.Empty();

            attempt?.Enter(DistributionStep.Lock);
            lockFile = await HelmDependencyLockFile.LoadAsync(chartPath, cancellationToken);
        }
        catch (Exception ex) when (attempt is null && ex is not OperationCanceledException)
        {
            return DependencyRun.Failure($"Invalid Chart.lock: {ex.Message}");
        }

        if (lockFile is null)
            return DependencyRun.Failure("Chart.lock is missing. Run dependency update before dependency build.");

        string expectedLockDigest;
        try
        {
            expectedLockDigest = HelmDependencyLockFile.ComputeDigest(
                requestedDependencies,
                lockFile.Dependencies);
        }
        catch (Exception ex) when (attempt is null && ex is not OperationCanceledException)
        {
            return DependencyRun.Failure($"Chart.lock is inconsistent with Chart.yaml: {ex.Message}");
        }
        if (!string.Equals(lockFile.Digest, expectedLockDigest, StringComparison.OrdinalIgnoreCase))
        {
            return DependencyRun.Failure(
                "Chart.lock is out of sync with Chart.yaml. Run dependency update before dependency build.");
        }

        var chartsDirectory = Path.Combine(chartPath, "charts");
        attempt?.Enter(DistributionStep.Resolve);
        var stagingDirectory = Path.Combine(chartPath, $".helmsharp-dependency-build-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDirectory);
        var output = attempt is null ? new StringBuilder() : null;
        var run = new DependencyRun();
        var stagedArchives = new List<string>(lockFile.Dependencies.Count);
        var localDependencyNames = lockFile.Dependencies
            .Where(dependency => string.IsNullOrWhiteSpace(dependency.Repository))
            .Select(dependency => dependency.Name)
            .ToHashSet(StringComparer.Ordinal);
        var errors = new List<string>();

        try
        {
            using var repository = OpenRepository(
                request.RepositoryConfigPath, request.RepositoryCachePath, options.ArchiveLimits);
            var configuredRepositories = await repository.ListRepositoriesAsync(cancellationToken);
            var refreshedRepositories = new HashSet<string>(StringComparer.Ordinal);

            // Stage locked dependencies without refreshing repository indexes.
            foreach (var dependency in lockFile.Dependencies)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    // Vendored entries retain their declared constraint in the lock. Validate
                    // those directories in place; staged dependencies require the exact pin.
                    if (string.IsNullOrWhiteSpace(dependency.Repository))
                    {
                        var local = await ResolveVendoredDependencyAsync(
                            chartPath,
                            dependency.Name,
                            dependency.Version,
                            exactVersion: false,
                            options.ArchiveLimits,
                            cancellationToken);
                        if (attempt is not null)
                            run.Dependencies.Add(new(dependency.Name, local.Version, dependency.Version, null));
                        output?.AppendLine(
                            $"Using local locked dependency: {dependency.Name} ({dependency.Version}) " +
                            $"from charts/{dependency.Name}");
                        continue;
                    }

                    output?.AppendLine(
                        $"Downloading locked dependency: {dependency.Name} ({dependency.Version}) " +
                        $"from {dependency.Repository}");
                    var staged = await HelmDependencySource.StageAsync(
                        repository,
                        configuredRepositories,
                        refreshedRepositories,
                        chartPath,
                        dependency.Name,
                        dependency.Version,
                        dependency.Repository,
                        stagingDirectory,
                        request.VerifyDigests,
                        refreshConfiguredRepository: false,
                        requireConfiguredCache: true,
                        exactVersion: true,
                        options.ArchiveLimits,
                        cancellationToken);
                    var archivePath = staged.ArchivePath;
                    if (!File.Exists(archivePath))
                        throw new InvalidDataException($"Dependency download did not produce an archive: {archivePath}");
                    if (request.VerifyDigests && !string.IsNullOrWhiteSpace(dependency.ArchiveDigest))
                    {
                        await VerifyDependencyArchiveDigestAsync(
                            archivePath,
                            dependency.ArchiveDigest,
                            dependency.Name,
                            cancellationToken);
                    }

                    if (attempt is not null)
                        run.Dependencies.Add(new(dependency.Name, staged.Version, dependency.Version,
                            DependencyRun.Identity(dependency.Repository)));
                    stagedArchives.Add(archivePath);
                }
                catch (Exception ex) when (attempt is null && ex is not OperationCanceledException)
                {
                    errors.Add($"Dependency '{dependency.Name}' failed: {ex.Message}");
                }
            }

            if (errors.Count > 0)
            {
                foreach (var error in errors)
                    output?.AppendLine($"Error: {error}");
                return DependencyRun.Failure(output!.ToString());
            }

            // Install archives only after every dependency passed validation.
            attempt?.Enter(DistributionStep.Install);
            await InstallStagedDependencyArchivesAsync(
                chartsDirectory,
                stagedArchives,
                localDependencyNames,
                output,
                attempt is null ? null : run.Archives,
                options.ArchiveLimits,
                cancellationToken);
            output?.AppendLine("Dependencies rebuilt from Chart.lock.");
            return run.Complete(output?.ToString(), lockFile.Digest);
        }
        catch (Exception ex) when (attempt is null && ex is not OperationCanceledException)
        {
            return DependencyRun.Failure($"Dependency build failed: {ex.Message}{Environment.NewLine}{output}");
        }
        finally
        {
            if (Directory.Exists(stagingDirectory))
                Directory.Delete(stagingDirectory, recursive: true);
        }
    }

    public async Task<CommandResult> ListAsync(
        string chartPath,
        CancellationToken cancellationToken = default)
        => await ListAsync(
            new HelmDependencyListRequest { ChartPath = chartPath },
            cancellationToken);

    public async Task<CommandResult> ListAsync(
        HelmDependencyListRequest request,
        CancellationToken cancellationToken = default)
    {
        var rows = await InspectAsync(request, cancellationToken);
        if (rows.Count == 0)
            return Ok($"WARNING: no dependencies at {Path.Combine(request.ChartPath, "charts")}{Environment.NewLine}");

        var output = new StringBuilder();
        output.AppendLine("NAME\tVERSION\tREPOSITORY\tSTATUS");

        foreach (var (dep, status) in rows)
            output.AppendLine($"{dep.Name}\t{dep.Version ?? string.Empty}\t{dep.Repository ?? string.Empty}\t{status}");
        output.AppendLine();
        return Ok(output.ToString());
    }

    internal async Task<List<(HelmChartDependency Dependency, string Status)>> InspectAsync(
        HelmDependencyListRequest request, CancellationToken cancellationToken, DistributionAttempt? attempt = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var options = await contexts.GetOptionsAsync(cancellationToken);
        var chart = await charts.LoadAsync(request.ChartPath, cancellationToken, distribution: attempt);
        var rows = new List<(HelmChartDependency, string)>(chart.Dependencies.Count);
        foreach (var dep in chart.Dependencies)
        {
            var status = await HelmDependencyStatusInspector.InspectAsync(
                request.ChartPath,
                chart,
                dep,
                options.ArchiveLimits,
                cancellationToken);
            rows.Add((dep, status));
        }

        return rows;
    }

    private HelmChartRepository OpenRepository(
        string? configPath,
        string? cachePath,
        HelmChartArchiveLimits? archiveLimits)
        => createChartRepository(new HelmRepositoryOptions
        {
            RepositoryConfigPath = configPath,
            CacheDirectory = cachePath,
            ArchiveLimits = archiveLimits
        });

    // SHA-256 content comparison used to avoid rewriting unchanged dependency archives
    // (keeps file timestamps stable for incremental tooling).
    private static async Task<bool> FilesHaveSameDigestAsync(
        string leftPath,
        string rightPath,
        CancellationToken cancellationToken)
    {
        if (new FileInfo(leftPath).Length != new FileInfo(rightPath).Length)
            return false;

        await using var left = File.OpenRead(leftPath);
        await using var right = File.OpenRead(rightPath);
        var leftDigest = await System.Security.Cryptography.SHA256.HashDataAsync(left, cancellationToken);
        var rightDigest = await System.Security.Cryptography.SHA256.HashDataAsync(right, cancellationToken);
        return leftDigest.AsSpan().SequenceEqual(rightDigest);
    }

    /// <summary>
    /// Moves staged dependency archives into <c>charts/</c>, skipping identical existing files,
    /// then deletes archives that no longer correspond to a resolved dependency. Locally vendored
    /// dependencies (charts without a repository) are never deleted here.
    /// </summary>
    private static async Task InstallStagedDependencyArchivesAsync(
        string chartsDirectory,
        IReadOnlyList<string> stagedArchives,
        IReadOnlySet<string> localDependencyNames,
        StringBuilder? output,
        List<HelmDependencyArchive>? archives,
        HelmChartArchiveLimits? archiveLimits,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(chartsDirectory);
        var desiredArchiveNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var stagedArchive in stagedArchives
                     .GroupBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                     .Select(group => group.Last()))
        {
            var archiveName = Path.GetFileName(stagedArchive);
            desiredArchiveNames.Add(archiveName);
            var destinationPath = Path.Combine(chartsDirectory, archiveName);
            if (File.Exists(destinationPath) && await FilesHaveSameDigestAsync(
                    stagedArchive,
                    destinationPath,
                    cancellationToken))
            {
                File.Delete(stagedArchive);
                archives?.Add(new(destinationPath, HelmDependencyArchiveChange.Unchanged));
            }
            else
            {
                File.Move(stagedArchive, destinationPath, overwrite: true);
                archives?.Add(new(destinationPath, HelmDependencyArchiveChange.Written));
            }
            output?.AppendLine($"Dependency saved to {destinationPath}");
        }

        foreach (var existingArchive in Directory.EnumerateFiles(
                     chartsDirectory,
                     "*.tgz",
                     SearchOption.TopDirectoryOnly))
        {
            if (!desiredArchiveNames.Contains(Path.GetFileName(existingArchive)))
            {
                var existingChart = await HelmChartLoader.LoadAsync(existingArchive, archiveLimits, cancellationToken);
                if (localDependencyNames.Contains(existingChart.Name))
                    continue;

                File.Delete(existingArchive);
                archives?.Add(new(existingArchive, HelmDependencyArchiveChange.Deleted));
                output?.AppendLine($"Deleted outdated dependency: {existingArchive}");
            }
        }
    }

    /// <summary>
    /// Verifies a dependency archive against a Chart.lock digest (optional <c>sha256:</c> prefix).
    /// Throws <see cref="InvalidDataException"/> on malformed or mismatched digests.
    /// </summary>
    private static async Task VerifyDependencyArchiveDigestAsync(
        string archivePath,
        string expectedDigest,
        string dependencyName,
        CancellationToken cancellationToken)
    {
        const string sha256Prefix = "sha256:";
        var expectedHash = expectedDigest.StartsWith(sha256Prefix, StringComparison.OrdinalIgnoreCase)
            ? expectedDigest[sha256Prefix.Length..]
            : expectedDigest;
        if (expectedHash.Length != 64 || expectedHash.Any(character => !Uri.IsHexDigit(character)))
            throw new InvalidDataException(
                $"Dependency '{dependencyName}' has invalid SHA-256 digest '{expectedDigest}' in Chart.lock.");

        await using var archive = File.OpenRead(archivePath);
        var actualHash = Convert.ToHexString(
            await System.Security.Cryptography.SHA256.HashDataAsync(archive, cancellationToken));
        if (!actualHash.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                $"Dependency '{dependencyName}' digest mismatch: expected {expectedDigest}, " +
                $"actual sha256:{actualHash.ToLowerInvariant()}.");
        }
    }

    /// <summary>
    /// Loads a locally vendored dependency from <c>charts/{name}</c> and validates its name and
    /// version. Both update and build accept a constraint for vendored dependencies.
    /// </summary>
    private static async Task<HelmChart> ResolveVendoredDependencyAsync(
        string parentChartPath,
        string dependencyName,
        string? requestedVersion,
        bool exactVersion,
        HelmChartArchiveLimits? archiveLimits,
        CancellationToken cancellationToken)
    {
        var dependencyPath = Path.Combine(parentChartPath, "charts", dependencyName);
        if (!Directory.Exists(dependencyPath))
        {
            throw new DirectoryNotFoundException(
                $"Local dependency directory was not found: {dependencyPath}");
        }

        var chart = await HelmChartLoader.LoadAsync(dependencyPath, archiveLimits, cancellationToken);
        if (!string.Equals(chart.Name, dependencyName, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Local dependency chart '{chart.Name}' does not match dependency '{dependencyName}'.");
        }

        var versionMatches = exactVersion
            ? string.Equals(chart.Version, requestedVersion?.Trim(), StringComparison.Ordinal)
            : HelmChartVersionResolver.Satisfies(chart.Version, requestedVersion);
        if (!versionMatches)
        {
            var expectation = exactVersion
                ? $"locked version '{requestedVersion}'"
                : $"constraint '{requestedVersion}'";
            throw new InvalidDataException(
                $"Local dependency '{dependencyName}' version '{chart.Version}' does not match {expectation}.");
        }

        return chart;
    }
}
