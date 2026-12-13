using HelmSharp.Repo;

namespace HelmSharp.Action;

/// <summary>Manages chart repositories, their indexes and repository search. Does not imply OCI support.</summary>
public interface IHelmRepositoryClient
{
    /// <summary>Adds or updates a named chart repository. Optional credentials are stored with its configuration.</summary>
    /// <param name="name">Repository name.</param>
    /// <param name="url">Chart repository URL.</param>
    /// <param name="username">Optional repository username.</param>
    /// <param name="password">Optional repository password.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>A confirmation naming the configured repository.</returns>
    Task<CommandResult> RepoAddAsync(
        string name,
        string url,
        string? username = null,
        string? password = null,
        CancellationToken cancellationToken = default);

    /// <summary>Removes the named repository from the configuration.</summary>
    /// <param name="name">Repository name.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>A confirmation naming the removed repository.</returns>
    Task<CommandResult> RepoRemoveAsync(
        string name,
        CancellationToken cancellationToken = default);

    /// <summary>Lists configured chart repositories.</summary>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The repositories as JSON.</returns>
    Task<CommandResult> RepoListAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Builds a repository index using the supplied output, merge and archive options.</summary>
    /// <param name="request">Repository index options.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The generated index location.</returns>
    Task<CommandResult> RepoIndexAsync(
        HelmRepoIndexRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Builds a repository index from the chart archives in a directory.</summary>
    /// <param name="dirPath">Directory containing chart archives.</param>
    /// <param name="url">Optional base URL for the chart archives.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The generated index location.</returns>
    Task<CommandResult> RepoIndexAsync(
        string dirPath,
        string? url = null,
        CancellationToken cancellationToken = default);

    /// <summary>Refreshes the cached indexes of the configured repositories.</summary>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Per-repository results and totals. Individual refresh failures do not fail the command.</returns>
    Task<CommandResult> RepoUpdateAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Searches configured repositories or a single repository for charts.</summary>
    /// <param name="keyword">Search term.</param>
    /// <param name="repoUrl">Search only this repository URL, or null for all configured repositories.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>Matching chart entries as JSON.</returns>
    Task<CommandResult> SearchRepoAsync(
        string keyword,
        string? repoUrl = null,
        CancellationToken cancellationToken = default);
}
