namespace HelmSharp.Action;

/// <summary>
/// Runs release lifecycle operations and test hooks. For rollback with explicit
/// options, request <see cref="IHelmRollbackRequestClient"/> separately.
/// </summary>
public interface IHelmReleaseClient
{
    /// <summary>Installs or upgrades a release and buffers its progress output.</summary>
    /// <param name="request">Release, chart, values and lifecycle options, including dry run.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The progress chunks from <see cref="UpgradeInstallStreamAsync"/> with a newline after each.</returns>
    Task<CommandResult> UpgradeInstallAsync(
        HelmUpgradeInstallRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Streams the progress of an install or upgrade as it executes.</summary>
    /// <param name="request">Release, chart, values and lifecycle options, including dry run.</param>
    /// <param name="cancellationToken">Cancels the operation during enumeration.</param>
    /// <returns>
    /// A lazy stream of progress chunks. Enumeration starts the operation and can report
    /// recovery progress before throwing. Disposing early does not finish the deployment.
    /// </returns>
    IAsyncEnumerable<string> UpgradeInstallStreamAsync(
        HelmUpgradeInstallRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Uninstalls a release with default options, purging its history.</summary>
    /// <param name="releaseName">Release to uninstall.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The uninstall outcome and diagnostics.</returns>
    Task<CommandResult> UninstallAsync(
        string releaseName,
        string? @namespace = null,
        CancellationToken cancellationToken = default);

    /// <summary>Uninstalls a release using the requested hook, deletion and history options.</summary>
    /// <param name="request">Target release and uninstall options.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The uninstall outcome and diagnostics.</returns>
    Task<CommandResult> UninstallAsync(
        HelmUninstallRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Rolls a release back without waiting for readiness.</summary>
    /// <param name="releaseName">Release to roll back.</param>
    /// <param name="revision">Target revision, or zero for the previous non-uninstalled revision.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The result of restoring the target as a new revision.</returns>
    Task<CommandResult> RollbackAsync(
        string releaseName,
        int revision,
        string? @namespace = null,
        CancellationToken cancellationToken = default);

    /// <summary>Executes test hooks for a release and records their results.</summary>
    /// <param name="releaseName">Release to test.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="timeoutSeconds">Hook timeout in seconds, or null for the configured timeout.</param>
    /// <param name="showLogs">Reserved for compatibility. The built-in client does not stream hook logs.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The test outcome, including any hook failures.</returns>
    Task<CommandResult> TestAsync(
        string releaseName,
        string? @namespace = null,
        int? timeoutSeconds = null,
        bool showLogs = false,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Opt-in rollback with request options. Check for this interface before requesting
/// options from a legacy client; do not fall back to the non-waiting overload.
/// </summary>
public interface IHelmRollbackRequestClient
{
    /// <summary>Rolls a release back using an explicit set of lifecycle options.</summary>
    /// <param name="request">Release, target revision and options. Waiting is enabled by default.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The result of restoring the target as a new revision.</returns>
    Task<CommandResult> RollbackAsync(
        HelmRollbackRequest request,
        CancellationToken cancellationToken = default);
}
