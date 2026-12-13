using HelmSharp.Action;

namespace HelmSharp.DocsSnippets;

public static class DeploymentExample
{
    // #region deploy
    public static async Task<HelmOperationResult<HelmDeployment>> DeployAsync(
        HelmClient client, HelmUpgradeInstallRequest request, CancellationToken ct)
    {
        var result = await client.UpgradeInstallResultAsync(request, ct);
        if (result.Value is { IsDryRun: false } deployment)
            Console.WriteLine($"Deployed revision {deployment.Revision}");

        foreach (var diagnostic in result.Diagnostics)
            Console.WriteLine($"{diagnostic.Phase}: {diagnostic.Code}");

        if (!result.Succeeded && result.ClusterMutation != HelmClusterMutation.None)
            Console.WriteLine($"Check history and resources. Recovery: {result.Evidence?.Recovery}");

        return result;
    }
    // #endregion deploy
}
