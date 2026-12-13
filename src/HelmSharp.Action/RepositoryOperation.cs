using System.Text;
using System.Text.Json;
using HelmSharp.Repo;
using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Open and dispose a repository per command. Local index generation needs only the options factory.</summary>
internal sealed class RepositoryOperation(
    OperationContextFactory contexts,
    Func<HelmChartRepository> openRepository)
{
    public async Task<CommandResult> AddAsync(
        string name,
        string url,
        string? username = null,
        string? password = null,
        CancellationToken cancellationToken = default)
    {
        using var repo = openRepository();
        await repo.AddRepositoryAsync(name, url, username, password, cancellationToken);
        return Ok($"Repository \"{name}\" added with URL: {url}");
    }

    public async Task<CommandResult> RemoveAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        using var repo = openRepository();
        await repo.RemoveRepositoryAsync(name, cancellationToken);
        return Ok($"Repository \"{name}\" removed.");
    }

    public async Task<CommandResult> ListAsync(
        CancellationToken cancellationToken = default)
    {
        using var repo = openRepository();
        var repos = await repo.ListRepositoriesAsync(cancellationToken);
        return Ok(JsonSerializer.Serialize(repos, JsonDefaults));
    }

    public async Task<CommandResult> SearchAsync(
        string keyword,
        string? repoUrl = null,
        CancellationToken cancellationToken = default)
    {
        using var repo = openRepository();
        var results = repoUrl is null
            ? await repo.SearchRepoAsync(keyword, cancellationToken)
            : await repo.SearchRepoAsync(repoUrl, keyword, cancellationToken: cancellationToken);
        return Ok(JsonSerializer.Serialize(results, JsonDefaults));
    }

    public async Task<CommandResult> IndexAsync(
        string dirPath,
        string? url = null,
        CancellationToken cancellationToken = default)
        => await IndexAsync(
            new HelmRepoIndexRequest { DirectoryPath = dirPath, Url = url },
            cancellationToken);

    public async Task<CommandResult> IndexAsync(
        string dirPath,
        string? url,
        CancellationToken cancellationToken,
        string? mergeIndexPath)
        => await IndexAsync(
            new HelmRepoIndexRequest
            {
                DirectoryPath = dirPath,
                Url = url,
                MergeIndexPath = mergeIndexPath
            },
            cancellationToken);

    public async Task<CommandResult> IndexAsync(
        HelmRepoIndexRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var options = await contexts.GetOptionsAsync(cancellationToken);
        var effectiveRequest = new HelmRepoIndexRequest
        {
            DirectoryPath = request.DirectoryPath,
            Url = request.Url,
            MergeIndexPath = request.MergeIndexPath,
            OutputPath = request.OutputPath,
            FailOnInvalidPackage = request.FailOnInvalidPackage,
            ArchiveLimits = request.ArchiveLimits ?? options.ArchiveLimits,
        };
        var indexPath = await HelmRepoIndexer.GenerateIndexAsync(effectiveRequest, cancellationToken);
        return Ok($"Index generated at: {indexPath}");
    }

    public async Task<CommandResult> UpdateAsync(
        CancellationToken cancellationToken = default)
    {
        using var repo = openRepository();
        var results = await repo.UpdateConfiguredRepositoriesAsync(cancellationToken);
        var output = new StringBuilder();
        foreach (var result in results)
        {
            output.AppendLine(result.Succeeded
                ? $"Successfully updated: {result.Name}"
                : $"Failed to update {result.Name}: {result.Error}");
        }

        var updated = results.Count(result => result.Succeeded);
        var failed = results.Count - updated;
        output.AppendLine($"Update complete. {updated} updated, {failed} failed.");
        return Ok(output.ToString());
    }
}
