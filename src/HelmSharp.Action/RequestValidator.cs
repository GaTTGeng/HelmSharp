using HelmSharp.Registry;

namespace HelmSharp.Action;

/// <summary>Check request fields without reading settings, opening a session or performing I/O.</summary>
internal static class RequestValidator
{
    /// <summary>
    /// Validates an upgrade/install request: required fields, mutually exclusive flags
    /// (ReuseValues/ResetValues), dependent flags (WaitForJobs requires Wait or Atomic), and
    /// rejects options the managed lifecycle does not implement.
    /// </summary>
    internal static void ValidateUpgradeRequest(HelmUpgradeInstallRequest request, Action<string>? invalidField = null)
    {
        Exception At(string field, Exception error)
        {
            invalidField?.Invoke(field);
            return error;
        }

        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.ReleaseName))
            throw At(nameof(request.ReleaseName), new ArgumentException("ReleaseName is required.", nameof(request)));
        if (string.IsNullOrWhiteSpace(request.Chart))
            throw At(nameof(request.Chart), new ArgumentException("Chart is required.", nameof(request)));
        if (request.TimeoutSeconds is <= 0)
            throw At(nameof(request.TimeoutSeconds), new ArgumentOutOfRangeException(nameof(request), "TimeoutSeconds must be greater than zero."));
        if (request.MaxHistory is < 0)
            throw At(nameof(request.MaxHistory), new ArgumentOutOfRangeException(nameof(request), "MaxHistory cannot be negative."));
        if (request is { ReuseValues: true, ResetValues: true })
            throw At(nameof(request.ReuseValues), new ArgumentException("ReuseValues and ResetValues cannot both be enabled.", nameof(request)));
        if (request is { WaitForJobs: true, Wait: false, Atomic: false })
            throw At(nameof(request.WaitForJobs), new ArgumentException("WaitForJobs requires Wait or Atomic.", nameof(request)));
        if (request is { ReuseValues: true, DryRun: true })
            throw At(nameof(request.ReuseValues), new NotSupportedException("ReuseValues is not supported for DryRun because it requires stored release values."));

        var unsupported = new List<string>();
        if (request.Force) unsupported.Add(nameof(request.Force));
        if (request.Devel) unsupported.Add(nameof(request.Devel));
        if (request.GenerateName) unsupported.Add(nameof(request.GenerateName));
        if (!string.IsNullOrWhiteSpace(request.NameTemplate)) unsupported.Add(nameof(request.NameTemplate));
        if (request.TakeOwnership) unsupported.Add(nameof(request.TakeOwnership));
        if (request.RollbackOnFailure) unsupported.Add(nameof(request.RollbackOnFailure));
        if (request.RenderSubchartNotes) unsupported.Add(nameof(request.RenderSubchartNotes));
        if (request.HideSecret) unsupported.Add(nameof(request.HideSecret));
        if (!string.IsNullOrWhiteSpace(request.ServerSideApply)) unsupported.Add(nameof(request.ServerSideApply));
        if (!string.IsNullOrWhiteSpace(request.CaFile)) unsupported.Add(nameof(request.CaFile));
        if (!string.IsNullOrWhiteSpace(request.CertFile)) unsupported.Add(nameof(request.CertFile));
        if (!string.IsNullOrWhiteSpace(request.KeyFile)) unsupported.Add(nameof(request.KeyFile));
        if (request.InsecureSkipTlsVerify) unsupported.Add(nameof(request.InsecureSkipTlsVerify));
        if (!string.IsNullOrWhiteSpace(request.Username)) unsupported.Add(nameof(request.Username));
        if (!string.IsNullOrWhiteSpace(request.Password)) unsupported.Add(nameof(request.Password));
        if (!string.IsNullOrWhiteSpace(request.RepoUrl)) unsupported.Add(nameof(request.RepoUrl));
        if (request.PassCredentials) unsupported.Add(nameof(request.PassCredentials));
        if (request.PlainHttp) unsupported.Add(nameof(request.PlainHttp));
        if (!string.IsNullOrWhiteSpace(request.Keyring)) unsupported.Add(nameof(request.Keyring));
        if (request.Verify) unsupported.Add(nameof(request.Verify));
        if (request.DisableOpenApiValidation) unsupported.Add(nameof(request.DisableOpenApiValidation));
        if (request.SkipSchemaValidation) unsupported.Add(nameof(request.SkipSchemaValidation));
        if (request.EnableDns) unsupported.Add(nameof(request.EnableDns));
        if (request.DependencyUpdate) unsupported.Add(nameof(request.DependencyUpdate));
        if (unsupported.Count > 0)
        {
            invalidField?.Invoke(unsupported[0]);
            throw new NotSupportedException(
                $"The managed lifecycle API does not support: {string.Join(", ", unsupported)}.");
        }
    }

    // The managed lifecycle only performs client-side apply; server-side apply would change
    // field ownership semantics and is rejected rather than silently downgraded.
    internal static void ValidateServerSideApplyOption(HelmExecutionOptions options)
    {
        if (options.ServerSideApply)
        {
            throw new NotSupportedException(
                "HelmExecutionOptions.ServerSideApply is not supported by the managed lifecycle API. " +
                "Set it to false before applying resources.");
        }
    }

    /// <summary>
    /// Validates a rollback request: required fields, non-negative revision, positive timeout,
    /// and dependent flags (WaitForJobs requires Wait).
    /// </summary>
    internal static void ValidateRollbackRequest(HelmRollbackRequest request, Action<string>? invalidField = null)
    {
        Exception At(string field, Exception error)
        {
            invalidField?.Invoke(field);
            return error;
        }

        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.ReleaseName))
            throw At(nameof(request.ReleaseName), new ArgumentException("ReleaseName is required.", nameof(request)));
        if (request.Revision < 0)
            throw At(nameof(request.Revision), new ArgumentOutOfRangeException(nameof(request), "Revision cannot be negative."));
        if (request.TimeoutSeconds is <= 0)
            throw At(nameof(request.TimeoutSeconds), new ArgumentOutOfRangeException(nameof(request), "TimeoutSeconds must be greater than zero."));
        if (request.MaxHistory is < 0)
            throw At(nameof(request.MaxHistory), new ArgumentOutOfRangeException(nameof(request), "MaxHistory cannot be negative."));
        if (request is { WaitForJobs: true, Wait: false })
            throw At(nameof(request.WaitForJobs), new ArgumentException("WaitForJobs requires Wait.", nameof(request)));
    }

    // Typed history reads use the release name as a single Kubernetes label value.
    internal static bool IsHistoryLabel(string name)
        => name.Length is > 0 and <= 63 && char.IsAsciiLetterOrDigit(name[0]) &&
           char.IsAsciiLetterOrDigit(name[^1]) &&
           name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_');

    // Uninstall reports an invalid request as a failed command rather than an exception.
    internal static string? GetUninstallError(HelmUninstallRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ReleaseName))
            return "release name is required";
        if (!Enum.IsDefined(request.DeletionPropagation))
            return $"unsupported Kubernetes deletion propagation value: {(int)request.DeletionPropagation}";
        return null;
    }

    internal static bool IsValidPushDestination(string remote)
    {
        try
        {
            // A push destination is a registry and optional namespace; Helm appends the chart name.
            OciChartReference.Parse(remote + "/chart");
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
