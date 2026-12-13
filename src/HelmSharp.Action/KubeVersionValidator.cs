using HelmSharp.Repo;

namespace HelmSharp.Action;

/// <summary>
/// Validates chart kubeVersion requirements against the cluster version.
/// Implements Helm's kubeVersion compatibility check.
/// Constraint forms mirror Helm/Masterminds SemVer: comparison operators (>=, &lt;=, &gt;, &lt;, =),
/// tilde (~1.25.0), caret (^1.20.0), wildcards (1.25.x), and bare minor versions (1.25).
/// Unparseable constraints or cluster versions are treated as compatible so validation never
/// blocks a chart on metadata it cannot understand.
/// </summary>
public static class KubeVersionValidator
{
    /// <summary>
    /// Checks if a chart's kubeVersion requirement is satisfied by the cluster version.
    /// Supports SemVer ranges: >=1.20, ~1.25, ^1.20, 1.25.x, etc.
    /// </summary>
    /// <param name="chartKubeVersion">Constraint from Chart.yaml's kubeVersion field.</param>
    /// <param name="clusterVersion">Cluster Kubernetes version (a leading 'v' is ignored).</param>
    /// <returns>True when compatible, when no requirement is set, or when input cannot be parsed.</returns>
    public static bool IsCompatible(string chartKubeVersion, string clusterVersion)
    {
        if (string.IsNullOrWhiteSpace(chartKubeVersion))
            return true;

        // A skipped check is compatible for SDK callers, not for dependency
        // selection. Keep that policy here rather than in the shared resolver.
        var result = HelmChartVersionResolver.CheckConstraint(clusterVersion, chartKubeVersion);

        return result is HelmChartVersionResolver.ConstraintResult.Satisfied
            or HelmChartVersionResolver.ConstraintResult.InvalidVersion
            or HelmChartVersionResolver.ConstraintResult.InvalidConstraint;
    }

    /// <summary>
    /// Returns a detailed compatibility result with a human-readable message, suitable for
    /// warnings or failure output.
    /// </summary>
    public static (bool Compatible, string Message) Validate(string chartKubeVersion, string clusterVersion)
        => ValidateCore(chartKubeVersion, clusterVersion, clusterVersion);

    // Helm v4.2.2 passes KubeVersion.String() to IsCompatibleRange during
    // rendering. Only this check strips suffixes; keep the original value for
    // diagnostics and .Capabilities.KubeVersion.Version.
    internal static (bool Compatible, string Message) ValidateForInstall(string chartKubeVersion, string clusterVersion)
    {
        var suffix = clusterVersion.AsSpan().IndexOfAny('-', '+');
        return ValidateCore(chartKubeVersion, clusterVersion, suffix < 0 ? clusterVersion : clusterVersion[..suffix]);
    }

    private static (bool Compatible, string Message) ValidateCore(
        string chartKubeVersion, string clusterVersion, string versionToCompare)
    {
        if (string.IsNullOrWhiteSpace(chartKubeVersion))
            return (true, "No kubeVersion requirement specified");

        var constraint = chartKubeVersion.Trim();
        return HelmChartVersionResolver.CheckConstraint(versionToCompare, constraint) switch
        {
            HelmChartVersionResolver.ConstraintResult.InvalidVersion =>
                (true, $"Could not parse cluster version: {clusterVersion}"),
            HelmChartVersionResolver.ConstraintResult.InvalidConstraint =>
                (true, $"Could not parse kubeVersion constraint: {constraint}"),
            HelmChartVersionResolver.ConstraintResult.Satisfied =>
                (true, $"Chart requires kubeVersion {constraint}, cluster has {clusterVersion} (compatible)"),
            _ => (false, $"Chart requires kubeVersion {constraint}, but cluster has {clusterVersion} (incompatible)")
        };
    }
}
