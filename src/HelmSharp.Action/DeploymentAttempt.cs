using System.Text.Json;
using HelmSharp.Chart;
using HelmSharp.Kube;
using HelmSharp.Registry;
using HelmSharp.Release;
using k8s;
using k8s.Autorest;
using k8s.Exceptions;
using YamlDotNet.Core;

namespace HelmSharp.Action;

internal enum DeploymentStage
{
    Validation, Options, Chart, Values, OpenSession, History, Render, Namespace, Crd, Hook, Apply, Wait, Save, Finalize
}

/// <summary>One typed invocation. Observe existing transitions without issuing reads, writes or retries.</summary>
internal sealed class DeploymentAttempt
{
    private const string Operation = nameof(IHelmClient.UpgradeInstallAsync);
    private readonly List<HelmOperationStep> _steps = [];
    private readonly List<HelmDiagnostic> _diagnostics = [];
    private HelmRecoveryState _recovery = HelmRecoveryState.NotAttempted;
    private HelmDeployment? _target;
    private DeploymentStage _stage;
    private CancellationToken _deadline;
    private string? _field;
    private string? _precondition;
    private int? _conflict;
    private int? _persisted;
    private bool _possibleWrite;
    private bool _confirmedWrite;
    private bool _uncertain;
    private bool _otherEffectsPossible;
    private bool _rejectedWrite;
    private bool _recordedFailure;

    private int? Revision => _target is { IsDryRun: false } ? _target.Revision : null;

    private HelmOperationPhase Phase => _stage switch
    {
        DeploymentStage.Validation or DeploymentStage.Values => HelmOperationPhase.Validate,
        DeploymentStage.Render => HelmOperationPhase.Render,
        DeploymentStage.Hook => HelmOperationPhase.Hook,
        DeploymentStage.Namespace or DeploymentStage.Crd or DeploymentStage.Apply => HelmOperationPhase.Apply,
        DeploymentStage.Wait => HelmOperationPhase.Wait,
        DeploymentStage.Save or DeploymentStage.Finalize => HelmOperationPhase.Save,
        _ => HelmOperationPhase.Load
    };

    internal void InvalidField(string field) => _field = field;

    private void Invalid(string field)
    {
        InvalidField(field);
        throw new ArgumentException("Invalid deployment option.", field);
    }

    internal void ValidateTarget(HelmUpgradeInstallRequest request)
    {
        if (!RequestValidator.IsHistoryLabel(request.ReleaseName))
            Invalid(nameof(request.ReleaseName));
        if (request.DryRun && request.DryRunRevision <= 0)
            Invalid(nameof(request.DryRunRevision));
    }

    internal void ValidateTimeout(int seconds)
    {
        if (seconds <= 0 || (long)seconds * 1000 > uint.MaxValue - 1)
            Invalid(nameof(HelmUpgradeInstallRequest.TimeoutSeconds));
    }

    internal void Start(string ns, CancellationToken deadline)
    {
        if (string.IsNullOrWhiteSpace(ns))
            Invalid(nameof(HelmUpgradeInstallRequest.Namespace));
        _deadline = deadline;
        Enter(DeploymentStage.Chart);
    }

    internal void Conflict(int revision)
    {
        _precondition = "release.pending";
        _conflict = revision > 0 ? revision : null;
    }

    internal void Missing() => _precondition = "release.not_found";

    internal void Target(string name, string ns, int revision, bool isUpgrade, bool preview)
    {
        if (revision <= 0)
            throw new InvalidDataException("Invalid release revision.");
        _target = new HelmDeployment(name, ns, revision, isUpgrade, preview);
        Enter(DeploymentStage.Render);
    }

    internal void Enter(DeploymentStage stage)
    {
        _stage = stage;
        // Namespace creation and hook cleanup can have effects outside the manifest loop.
        _otherEffectsPossible |= stage is DeploymentStage.Namespace or DeploymentStage.Hook or DeploymentStage.Crd;
        if (Phase is HelmOperationPhase.Apply or HelmOperationPhase.Hook or HelmOperationPhase.Save)
            _possibleWrite = true;
    }

    internal void Applied() => _confirmedWrite = true;

    internal void AppliedManifest()
        => _steps.Add(new(HelmOperationPhase.Apply, HelmStepOutcome.Succeeded));

    internal void Saved()
    {
        _confirmedWrite = true;
        _persisted = Revision;
        _steps.Add(new(HelmOperationPhase.Save, HelmStepOutcome.Succeeded));
    }

    internal void SaveFailed(Exception error)
    {
        var status = Status(error);
        _uncertain |= !Rejected(status);
        _steps.Add(new(HelmOperationPhase.Save, Rejected(status) ? HelmStepOutcome.Failed : HelmStepOutcome.Unknown));
        _diagnostics.Add(new(Operation, "storage.save", HelmOperationPhase.Save, Revision, status));
    }

    internal void CrdFailure(Exception error)
    {
        var status = Status(error);
        // The legacy command continues after a CRD warning. A rejected request is
        // different from a disconnected write whose effects we cannot establish.
        _uncertain |= !Rejected(status);
        _diagnostics.Add(new(Operation, Rejected(status) ? "kube.crd_skipped" : "kube.unconfirmed",
            HelmOperationPhase.Apply, Revision, status));
    }

    internal void Recovered()
    {
        if (_recovery == HelmRecoveryState.NotAttempted)
            _recovery = HelmRecoveryState.Succeeded;
        _steps.Add(new(HelmOperationPhase.Recover, HelmStepOutcome.Succeeded));
    }

