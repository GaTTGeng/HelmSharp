using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Search Artifact Hub using a borrowed client. The default client is process-wide.</summary>
internal sealed class HubSearchOperation(HttpClient http)
{
    public static HubSearchOperation Shared { get; } = new(new HttpClient());

    private static string SearchUrl(string keyword)
        => $"https://artifacthub.io/api/v1/packages/search?kind=0&offset=0&limit=20&ts_query={Uri.EscapeDataString(keyword)}";

    internal Task<HttpResponseMessage> QueryAsync(string keyword, CancellationToken token)
        => http.GetAsync(SearchUrl(keyword), token);

    public async Task<CommandResult> SearchAsync(
        string keyword,
        CancellationToken cancellationToken = default)
    {
        var url = SearchUrl(keyword);
        try
        {
            var response = await http.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            return Ok(json);
        }
        catch (Exception ex)
        {
            return Fail($"Failed to search hub: {ex.Message}");
        }
    }
}
