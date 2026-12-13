namespace HelmSharp.Action;

/// <summary>Searches Artifact Hub independently of configured chart repositories.</summary>
public interface IHelmHubSearch
{
    /// <summary>Searches Artifact Hub for charts matching a keyword.</summary>
    /// <param name="keyword">Search term.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The JSON response with up to 20 results, or search failure diagnostics.</returns>
    Task<CommandResult> SearchHubAsync(
        string keyword,
        CancellationToken cancellationToken = default);
}
