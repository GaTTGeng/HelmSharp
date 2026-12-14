using System.Collections.Immutable;

namespace HelmSharp.Action;

/// <summary>The archive written by a package operation, including any version override.</summary>
public sealed class HelmChartPackage(string archivePath, string name, string version)
{
    /// <summary>Actual output path, relative if a relative destination was used.</summary>
    public string ArchivePath { get; } = archivePath;
    /// <summary>Chart name from the packaged metadata.</summary>
    public string Name { get; } = name;
    /// <summary>Effective chart version in the archive.</summary>
    public string Version { get; } = version;
}

/// <summary>The selected download, not a request or a transcript.</summary>
public sealed class HelmChartDownload(string path, string? resolvedReference)
{
    /// <summary>Local file or extracted directory. Local inputs pass through unchanged.</summary>
    public string Path { get; } = path;
    /// <summary>OCI selector or indexed name:version. Null for local inputs and direct archive URLs.</summary>
    public string? ResolvedReference { get; } = resolvedReference;
}

/// <summary>One declared dependency and the status observed by the chart inspector.</summary>
public sealed class HelmDependencyStatus(string name, string? version, string? repository, string status)
{
    /// <summary>Dependency name from Chart.yaml.</summary>
    public string Name { get; } = name;
    /// <summary>Declared version constraint, if any.</summary>
    public string? Version { get; } = version;
    /// <summary>Repository identity, without URL credentials, query or fragment. Null for a vendored chart.</summary>
    public string? Repository { get; } = repository;
    /// <summary>Observed status: ok, unpacked, missing, wrong version, misnamed, corrupt or too many matches.</summary>
    public string Status { get; } = status;
}

/// <summary>A resolved dependency, keeping the observed version distinct from any vendored constraint.</summary>
public sealed class HelmDependencyResolution(string name, string version, string lockedVersion, string? repository)
{
    /// <summary>Dependency name.</summary>
    public string Name { get; } = name;
    /// <summary>Version observed while validating the local or staged chart.</summary>
    public string Version { get; } = version;
    /// <summary>Version or constraint recorded in Chart.lock.</summary>
    public string LockedVersion { get; } = lockedVersion;
    /// <summary>Repository identity without URL credentials, query or fragment. Null for a vendored chart.</summary>
    public string? Repository { get; } = repository;
}

/// <summary>Observed effect on a dependency archive in charts/.</summary>
public enum HelmDependencyArchiveChange
{
    /// <summary>A staged archive was installed.</summary>
    Written,
    /// <summary>The existing file already matched the staged archive.</summary>
    Unchanged,
    /// <summary>An obsolete archive was removed.</summary>
    Deleted
}

/// <summary>A final archive path and its observed disposition, never a temporary staging path.</summary>
public sealed class HelmDependencyArchive(string path, HelmDependencyArchiveChange change)
{
    /// <summary>Final path under charts/.</summary>
    public string Path { get; } = path;
    /// <summary>Whether the file was written, retained or deleted.</summary>
    public HelmDependencyArchiveChange Change { get; } = change;
}

/// <summary>The result of rebuilding from a validated lock. A build never rewrites the lock.</summary>
public sealed class HelmDependencyBuild
{
    internal HelmDependencyBuild(DependencyRun run)
    {
        Dependencies = [.. run.Dependencies];
        Archives = [.. run.Archives];
        LockDigest = run.Digest;
    }

    /// <summary>Dependencies in lock order.</summary>
    public ImmutableArray<HelmDependencyResolution> Dependencies { get; }
    /// <summary>Completed archive operations in commit order.</summary>
    public ImmutableArray<HelmDependencyArchive> Archives { get; }
    /// <summary>Verified lock digest, or null when no dependencies were declared.</summary>
    public string? LockDigest { get; }
    /// <summary>True after the install phase completed. False for the no-dependencies shortcut.</summary>
    public bool Committed => LockDigest is not null;
}

/// <summary>The resolved dependencies and archive and lock effects of a completed update.</summary>
public sealed class HelmDependencyUpdate
{
    internal HelmDependencyUpdate(DependencyRun run)
    {
        Dependencies = [.. run.Dependencies];
        Archives = [.. run.Archives];
        LockDigest = run.Digest;
        LockWritten = run.LockWritten;
    }

    /// <summary>Dependencies in declaration order.</summary>
    public ImmutableArray<HelmDependencyResolution> Dependencies { get; }
    /// <summary>Completed archive operations in commit order.</summary>
    public ImmutableArray<HelmDependencyArchive> Archives { get; }
    /// <summary>Computed lock digest, or null when no dependencies were declared.</summary>
    public string? LockDigest { get; }
    /// <summary>True only if the lock file was replaced.</summary>
    public bool LockWritten { get; }
}
