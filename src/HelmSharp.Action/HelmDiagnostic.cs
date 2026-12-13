using System.Text.Json.Serialization;

namespace HelmSharp.Action;

/// <summary>How a diagnostic affects the operation result.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HelmDiagnosticSeverity>))]
public enum HelmDiagnosticSeverity
{
    /// <summary>Information that does not affect success.</summary>
    Info,
    /// <summary>A non-fatal finding.</summary>
    Warning,
    /// <summary>A failure; the operation cannot return a success value.</summary>
    Error
}

/// <summary>
/// A diagnostic built from known operation identifiers and a fixed message catalog.
/// Never carries exception text, server responses, values, credentials or free-form context.
/// </summary>
public sealed class HelmDiagnostic
{
    /// <summary>Constructs a diagnostic from a stable code and validated context. Unknown identifiers are rejected.</summary>
    /// <param name="operation">Exact method name from <see cref="IHelmClient"/>, including the Async suffix.</param>
    /// <param name="code">A catalog code such as <c>dependency.none</c> or <c>storage.save</c>.</param>
    /// <param name="phase">The phase where this occurred, if known.</param>
    /// <param name="revision">Resolved positive revision, not a revision selection sentinel.</param>
    /// <param name="httpStatus">HTTP status between 100 and 599, excluding the response body.</param>
    /// <param name="field">A known request field name only, never its value.</param>
    public HelmDiagnostic(
        string operation,
        string code,
        HelmOperationPhase phase = HelmOperationPhase.Unknown,
        int? revision = null,
        int? httpStatus = null,
        string? field = null)
    {
        if (!Operations.Contains(operation))
            throw new ArgumentException("Unknown operation identifier.", nameof(operation));
        if (!Enum.IsDefined(phase)) throw new ArgumentOutOfRangeException(nameof(phase));
        if (revision <= 0) throw new ArgumentOutOfRangeException(nameof(revision));
        if (httpStatus is < 100 or > 599) throw new ArgumentOutOfRangeException(nameof(httpStatus));
        if (field is not null && !Fields.Contains(field))
            throw new ArgumentException("Unknown request field identifier.", nameof(field));

        (Severity, Category, Message) = code switch
        {
            "operation.completed" => (HelmDiagnosticSeverity.Info, "Operation", "The operation completed."),
            "dependency.none" => (HelmDiagnosticSeverity.Warning, "Dependency", "No dependencies were declared."),
            "dependency.attention" => (HelmDiagnosticSeverity.Warning, "Dependency", "A dependency needs attention."),
            "dependency.invalid_lock" => (HelmDiagnosticSeverity.Error, "Dependency", "The dependency lock is missing, invalid or out of sync."),
            "dependency.failed" => (HelmDiagnosticSeverity.Error, "Dependency", "A dependency could not be resolved or installed."),
            "lint.no_templates" => (HelmDiagnosticSeverity.Warning, "Chart", "The chart has no templates."),
            "lint.empty_manifest" => (HelmDiagnosticSeverity.Warning, "Render", "The rendered manifest is empty."),
            "lint.unclosed_expression" => (HelmDiagnosticSeverity.Warning, "Render", "A template expression is not closed."),
            "repository.omitted" => (HelmDiagnosticSeverity.Warning, "Repository", "Some repository data was omitted."),
            "repository.cache_skipped" => (HelmDiagnosticSeverity.Warning, "Repository", "Some cached indexes could not be read."),
            "repository.unconfigured" => (HelmDiagnosticSeverity.Error, "Repository", "No usable repositories are configured."),
            "repository.invalid" => (HelmDiagnosticSeverity.Error, "Repository", "The repository configuration is invalid."),
            "repository.cache_unavailable" => (HelmDiagnosticSeverity.Error, "Repository", "No cached indexes could be read."),
            "hub.denied" => (HelmDiagnosticSeverity.Error, "Hub", "The package search request was denied."),
            "hub.unavailable" => (HelmDiagnosticSeverity.Error, "Hub", "The package search service is unavailable."),
            "hub.invalid_response" => (HelmDiagnosticSeverity.Error, "Hub", "The package search response is invalid."),
            "repository.refresh_failed" => (HelmDiagnosticSeverity.Warning, "Repository", "A repository could not be refreshed."),
            "validation.invalid_option" => (HelmDiagnosticSeverity.Error, "Validation", "A request option is invalid."),
            "validation.unsupported" => (HelmDiagnosticSeverity.Error, "Validation", "An option is not supported."),
            "release.values_reconstructed" => (HelmDiagnosticSeverity.Warning, "Release", "Computed values were reconstructed from stored defaults and user values."),
            "release.not_found" => (HelmDiagnosticSeverity.Error, "Release", "The release was not found."),
            "release.revision_missing" => (HelmDiagnosticSeverity.Error, "Release", "The requested revision was not found."),
            "release.pending" => (HelmDiagnosticSeverity.Error, "Release", "Another operation is pending."),
            "release.revision_conflict" => (HelmDiagnosticSeverity.Error, "Release", "The requested revision is already reserved."),
            "chart.invalid" => (HelmDiagnosticSeverity.Error, "Chart", "The chart is invalid."),
            "render.failed" => (HelmDiagnosticSeverity.Error, "Render", "Rendering failed."),
            "kube.crd_skipped" => (HelmDiagnosticSeverity.Warning, "Kubernetes", "An optional resource definition could not be applied."),
            "kube.unconfirmed" => (HelmDiagnosticSeverity.Error, "Kubernetes", "A Kubernetes write could not be confirmed."),
            "kube.forbidden" => (HelmDiagnosticSeverity.Error, "Kubernetes", "The Kubernetes request was forbidden."),
            "kube.failed" => (HelmDiagnosticSeverity.Error, "Kubernetes", "The Kubernetes request failed."),
            "storage.read" => (HelmDiagnosticSeverity.Error, "Storage", "Stored release data could not be read."),
            "storage.save" => (HelmDiagnosticSeverity.Error, "Storage", "The release write was not confirmed."),
            "registry.unavailable" => (HelmDiagnosticSeverity.Error, "Registry", "The registry was unavailable."),
            "test.logs_unavailable" => (HelmDiagnosticSeverity.Warning, "Test", "Pod logs are not collected for release tests."),
            "test.failed" => (HelmDiagnosticSeverity.Error, "Test", "A release test failed."),
            "operation.io" => (HelmDiagnosticSeverity.Error, "IO", "An input or output operation failed."),
            "operation.timeout" => (HelmDiagnosticSeverity.Error, "Timeout", "The operation deadline expired."),
            _ => throw new ArgumentException("Unknown diagnostic code.", nameof(code))
        };
        Operation = operation;
        Code = code;
        Phase = phase;
        Revision = revision;
        HttpStatus = httpStatus;
        Field = field;
    }