    internal void RecoveryFailed(Exception error)
    {
        var rejected = Rejected(Status(error));
        _uncertain |= !rejected;
        if (_recovery != HelmRecoveryState.Unknown)
            _recovery = rejected ? HelmRecoveryState.Failed : HelmRecoveryState.Unknown;
        _steps.Add(new(HelmOperationPhase.Recover, rejected ? HelmStepOutcome.Failed : HelmStepOutcome.Unknown));
    }

    internal void FailedStep(Exception error)
    {
        _recordedFailure = true;
        _rejectedWrite = Rejected(Status(error)) && Cause(error) is HttpOperationException http &&
            http.Request?.Method?.ToString() is "POST" or "PUT" or "PATCH" or "DELETE";
        var timeout = error is TimeoutException || error is OperationCanceledException && _deadline.IsCancellationRequested;
        if (Phase == HelmOperationPhase.Hook ||
            Phase is HelmOperationPhase.Apply or HelmOperationPhase.Save && !Rejected(Status(error)))
            _uncertain = true;
        _steps.Add(new(Phase, timeout ? HelmStepOutcome.TimedOut : HelmStepOutcome.Failed));
    }

    internal HelmDiagnostic? Classify(Exception error)
    {
        var cause = Cause(error);
        var status = Status(cause);
        var code = cause switch
        {
            OperationCanceledException => _deadline.IsCancellationRequested ? "operation.timeout" : null,
            _ when _stage == DeploymentStage.Options => null,
            NotSupportedException when _stage == DeploymentStage.Validation => "validation.unsupported",
            ArgumentException when _stage == DeploymentStage.Validation => "validation.invalid_option",
            InvalidOperationException when _precondition is not null => _precondition,
            TimeoutException => "operation.timeout",
            OciRegistryException or RegistryCredentialStoreException => "registry.unavailable",
            HttpRequestException when _stage == DeploymentStage.Chart => "registry.unavailable",
            InvalidOperationException or InvalidDataException or ChartArchiveLimitExceededException
                or YamlException or ArgumentException or FormatException when _stage == DeploymentStage.Chart => "chart.invalid",
            YamlException or JsonException or ArgumentException or FormatException
                when _stage == DeploymentStage.Values => "validation.invalid_option",
            _ when _stage == DeploymentStage.Render && RenderAttempt.IsRenderError(cause) => "render.failed",
            YamlException when _stage == DeploymentStage.OpenSession => "kube.failed",
            HelmReleaseStoreException or InvalidDataException or YamlException when _stage == DeploymentStage.History => "storage.read",
            HttpOperationException or KubernetesException or HttpRequestException or IOException
                or UnauthorizedAccessException or HelmReleaseStoreException when Phase == HelmOperationPhase.Save => "storage.save",
            HttpOperationException or KubernetesException or HttpRequestException
                or KubernetesApiResourceNotFoundException or KubeConfigException => status == 403 ? "kube.forbidden" : "kube.failed",
            InvalidOperationException or YamlException when _stage is DeploymentStage.Hook
                or DeploymentStage.Apply or DeploymentStage.Wait => "kube.failed",
            IOException or UnauthorizedAccessException => "operation.io",
            _ => null
        };
        return code is null ? null : new HelmDiagnostic(Operation, code, Phase, _conflict ?? Revision, status, _field);
    }

    internal HelmOperationResult<HelmDeployment> Failed(HelmDiagnostic diagnostic)
    {
        if (!_recordedFailure)
            _steps.Add(new(Phase, diagnostic.Code == "operation.timeout" ? HelmStepOutcome.TimedOut : HelmStepOutcome.Failed));
        _diagnostics.Insert(0, diagnostic);
        // An unacknowledged dispatch dominates a later confirmed failure record.
        var mutation = !_possibleWrite ? HelmClusterMutation.None
            : _uncertain ? HelmClusterMutation.Unknown
            : _confirmedWrite && (_recordedFailure || Rejected(diagnostic.HttpStatus)) ? HelmClusterMutation.Partial
            : _rejectedWrite && !_otherEffectsPossible && _recovery == HelmRecoveryState.NotAttempted ? HelmClusterMutation.Failed
            : HelmClusterMutation.Unknown;
        return new(false, null, _diagnostics, mutation, Evidence());
    }

    internal HelmOperationResult<HelmDeployment> Completed()
    {
        if (_uncertain)
            return new(false, null, _diagnostics, HelmClusterMutation.Unknown, Evidence());
        var target = _target ?? throw new InvalidOperationException("No deployment target was selected.");
        if (!target.IsDryRun && _persisted != target.Revision)
            throw new InvalidOperationException("No deployment write was confirmed.");
        return new(true, target, _diagnostics,
            target.IsDryRun ? HelmClusterMutation.None : HelmClusterMutation.Succeeded, Evidence());
    }

    private HelmOperationEvidence Evidence() => new(Revision, _persisted, _recovery, _steps);

    private static bool Rejected(int? status) => status is 400 or 401 or 403 or 404 or 409 or 422;

    private static Exception Cause(Exception error)
        => error is KubernetesResourceOperationException { InnerException: { } cause } ? Cause(cause) : error;

    private static int? Status(Exception error)
    {
        var status = Cause(error) switch
        {
            HttpOperationException http => (int?)http.Response?.StatusCode,
            KubernetesException kube => kube.Status?.Code,
            HttpRequestException request => (int?)request.StatusCode,
            _ => null
        };
        return status is >= 100 and <= 599 ? status : null;
    }
}
