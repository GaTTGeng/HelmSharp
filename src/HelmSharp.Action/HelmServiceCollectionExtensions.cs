using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HelmSharp.Action;

/// <summary>Registers the built-in Helm client and its focused capabilities.</summary>
public static class HelmServiceCollectionExtensions
{
    /// <summary>
    /// Shares one scoped <see cref="HelmClient"/> across <see cref="IHelmClient"/> and
    /// the built-in capability interfaces. Existing capability registrations take precedence.
    /// </summary>
    /// <param name="services">The application's service collection.</param>
    /// <returns>The same collection, for chaining registrations.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is null.</exception>
    /// <remarks>
    /// Register an <see cref="IHelmOptionsProvider"/> for the built-in client.
    /// Register any existing client first. A single unkeyed scoped registration of the
    /// concrete implementation as either HelmClient or IHelmClient is reused. With a
    /// custom implementation, factory, instance, other lifetime or multiple client
    /// registrations, this method leaves the collection unchanged. In those cases bind
    /// only the capabilities the provider is known to support. Keyed clients are independent.
    /// </remarks>
    public static IServiceCollection AddHelmClientCapabilities(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Inspect registrations, not instances. Never construct a fallback client or
        // infer a custom provider's supported operations from its broad interface.
        var clients = services.Where(descriptor => !descriptor.IsKeyedService &&
            (descriptor.ServiceType == typeof(HelmClient) || descriptor.ServiceType == typeof(IHelmClient)))
            .Take(2).ToArray();
        if (clients.Length > 1)
            return services;

        if (clients is [var existing])
        {
            if (existing.Lifetime != ServiceLifetime.Scoped || existing.ImplementationType != typeof(HelmClient))
                return services;

            if (existing.ServiceType == typeof(IHelmClient))
                services.AddScoped(provider => (HelmClient)provider.GetRequiredService<IHelmClient>());
        }

        services.TryAddScoped<HelmClient>();
        services.TryAddScoped<IHelmClient>(ResolveClient);
        services.TryAddScoped<IHelmRenderer>(ResolveClient);
        services.TryAddScoped<IHelmReleaseDiff>(ResolveClient);
        services.TryAddScoped<IHelmReleaseReader>(ResolveClient);
        services.TryAddScoped<IHelmReleaseClient>(ResolveClient);
        services.TryAddScoped<IHelmRevisionStatusReader>(ResolveClient);
        services.TryAddScoped<IHelmRevisionValuesReader>(ResolveClient);
        services.TryAddScoped<IHelmRollbackRequestClient>(ResolveClient);
        services.TryAddScoped<IHelmChartClient>(ResolveClient);
        services.TryAddScoped<IHelmChartCreator>(ResolveClient);
        services.TryAddScoped<IHelmChartDistributionClient>(ResolveClient);
        services.TryAddScoped<IHelmChartPublisher>(ResolveClient);
        services.TryAddScoped<IHelmDependencyClient>(ResolveClient);
        services.TryAddScoped<IHelmRepositoryClient>(ResolveClient);
        services.TryAddScoped<IHelmRegistryClient>(ResolveClient);
        services.TryAddScoped<IHelmMetadataClient>(ResolveClient);
        services.TryAddScoped<IHelmHubSearch>(ResolveClient);
        return services;

        static HelmClient ResolveClient(IServiceProvider provider)
            => provider.GetRequiredService<HelmClient>();
    }
}
