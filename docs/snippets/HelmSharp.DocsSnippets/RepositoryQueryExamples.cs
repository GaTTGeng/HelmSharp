using HelmSharp.Action;

namespace HelmSharp.DocsSnippets;

public static class RepositoryQueryExamples
{
    // #region http
    public static async Task<(int Status, string[] Names)> ListNamesAsync(
        HelmRepositoryQueries queries, CancellationToken ct)
    {
        var result = await queries.RepoListResultAsync(ct);
        if (!result.Succeeded)
            return (503, []);
        return (200, result.Value!.Select(repo => repo.Name).ToArray());
    }
    // #endregion http

    // #region release
    public static async Task<string?> SelectVersionAsync(
        HelmRepositoryQueries queries, string repository, string chart, CancellationToken ct)
    {
        var result = await queries.SearchRepoResultAsync(chart, cancellationToken: ct);
        if (!result.Succeeded || result.Diagnostics.Count != 0)
            return null;
        return result.Value!.FirstOrDefault(hit =>
            hit.Repository == repository && hit.Chart == chart)?.Version;
    }
    // #endregion release
}
