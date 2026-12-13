using System.Text;
using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Cache only the product version. Read Helm settings anew on every call.</summary>
internal sealed class EnvironmentOperation(Func<string, string?> readVariable)
{
    internal static readonly string ProductVersion =
        typeof(EnvironmentOperation).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public static EnvironmentOperation Process { get; } = new(Environment.GetEnvironmentVariable);

    public static Task<CommandResult> VersionAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(Ok($"HelmSharp {ProductVersion}"));

    public Task<CommandResult> EnvAsync(CancellationToken cancellationToken = default)
    {
        var output = new StringBuilder();
        output.AppendLine("HELM_DRIVER=secret");
        output.AppendLine($"HELM_NAMESPACE={readVariable("HELM_NAMESPACE") ?? "default"}");
        output.AppendLine($"HELM_KUBECONFIG={readVariable("HELM_KUBECONFIG") ?? "~/.kube/config"}");
        output.AppendLine($"HELM_CONFIG_HOME={readVariable("HELM_CONFIG_HOME") ?? "~/.config/helm"}");
        output.AppendLine($"HELM_CACHE_HOME={readVariable("HELM_CACHE_HOME") ?? "~/.cache/helm"}");
        output.AppendLine($"HELM_DATA_HOME={readVariable("HELM_DATA_HOME") ?? "~/.local/share/helm"}");
        return Task.FromResult(Ok(output.ToString()));
    }
}
