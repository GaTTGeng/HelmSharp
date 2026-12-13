using HelmSharp.Kube;
using HelmSharp.Release;
using k8s;
using k8s.Autorest;
using k8s.Exceptions;
using YamlDotNet.Core;
using static HelmSharp.Action.KubernetesFailure;

namespace HelmSharp.Action;

/// <summary>Per-call observations only. Never calls the store, runs hooks or sends requests.</summary>
internal sealed class LifecycleAttempt(string operation)
{
    private readonly List<HelmDiagnostic> _diagnostics = [];
    private readonly List<HelmOperationStep> _steps = [];
    private HelmOperationPhase _phase = HelmOperationPhase.Validate;
    private HelmRecoveryState _recovery = HelmRecoveryState.NotAttempted;
    private CancellationToken _deadline;
    private string? _field;
    private string _name = string.Empty;
    private string _namespace = string.Empty;
    private int? _target;
    private int? _attempted;
    private int? _persisted;
    private bool _loadingOptions;
    private bool _historyOnly;
    private bool _confirmed;
    private bool _uncertain;
    private bool _rejected;
    private bool _hookCompleted;
    private bool _interrupted;
    private bool _completed;
    private int _deleted;
    private int _absent;
    private int _kept;
    private int _purged;

    internal async Task<HelmOperationResult<T>> RunAsync<T>(
        Func<Task<CommandResult>> run, Func<T> result, CancellationToken caller) where T : class
    {
        caller.ThrowIfCancellationRequested();
        try
        {
            await run();
        }
        catch (Exception error) when (caller.IsCancellationRequested && error is not OperationCanceledException)
        {
            throw new OperationCanceledException(caller);
        }
        catch (Exception error) when (Diagnostic(error) is { } diagnostic)
        {
            caller.ThrowIfCancellationRequested();
            if (!_interrupted)
                Interrupted(error);
            _diagnostics.Insert(0, diagnostic);
        }

        caller.ThrowIfCancellationRequested();
        var ok = _diagnostics.Count == 0;
        if (ok && !_completed)
            throw new InvalidOperationException("The lifecycle did not record its terminal state.");
        var mutation = _uncertain ? HelmClusterMutation.Unknown
            : _confirmed ? (ok ? HelmClusterMutation.Succeeded : HelmClusterMutation.Partial)
            : _rejected ? HelmClusterMutation.Failed : HelmClusterMutation.None;
        return new(ok, ok ? result() : null, _diagnostics, mutation,
            new HelmOperationEvidence(_attempted, _persisted, _recovery, _steps));
    }

    internal void Completed() => _completed = true;

    internal HelmRollback Rollback() => new(_name, _namespace, _target!.Value, _persisted!.Value);

    internal HelmRemoval Removal() => new(_name, _namespace, _target!.Value, _historyOnly,
        _attempted is not null ? _persisted : null, _deleted, _absent, _kept, _purged);

    internal void InvalidField(string field) => _field = field;

    private void Invalid(string field)
    {
        InvalidField(field);
        throw new ArgumentException("Invalid lifecycle option.", field);
    }

    internal void ValidateUninstall(HelmUninstallRequest request)
    {
        // With no wait a non-positive timeout disables the operation timer. Hooks
        // still use the configured fallback selected by ResolveUninstallHookTimeout.
        var timeout = request.Wait || request.TimeoutSeconds > 0 ? request.TimeoutSeconds : null;
        Validate(request.ReleaseName, timeout);
    }

    internal void Validate(string name, int? timeout)
    {
        if (string.IsNullOrWhiteSpace(name) || !RequestValidator.IsHistoryLabel(name))
            Invalid("ReleaseName");
        if (timeout is <= 0 || (long?)timeout * 1000 > uint.MaxValue - 1)
            Invalid("TimeoutSeconds");
    }

    internal void LoadingOptions(CancellationToken deadline)
    {
        _loadingOptions = true;
        _deadline = deadline;
    }

    internal void Options(HelmExecutionOptions options, string name, int? timeout)
    {
        _loadingOptions = false;
        if (options.ServerSideApply)
            InvalidField(nameof(options.ServerSideApply));
        else
            Validate(name, timeout);
    }

    internal void Start(string name, string ns, CancellationToken deadline)
    {
        if (string.IsNullOrWhiteSpace(ns))
            Invalid("Namespace");
        _name = name;
        _namespace = ns;
        _deadline = deadline;
        Enter(HelmOperationPhase.Load);
    }

    internal void Check(HelmReleaseRecord? record)
    {
        if (record is not null && (record.Name != _name || record.Namespace != _namespace || record.Revision <= 0))
            throw new InvalidDataException("Unexpected release identity.");
    }

    internal void CheckHistory(IEnumerable<HelmReleaseRecord> history)
    {
        foreach (var record in history) Check(record);
    }

    internal void Stop(string code, int? revision = null, string? field = null)
    {
        _diagnostics.Add(new(operation, code, _phase, revision is > 0 ? revision : null, field: field));
        _steps.Add(new(_phase, HelmStepOutcome.Failed));
    }

    internal void Select(int revision, bool historyOnly = false)
    {
        _target = revision;
        _historyOnly = historyOnly;
    }

