namespace HelmSharp.ApiIndex;

/// <summary>
/// Supported output languages for generated public API index pages.
/// </summary>
public enum ApiIndexLanguage
{
    English,
    Chinese
}

/// <summary>
/// Options controlling how a project's semantic API inventory is rendered into Markdown.
/// </summary>
public sealed record ApiIndexRenderOptions(
    ApiIndexLanguage Language = ApiIndexLanguage.English,
    string SourceBaseUrl = ApiIndexRenderOptions.DefaultSourceBaseUrl)
{
    /// <summary>
    /// Default GitHub blob base URL for source links.
    /// </summary>
    public const string DefaultSourceBaseUrl = "https://github.com/GaTTGeng/HelmSharp/blob/master";
}