    /// <summary>Known operation name, not a command line.</summary>
    public string Operation { get; }

    /// <summary>Stable, case-sensitive code. Branch on this rather than the message.</summary>
    public string Code { get; }

    /// <summary>Severity assigned by the catalog.</summary>
    public HelmDiagnosticSeverity Severity { get; }

    /// <summary>Broad error or notification category.</summary>
    public string Category { get; }

    /// <summary>Safe display text supplied by the catalog, never copied from an exception.</summary>
    public string Message { get; }

    /// <summary>Phase of the operation, when known.</summary>
    public HelmOperationPhase Phase { get; }

    /// <summary>Resolved positive revision, if known.</summary>
    public int? Revision { get; }

    /// <summary>HTTP status without response data, if known.</summary>
    public int? HttpStatus { get; }

    /// <summary>Allowlisted request field identifier, if known.</summary>
    public string? Field { get; }

    // Exact allowlists: a plausible identifier can still be a user-provided secret.
    private static readonly HashSet<string> Fields = new(StringComparer.Ordinal)
    {
        nameof(HelmPackageRequest.ChartPath), nameof(HelmPackageRequest.SkipSchemaValidation),
        "ChartReference", "Remote", "Keyword",
        nameof(HelmTemplateRequest.OutputDir),
        nameof(HelmUpgradeInstallRequest.DryRunRevision), nameof(HelmUpgradeInstallRequest.Force),
        nameof(HelmUpgradeInstallRequest.Devel), nameof(HelmUpgradeInstallRequest.GenerateName),
        nameof(HelmUpgradeInstallRequest.NameTemplate), nameof(HelmUpgradeInstallRequest.TakeOwnership),
        nameof(HelmUpgradeInstallRequest.RollbackOnFailure), nameof(HelmUpgradeInstallRequest.RenderSubchartNotes),
        nameof(HelmUpgradeInstallRequest.HideSecret), nameof(HelmUpgradeInstallRequest.CaFile),
        nameof(HelmUpgradeInstallRequest.CertFile), nameof(HelmUpgradeInstallRequest.KeyFile),
        nameof(HelmUpgradeInstallRequest.InsecureSkipTlsVerify), nameof(HelmUpgradeInstallRequest.Username),
        nameof(HelmUpgradeInstallRequest.Password), nameof(HelmUpgradeInstallRequest.RepoUrl),
        nameof(HelmUpgradeInstallRequest.PassCredentials), nameof(HelmUpgradeInstallRequest.PlainHttp),
        nameof(HelmUpgradeInstallRequest.Keyring), nameof(HelmUpgradeInstallRequest.Verify),
        nameof(HelmUpgradeInstallRequest.DisableOpenApiValidation),
        nameof(HelmUninstallRequest.DeletionPropagation),
        nameof(HelmUpgradeInstallRequest.EnableDns), nameof(HelmUpgradeInstallRequest.DependencyUpdate),
        nameof(HelmExecutionOptions.ServerSideApply),
        "Selector", nameof(HelmUpgradeInstallRequest.Chart), nameof(HelmUpgradeInstallRequest.ReleaseName),
        nameof(HelmUpgradeInstallRequest.Namespace), nameof(HelmRollbackRequest.Revision),
        nameof(HelmUpgradeInstallRequest.MaxHistory), nameof(HelmUpgradeInstallRequest.TimeoutSeconds),
        nameof(HelmUpgradeInstallRequest.Wait), nameof(HelmUpgradeInstallRequest.WaitForJobs),
        nameof(HelmUpgradeInstallRequest.Atomic), nameof(HelmUpgradeInstallRequest.DryRun),
        nameof(HelmUpgradeInstallRequest.ReuseValues), nameof(HelmUpgradeInstallRequest.ResetValues)
    };

