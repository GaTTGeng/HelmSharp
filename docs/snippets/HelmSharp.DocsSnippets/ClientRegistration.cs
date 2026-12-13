using HelmSharp.Action;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HelmSharp.DocsSnippets;

public static class ClientRegistration
{
    // #region register-previews
    public static void AddPreviews(IServiceCollection services)
    {
        // The host has registered its IHelmOptionsProvider.
        services.AddHelmClientCapabilities();
        services.AddScoped<ManifestPreview>();
        services.AddScoped<ReleasePreview>();
    }
    // #endregion register-previews

    // #region register-hub
    public static void AddKnownHubSearch(IServiceCollection services)
    {
        // Only for a legacy provider known to implement SearchHubAsync.
        services.TryAddScoped<IHelmHubSearch>(scope =>
            HelmServiceAdapters.ForHubSearch(scope.GetRequiredService<IHelmClient>()));
    }
    // #endregion register-hub
}

// #region preview-consumers
public sealed class ManifestPreview(IHelmRenderer renderer)
{
    public Task<CommandResult> RenderAsync(
        string chart, string name, CancellationToken cancellationToken = default)
        => renderer.TemplateAsync(new HelmTemplateRequest
        {
            Chart = chart,
            ReleaseName = name
        }, cancellationToken);
}

public sealed class ReleasePreview(IHelmReleaseClient releases)
{
    public Task<CommandResult> PreviewAsync(
        string chart, string name, CancellationToken cancellationToken = default)
        => releases.UpgradeInstallAsync(new HelmUpgradeInstallRequest
        {
            Chart = chart,
            ReleaseName = name,
            DryRun = true
        }, cancellationToken);
}
// #endregion preview-consumers
