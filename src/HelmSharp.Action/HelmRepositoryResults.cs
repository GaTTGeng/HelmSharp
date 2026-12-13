namespace HelmSharp.Action;

/// <summary>A configured repository, without configuration or transport settings.</summary>
public sealed class HelmRepositorySummary
{
    internal HelmRepositorySummary(string name, string? origin)
    {
        Name = name;
        Origin = origin;
    }

    /// <summary>Configured short name.</summary>
    public string Name { get; }
    /// <summary>HTTP(S) scheme, host and non-default port only. Null if unavailable. Not a fetch URL.</summary>
    public string? Origin { get; }
}

/// <summary>A cached search match. The repository and chart names are separate fields.</summary>
public sealed class HelmRepositoryMatch
{
    internal HelmRepositoryMatch(string repository, string chart, string version)
    {
        Repository = repository;
        Chart = chart;
        Version = version;
    }

    /// <summary>Configured repository name.</summary>
    public string Repository { get; }
    /// <summary>Chart key from the index.</summary>
    public string Chart { get; }
    /// <summary>Latest stable chart version selected from this index.</summary>
    public string Version { get; }
}

/// <summary>One Artifact Hub package identity, without a response body, links or descriptions.</summary>
public sealed class HelmHubMatch
{
    internal HelmHubMatch(string name, string version, string? repository)
    {
        Name = name;
        Version = version;
        Repository = repository;
    }

    /// <summary>Package name.</summary>
    public string Name { get; }
    /// <summary>Package version.</summary>
    public string Version { get; }
    /// <summary>Publishing repository name when supplied.</summary>
    public string? Repository { get; }
}

/// <summary>The HelmSharp product version, not a Helm CLI or chart version.</summary>
public sealed class HelmProductVersion
{
    internal HelmProductVersion(string version) => Version = version;

    /// <summary>Three-part HelmSharp assembly version.</summary>
    public string Version { get; }
}
