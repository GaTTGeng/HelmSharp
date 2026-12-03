namespace HelmSharp.Registry;

/// <summary>
/// Result of a validated and registry-acknowledged Helm OCI chart push.
/// </summary>
public sealed class OciChartPushResult
{
    /// <summary>Creates an OCI chart push result.</summary>
    public OciChartPushResult(
        string reference,
        string digest,
        string resolvedReference,
        string chartName,
        string chartVersion,
        bool hasProvenance = false)
    {
        Reference = reference ?? throw new ArgumentNullException(nameof(reference));
        Digest = digest ?? throw new ArgumentNullException(nameof(digest));
        ResolvedReference = resolvedReference ?? throw new ArgumentNullException(nameof(resolvedReference));
        ChartName = chartName ?? throw new ArgumentNullException(nameof(chartName));
        ChartVersion = chartVersion ?? throw new ArgumentNullException(nameof(chartVersion));
        HasProvenance = hasProvenance;
    }

    /// <summary>Normalized tag reference published to the registry (for example, <c>oci://registry.example/team/chart:1.0.0</c>).</summary>
    public string Reference { get; }

    /// <summary>SHA-256 digest of the published OCI image manifest (for example, <c>sha256:...</c>).</summary>
    public string Digest { get; }

    /// <summary>Immutable digest reference resolved from the published manifest (for example, <c>oci://registry.example/team/chart@sha256:...</c>).</summary>
    public string ResolvedReference { get; }

    /// <summary>Chart name from <c>Chart.yaml</c>.</summary>
    public string ChartName { get; }

    /// <summary>Chart version from <c>Chart.yaml</c>.</summary>
    public string ChartVersion { get; }

    /// <summary>Indicates whether a sibling <c>.tgz.prov</c> provenance layer was uploaded alongside the chart archive.</summary>
    public bool HasProvenance { get; }
}
