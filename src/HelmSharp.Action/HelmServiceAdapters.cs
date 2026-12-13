using HelmSharp.Repo;

namespace HelmSharp.Action;

/// <summary>
/// Explicitly binds repository, registry, metadata or Hub search capabilities to a legacy <see cref="IHelmClient"/>.
/// These factories do not discover support. Use one only when the provider is known to
/// implement every operation in that contract. For unknown clients, test the interface directly.
/// </summary>
/// <remarks>
/// Adapters borrow the client and forward each call to the matching overload without
/// inspecting inputs, retrying or changing the returned task.
/// </remarks>
public static class HelmServiceAdapters
{
    /// <summary>Adapts a known implementation of every <see cref="IHelmRepositoryClient"/> operation.</summary>
    /// <param name="client">The existing client. The caller retains ownership.</param>
    /// <returns>A view exposing only this capability.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> is null.</exception>
    public static IHelmRepositoryClient ForRepositories(IHelmClient client)
        => new Repositories(client ?? throw new ArgumentNullException(nameof(client)));

    /// <summary>Adapts a known implementation of every <see cref="IHelmRegistryClient"/> operation.</summary>
    /// <param name="client">The existing client. The caller retains ownership.</param>
    /// <returns>A view exposing only this capability.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> is null.</exception>
    public static IHelmRegistryClient ForRegistry(IHelmClient client)
        => new Registry(client ?? throw new ArgumentNullException(nameof(client)));

    /// <summary>Adapts a known implementation of every <see cref="IHelmMetadataClient"/> operation.</summary>
    /// <param name="client">The existing client. The caller retains ownership.</param>
    /// <returns>A view exposing only this capability.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> is null.</exception>
    public static IHelmMetadataClient ForMetadata(IHelmClient client)
        => new Metadata(client ?? throw new ArgumentNullException(nameof(client)));

    /// <summary>Adapts a known implementation of every <see cref="IHelmHubSearch"/> operation.</summary>
    /// <param name="client">The existing client. The caller retains ownership.</param>
    /// <returns>A view exposing only this capability.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> is null.</exception>
    public static IHelmHubSearch ForHubSearch(IHelmClient client)
        => new HubSearch(client ?? throw new ArgumentNullException(nameof(client)));

    private sealed class Repositories(IHelmClient client) : IHelmRepositoryClient
    {
        public Task<CommandResult> RepoAddAsync(
            string name, string url, string? username, string? password, CancellationToken cancellationToken)
            => client.RepoAddAsync(name, url, username, password, cancellationToken);

        public Task<CommandResult> RepoRemoveAsync(
            string name, CancellationToken cancellationToken)
            => client.RepoRemoveAsync(name, cancellationToken);

        public Task<CommandResult> RepoListAsync(
            CancellationToken cancellationToken)
            => client.RepoListAsync(cancellationToken);

        public Task<CommandResult> RepoIndexAsync(
            HelmRepoIndexRequest request, CancellationToken cancellationToken)
            => client.RepoIndexAsync(request, cancellationToken);

        public Task<CommandResult> RepoIndexAsync(
            string dirPath, string? url, CancellationToken cancellationToken)
            => client.RepoIndexAsync(dirPath, url, cancellationToken);

        public Task<CommandResult> RepoUpdateAsync(
            CancellationToken cancellationToken)
            => client.RepoUpdateAsync(cancellationToken);

        public Task<CommandResult> SearchRepoAsync(
            string keyword, string? repoUrl, CancellationToken cancellationToken)
            => client.SearchRepoAsync(keyword, repoUrl, cancellationToken);
    }

    private sealed class Registry(IHelmClient client) : IHelmRegistryClient
    {
        public Task<CommandResult> RegistryLoginAsync(
            string host, string username, string password, CancellationToken cancellationToken)
            => client.RegistryLoginAsync(host, username, password, cancellationToken);

        public Task<CommandResult> RegistryLogoutAsync(
            string host, CancellationToken cancellationToken)
            => client.RegistryLogoutAsync(host, cancellationToken);
    }

    private sealed class Metadata(IHelmClient client) : IHelmMetadataClient
    {
        public Task<CommandResult> VersionAsync(
            CancellationToken cancellationToken)
            => client.VersionAsync(cancellationToken);

        public Task<CommandResult> EnvAsync(
            CancellationToken cancellationToken)
            => client.EnvAsync(cancellationToken);
    }

    private sealed class HubSearch(IHelmClient client) : IHelmHubSearch
    {
        public Task<CommandResult> SearchHubAsync(
            string keyword, CancellationToken cancellationToken)
            => client.SearchHubAsync(keyword, cancellationToken);
    }
}
