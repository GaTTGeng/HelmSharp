namespace HelmSharp.Action;

/// <summary>
/// Inspects stored releases without mutating them. Revision-specific status and
/// values are separate capabilities on providers that support those queries.
/// </summary>
public interface IHelmReleaseReader
{
    /// <summary>Lists deployed releases, applying a label selector before a positive limit.</summary>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="allNamespaces">Search all namespaces instead of the specified namespace.</param>
    /// <param name="selector">Comma-separated exact <c>key=value</c> label matches.</param>
    /// <param name="limit">Maximum number of results; null or zero does not limit the list.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The matching release records as JSON, or failure diagnostics.</returns>
    Task<CommandResult> ListReleasesAsync(
        string? @namespace = null,
        bool allNamespaces = false,
        string? selector = null,
        int? limit = null,
        CancellationToken cancellationToken = default);

    /// <summary>Reads the status of the latest stored revision.</summary>
    /// <param name="releaseName">Release to inspect.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Release status as JSON, or failure diagnostics.</returns>
    Task<CommandResult> StatusAsync(
        string releaseName,
        string? @namespace = null,
        CancellationToken cancellationToken = default);

    /// <summary>Reads the revision history of a release.</summary>
    /// <param name="releaseName">Release to inspect.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Release history as JSON, or failure diagnostics.</returns>
    Task<CommandResult> HistoryAsync(
        string releaseName,
        string? @namespace = null,
        CancellationToken cancellationToken = default);

    /// <summary>Reads values for the latest stored revision.</summary>
    /// <param name="releaseName">Release to inspect.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="allValues">Return computed values instead of user-supplied values.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Values as YAML, or failure diagnostics.</returns>
    Task<CommandResult> GetValuesAsync(
        string releaseName,
        string? @namespace = null,
        bool allValues = false,
        CancellationToken cancellationToken = default);

    /// <summary>Reads a stored manifest rather than rendering the chart again.</summary>
    /// <param name="releaseName">Release to inspect.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="revision">Revision to read; zero selects the latest stored revision.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The manifest, or failure diagnostics.</returns>
    Task<CommandResult> GetManifestAsync(
        string releaseName,
        string? @namespace = null,
        int revision = 0,
        CancellationToken cancellationToken = default);

    /// <summary>Reads the rendered notes recorded for a release revision.</summary>
    /// <param name="releaseName">Release to inspect.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="revision">Revision to read; zero selects the latest stored revision.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Stored notes, a placeholder if absent, or failure diagnostics.</returns>
    Task<CommandResult> GetNotesAsync(
        string releaseName,
        string? @namespace = null,
        int revision = 0,
        CancellationToken cancellationToken = default);

    /// <summary>Reads hook manifests and execution information without running hooks.</summary>
    /// <param name="releaseName">Release to inspect.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="revision">Revision to read; zero selects the latest stored revision.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Hook details, a placeholder if absent, or failure diagnostics.</returns>
    Task<CommandResult> GetHooksAsync(
        string releaseName,
        string? @namespace = null,
        int revision = 0,
        CancellationToken cancellationToken = default);

    /// <summary>Reads release metadata, manifest and user-supplied values together.</summary>
    /// <param name="releaseName">Release to inspect.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="revision">Revision to read; zero selects the latest stored revision.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The combined report, or failure diagnostics.</returns>
    Task<CommandResult> GetAllAsync(
        string releaseName,
        string? @namespace = null,
        int revision = 0,
        CancellationToken cancellationToken = default);
}

/// <summary>Opt-in status lookup by revision, independent of revision-specific values support.</summary>
public interface IHelmRevisionStatusReader
{
    /// <summary>Reads status for the requested release revision.</summary>
    /// <param name="releaseName">Release to inspect.</param>
    /// <param name="revision">Revision to read; zero selects the latest stored revision.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Release status as JSON, or failure diagnostics.</returns>
    Task<CommandResult> StatusRevisionAsync(
        string releaseName,
        int revision,
        string? @namespace = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Opt-in values lookup by revision, independent of revision-specific status support.</summary>
public interface IHelmRevisionValuesReader
{
    /// <summary>Reads values for the requested release revision.</summary>
    /// <param name="releaseName">Release to inspect.</param>
    /// <param name="revision">Revision to read; zero selects the latest stored revision.</param>
    /// <param name="namespace">Release namespace, or null for the configured default.</param>
    /// <param name="allValues">Return computed values instead of user-supplied values.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Values as YAML, or failure diagnostics.</returns>
    Task<CommandResult> GetValuesRevisionAsync(
        string releaseName,
        int revision,
        string? @namespace = null,
        bool allValues = false,
        CancellationToken cancellationToken = default);
}
