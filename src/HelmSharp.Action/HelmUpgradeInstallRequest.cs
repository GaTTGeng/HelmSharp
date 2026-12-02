using HelmSharp.PostRenderer;

namespace HelmSharp.Action;

// ReSharper disable UnusedAutoPropertyAccessor.Global, PropertyCanBeMadeInitOnly.Global // Public request setters are consumed by library callers.
/// <summary>Options for installing a release or upgrading an existing one.</summary>
public class HelmUpgradeInstallRequest
{
    /// <summary>Transforms rendered templates and hooks before they are used, matching Helm 4's combined post-rendering strategy.</summary>
    public IPostRenderer? PostRenderer { get; set; }

    /// <summary>Release name to install or upgrade.</summary>
    public string ReleaseName { get; set; } = string.Empty;

    /// <summary>Chart reference: local path, archive path, or repo/chart name.</summary>
    public string Chart { get; set; } = string.Empty;

    /// <summary>Target Kubernetes namespace; defaults to the configured default namespace.</summary>
    public string? Namespace { get; set; }

    /// <summary>Chart version constraint; null accepts the resolvable version.</summary>
    public string? Version { get; set; }

    /// <summary>
    /// Path to a single values file (equivalent to helm -f).
    /// For multiple values files, use <see cref="ValuesFiles"/> instead.
    /// </summary>
    public string? ValuesFile { get; set; }

    /// <summary>
    /// Paths to multiple values files (equivalent to helm -f file1 -f file2).
    /// Applied in order; later files override earlier ones.
    /// </summary>
    public List<string>? ValuesFiles { get; set; }

    /// <summary>Equivalent to helm --set: key is a values path, value is a scalar expression.</summary>
    public Dictionary<string, string>? SetValues { get; set; }

    /// <summary>
    /// Equivalent to helm --set-file: key is a values path, value is the file content.
    /// </summary>
    public Dictionary<string, string>? SetFileValues { get; set; }

    /// <summary>
    /// Equivalent to helm --set-string: forces string values (no type coercion).
    /// </summary>
    public Dictionary<string, string>? SetStringValues { get; set; }

    /// <summary>
    /// Equivalent to helm --set-json: sets JSON values from command line.
    /// Key is the values path, value is a JSON string.
    /// </summary>
    public Dictionary<string, string>? SetJsonValues { get; set; }

    /// <summary>Create the target namespace when it does not exist.</summary>
    public bool CreateNamespace { get; set; } = true;

    /// <summary>
    /// Wait for HelmSharp's supported readiness predicates after apply. This is the standard
    /// polling strategy; Helm's legacy status-watcher strategy is not exposed because it is
    /// not implemented by HelmSharp.
    /// </summary>
    public bool Wait { get; set; } = true;

    /// <summary>
    /// If true and <see cref="Wait"/> is true, wait for all Jobs to complete before marking
    /// the release successful. With <see cref="Atomic"/>, waiting is also enabled for recovery.
    /// </summary>
    public bool WaitForJobs { get; set; }

    /// <summary>
    /// Maximum duration for apply, hooks, readiness polling, and cancellation. Must be greater
    /// than zero when specified; omitted uses <see cref="HelmExecutionOptions.TimeoutSeconds"/>.
    /// </summary>
    public int? TimeoutSeconds { get; set; }

    /// <summary>
    /// Limit the maximum number of revisions saved per release. 0 = no limit.
    /// </summary>
    public int? MaxHistory { get; set; }

    /// <summary>If true, roll back or uninstall automatically when the operation fails.</summary>
    public bool Atomic { get; set; }

    /// <summary>If true, delete newly created resources when the upgrade fails.</summary>
    public bool CleanupOnFail { get; set; }

    /// <summary>Raw values YAML content passed directly (equivalent to helm -f from stdin content).</summary>
    public string? ValuesContent { get; set; }

    /// <summary>Path to a kubeconfig file used for cluster access.</summary>
    public string? KubeConfigPath { get; set; }

    /// <summary>Raw kubeconfig content supplied inline instead of <see cref="KubeConfigPath"/>.</summary>
    public string? KubeConfigContent { get; set; }

    /// <summary>
    /// If true, reuse the last release's values and merge with provided values.
    /// </summary>
    public bool ReuseValues { get; set; }