    private static readonly HashSet<string> Operations = new(StringComparer.Ordinal)
    {
        nameof(IHelmClient.CreateAsync), nameof(IHelmClient.DependencyBuildAsync),
        nameof(IHelmClient.DependencyListAsync), nameof(IHelmClient.DependencyUpdateAsync),
        nameof(IHelmClient.DiffAsync), nameof(IHelmClient.EnvAsync),
        nameof(IHelmClient.GetAllAsync), nameof(IHelmClient.GetHooksAsync),
        nameof(IHelmClient.GetManifestAsync), nameof(IHelmClient.GetNotesAsync),
        nameof(IHelmClient.GetValuesAsync), nameof(IHelmClient.GetValuesRevisionAsync),
        nameof(IHelmClient.HistoryAsync), nameof(IHelmClient.LintAsync),
        nameof(IHelmClient.ListReleasesAsync), nameof(IHelmClient.PackageAsync),
        nameof(IHelmClient.PullAsync), nameof(IHelmClient.PushAsync),
        nameof(IHelmClient.RegistryLoginAsync), nameof(IHelmClient.RegistryLogoutAsync),
        nameof(IHelmClient.RepoAddAsync), nameof(IHelmClient.RepoIndexAsync),
        nameof(IHelmClient.RepoListAsync), nameof(IHelmClient.RepoRemoveAsync),
        nameof(IHelmClient.RepoUpdateAsync), nameof(IHelmClient.RollbackAsync),
        nameof(IHelmClient.SearchHubAsync), nameof(IHelmClient.SearchRepoAsync),
        nameof(IHelmClient.ShowAllAsync), nameof(IHelmClient.ShowChartAsync),
        nameof(IHelmClient.ShowCrdsAsync), nameof(IHelmClient.ShowManifestAsync),
        nameof(IHelmClient.ShowReadmeAsync), nameof(IHelmClient.ShowValuesAsync),
        nameof(IHelmClient.StatusAsync), nameof(IHelmClient.StatusRevisionAsync),
        nameof(IHelmClient.TemplateAsync), nameof(IHelmClient.TemplateWithNotesAsync),
        nameof(IHelmClient.TestAsync), nameof(IHelmClient.UninstallAsync),
        nameof(IHelmClient.UpgradeInstallAsync), nameof(IHelmClient.UpgradeInstallStreamAsync),
        nameof(IHelmClient.VersionAsync)
    };
}
