namespace HelmSharp.Action;

/// <summary>Borrow the provider, never its result across calls or chart loads.</summary>
internal sealed class OperationContextFactory(IHelmOptionsProvider optionsProvider)
{
    public ValueTask<HelmExecutionOptions> GetOptionsAsync(CancellationToken cancellationToken)
        => optionsProvider.GetHelmAsync(cancellationToken);

    public async ValueTask<OperationContext> CreateAsync(CancellationToken cancellationToken)
        => new(await GetOptionsAsync(cancellationToken).ConfigureAwait(false));
}

/// <summary>
/// Keep the provider's original options object. Resolve request values at their point of
/// use, not before the provider completes or before a workflow has validated its options.
/// </summary>
internal readonly struct OperationContext(HelmExecutionOptions options)
{
    public HelmExecutionOptions Options { get; } = options;

    public string ResolveNamespace(string? requested)
        => requested ?? Options.DefaultNamespace ?? "default";

    public int ResolveTimeout(int? requested)
        => requested ?? Options.TimeoutSeconds;

    // Unlike the deletion waiter, uninstall hooks ignore an explicit non-positive timeout.
    public int ResolveUninstallHookTimeout(int? requested)
        => requested is > 0 ? requested.Value : Options.TimeoutSeconds;
}