    /// <summary>
    /// If true, reset values to chart defaults before applying.
    /// </summary>
    public bool ResetValues { get; set; }

    /// <summary>
    /// If true, skip CRD installation.
    /// </summary>
    // ReSharper disable once InconsistentNaming // Preserve the Helm CLI spelling in the public API.
    public bool SkipCRDs { get; set; }

    /// <summary>
    /// If true, disable hooks (pre-install, post-install, etc.).
    /// </summary>
    public bool DisableHooks { get; set; }

    /// <summary>
    /// If true, perform a dry run only (render but do not apply).
    /// </summary>
    public bool DryRun { get; set; }

    /// <summary>
    /// If true, render a dry run with upgrade release state.
    /// </summary>
    public bool DryRunIsUpgrade { get; set; }

    /// <summary>
    /// Release revision exposed while rendering a dry run.
    /// </summary>
    public int DryRunRevision { get; set; } = 1;

    /// <summary>
    /// If true, force resource replacement.
    /// </summary>
    public bool Force { get; set; }

    /// <summary>
    /// If true, install if the release does not exist.
    /// </summary>
    public bool Install { get; set; } = true;

    /// <summary>
    /// Description for the release.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Labels to apply to the release metadata.
    /// </summary>
    public Dictionary<string, string>? Labels { get; set; }

    /// <summary>
    /// If true, use development versions (alpha, beta, rc).
    /// </summary>
    public bool Devel { get; set; }

    /// <summary>
    /// If true, automatically generate the release name.
    /// </summary>
    public bool GenerateName { get; set; }

    /// <summary>
    /// Template for generating release name (e.g., "%RELEASE-NAME%-mychart").
    /// </summary>
    public string? NameTemplate { get; set; }

    /// <summary>
    /// If true, ignore helm annotations and take ownership of existing resources.
    /// </summary>
    public bool TakeOwnership { get; set; }

    /// <summary>
    /// If true, rollback the upgrade to previous release on failure.
    /// </summary>
    public bool RollbackOnFailure { get; set; }

    /// <summary>
    /// If true, render subchart notes along with the parent.
    /// </summary>
    public bool RenderSubchartNotes { get; set; }

    /// <summary>
    /// If true, hide Kubernetes Secrets in dry-run output.
    /// </summary>
    public bool HideSecret { get; set; }

    /// <summary>
    /// Server-side apply mode: "true", "false", or "auto".
    /// </summary>
    public string? ServerSideApply { get; set; }

    /// <summary>
    /// CA bundle for HTTPS certificate verification.
    /// </summary>
    public string? CaFile { get; set; }

    /// <summary>
    /// Client SSL certificate file.
    /// </summary>
    public string? CertFile { get; set; }

    /// <summary>
    /// Client SSL key file.
    /// </summary>
    public string? KeyFile { get; set; }

    /// <summary>
    /// If true, skip TLS certificate verification.
    /// </summary>
    public bool InsecureSkipTlsVerify { get; set; }

    /// <summary>
    /// Chart repository username.
    /// </summary>
    public string? Username { get; set; }

    /// <summary>
    /// Chart repository password.
    /// </summary>
    public string? Password { get; set; }

    /// <summary>
    /// Chart repository URL.
    /// </summary>
    public string? RepoUrl { get; set; }

    /// <summary>
    /// If true, pass credentials to all domains.
    /// </summary>
    public bool PassCredentials { get; set; }

    /// <summary>
    /// If true, use plain HTTP for chart download.
    /// </summary>
    public bool PlainHttp { get; set; }

    /// <summary>
    /// Path to the keyring for provenance verification.
    /// </summary>
    public string? Keyring { get; set; }

    /// <summary>
    /// If true, verify the chart provenance before installing.
    /// </summary>
    public bool Verify { get; set; }

    /// <summary>
    /// If true, disable OpenAPI validation.
    /// </summary>
    public bool DisableOpenApiValidation { get; set; }

    /// <summary>
    /// If true, skip JSON schema validation.
    /// </summary>
    public bool SkipSchemaValidation { get; set; }

    /// <summary>
    /// If true, enable DNS lookups when rendering templates.
    /// </summary>
    public bool EnableDns { get; set; }

    /// <summary>
    /// If true, update dependencies before installing.
    /// </summary>
    public bool DependencyUpdate { get; set; }
}
// ReSharper restore UnusedAutoPropertyAccessor.Global
