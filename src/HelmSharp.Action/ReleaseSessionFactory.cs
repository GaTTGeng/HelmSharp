using HelmSharp.Release;
using k8s;

namespace HelmSharp.Action;

/// <summary>Open a cluster session only when an operation reaches its first live read.</summary>
internal sealed class ReleaseSessionFactory(
    Func<HelmExecutionOptions, string?, string?, CancellationToken, Task<Kubernetes>> createClientAsync,
    Func<Kubernetes, HelmReleaseStore> createStore)
{
    public ReleaseSessionFactory(
        Func<HelmExecutionOptions, string?, string?, CancellationToken, Task<Kubernetes>> createClientAsync)
        : this(createClientAsync, static client => new HelmReleaseStore(client))
    {
    }

    public async Task<ReleaseSession> OpenAsync(
        HelmExecutionOptions options,
        string? kubeConfigPath,
        string? kubeConfigContent,
        CancellationToken cancellationToken)
    {
        var client = await createClientAsync(options, kubeConfigPath, kubeConfigContent, cancellationToken);
        try
        {
            return new ReleaseSession(client, createStore(client));
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }
}

/// <summary>The store borrows the client. Only the session owns and disposes it.</summary>
internal sealed class ReleaseSession(Kubernetes client, HelmReleaseStore store) : IDisposable
{
    private int _disposed;

    public Kubernetes Client { get; } = client;
    public HelmReleaseStore Store { get; } = store;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
            Client.Dispose();
    }
}