    internal void Writing(int? revision = null)
    {
        if (revision is <= 0)
            throw new InvalidDataException("Invalid next revision.");
        _attempted = revision;
        Enter(HelmOperationPhase.Save);
    }

    internal void Conflict()
    {
        _rejected = true;
        Stop("release.revision_conflict", _target);
    }

    internal void Saved(int revision)
    {
        _persisted = revision;
        _confirmed = true;
        _steps.Add(new(HelmOperationPhase.Save, HelmStepOutcome.Succeeded));
    }

    internal void Purged()
    {
        _confirmed = true;
        _steps.Add(new(HelmOperationPhase.Save, HelmStepOutcome.Succeeded, _purged++));
    }

    internal void Enter(HelmOperationPhase phase)
    {
        _phase = phase;
        _hookCompleted = false;
    }

    internal void HookCompleted(bool applied)
    {
        _confirmed |= applied;
        _hookCompleted = true;
        _steps.Add(new(HelmOperationPhase.Hook, HelmStepOutcome.Succeeded));
    }

    internal void SavingHook()
    {
        _uncertain |= !_hookCompleted;
        _phase = HelmOperationPhase.Save;
    }

    internal void HookSaved(bool saved)
    {
        if (saved)
            Saved(_target!.Value);
        else
            Stop("release.revision_missing", _target);
        _phase = HelmOperationPhase.Hook;
    }

    internal void Applied()
    {
        _confirmed = true;
        _steps.Add(new(HelmOperationPhase.Apply, HelmStepOutcome.Succeeded));
    }

    internal void Kept()
    {
        _steps.Add(new(HelmOperationPhase.Cleanup, HelmStepOutcome.NotRun, _deleted + _absent + _kept));
        _kept++;
    }

    internal void Deleted(bool acknowledged)
    {
        _steps.Add(new(HelmOperationPhase.Cleanup, HelmStepOutcome.Succeeded, _deleted + _absent + _kept));
        if (acknowledged)
        {
            _confirmed = true;
            _deleted++;
        }
        else
            _absent++;
    }

    internal void Interrupted(Exception error)
    {
        _interrupted = true;
        var status = Status(error);
        var method = (Cause(error) as HttpOperationException)?.Request?.Method;
        var rejected = Rejected(status) && method is not null && method != HttpMethod.Get;
        _rejected |= rejected;
        var unresolved = _phase == HelmOperationPhase.Hook ||
            _phase is HelmOperationPhase.Apply or HelmOperationPhase.Cleanup or HelmOperationPhase.Save &&
            method != HttpMethod.Get && !rejected;
        _uncertain |= unresolved;
        var timeout = error is TimeoutException || error is OperationCanceledException && _deadline.IsCancellationRequested;
        _steps.Add(new(_phase, timeout ? HelmStepOutcome.TimedOut :
            unresolved ? HelmStepOutcome.Unknown : HelmStepOutcome.Failed));
    }

    // Compensation here concerns only the owned pending reservation, never the resources.
    internal void Recovery(bool completed, Exception? error = null)
    {
        var rejected = Rejected(error is null ? null : Status(error));
        _recovery = completed ? HelmRecoveryState.Succeeded
            : rejected ? HelmRecoveryState.Failed : HelmRecoveryState.Unknown;
        _steps.Add(new(HelmOperationPhase.Recover, completed ? HelmStepOutcome.Succeeded
            : rejected ? HelmStepOutcome.Failed : HelmStepOutcome.Unknown));
        if (!completed)
        {
            _uncertain |= !rejected;
            _diagnostics.Add(new(operation, "storage.save", HelmOperationPhase.Recover,
                _attempted, error is null ? null : Status(error)));
        }
    }

    private HelmDiagnostic? Diagnostic(Exception error)
    {
        var cause = Cause(error);
        var status = Status(cause);
        var code = cause switch
        {
            OperationCanceledException => _deadline.IsCancellationRequested ? "operation.timeout" : null,
            _ when _loadingOptions => null,
            ArgumentException when _phase == HelmOperationPhase.Validate => "validation.invalid_option",
            NotSupportedException when _phase == HelmOperationPhase.Validate => "validation.unsupported",
            TimeoutException => "operation.timeout",
            InvalidDataException or HelmReleaseStoreException or YamlException
                when _phase == HelmOperationPhase.Load => "storage.read",
            HttpOperationException or KubernetesException or HttpRequestException or IOException
                or UnauthorizedAccessException or HelmReleaseStoreException
                when _phase == HelmOperationPhase.Save => "storage.save",
            HttpOperationException or KubernetesException or HttpRequestException or KubeConfigException
                or KubernetesApiResourceNotFoundException => status == 403 ? "kube.forbidden" : "kube.failed",
            InvalidOperationException or YamlException when _phase is HelmOperationPhase.Hook
                or HelmOperationPhase.Apply or HelmOperationPhase.Cleanup or HelmOperationPhase.Wait => "kube.failed",
            IOException or UnauthorizedAccessException => "operation.io",
            _ => null
        };
        return code is null ? null : new HelmDiagnostic(operation, code, _phase, _target, status, _field);
    }
}
