using System.Text;
using k8s;

namespace HelmSharp.Action;

internal static class KubernetesClientFactory
{
    // Resolve content before path. Within each tier, a non-null request wins over options.
    public static async Task<Kubernetes> CreateAsync(
        HelmExecutionOptions options,
        string? requestKubeConfigPath,
        string? requestKubeConfigContent,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var kubeConfigContent = requestKubeConfigContent ?? options.KubeConfigContent;
        if (!string.IsNullOrWhiteSpace(kubeConfigContent))
        {
            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(kubeConfigContent));
            var configuration = await KubernetesClientConfiguration
                .BuildConfigFromConfigFileAsync(stream)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return new Kubernetes(configuration);
        }

        var kubeConfigPath = requestKubeConfigPath ?? options.KubeConfigPath;
        if (!string.IsNullOrWhiteSpace(kubeConfigPath))
        {
            var configuration = await KubernetesClientConfiguration
                .BuildConfigFromConfigFileAsync(new FileInfo(kubeConfigPath))
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return new Kubernetes(configuration);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new Kubernetes(KubernetesClientConfiguration.BuildDefaultConfig());
    }
}
