using HelmSharp.Release;
using k8s;
using k8s.Autorest;
using k8s.Exceptions;
using YamlDotNet.Core;

namespace HelmSharp.Action;

/// <summary>Runs stored release tests through the built-in Kubernetes client, not a command transcript.</summary>
/// <remarks>Only run trusted hooks. Tests can create and delete resources and update release storage.</remarks>
public sealed class HelmReleaseTestOperations
{
    private const string Operation = nameof(IHelmClient.TestAsync);
    private readonly OperationContextFactory _contexts;
    private readonly ReleaseSessionFactory _sessions;

    /// <summary>Uses application-owned options resolved separately for each test run.</summary>
    public HelmReleaseTestOperations(IHelmOptionsProvider optionsProvider)
        : this(optionsProvider, new ReleaseSessionFactory(KubernetesClientFactory.CreateAsync))
    {
    }

    internal HelmReleaseTestOperations(IHelmOptionsProvider optionsProvider, ReleaseSessionFactory sessions)
    {
        ArgumentNullException.ThrowIfNull(optionsProvider);
        _contexts = new OperationContextFactory(optionsProvider);
        _sessions = sessions;
    }

    /// <summary>Runs the latest deployed revision's test hooks once, in weight/name/kind/path order.</summary>
    /// <param name="releaseName">Release to test.</param>
    /// <param name="namespace">Target namespace or null for the configured default.</param>
    /// <param name="timeoutSeconds">Positive deadline in seconds, or null for the configured timeout.</param>
    /// <param name="showLogs">Reports a warning instead of collecting pod logs. Execution evidence is always structured.</param>
    /// <param name="cancellationToken">Caller cancellation throws after hook metadata finalization.</param>
    /// <returns>Read the indexed test steps and separate save step in Evidence even on failure.</returns>
    public async Task<HelmOperationResult<HelmTestRun>> TestResultAsync(
        string releaseName,
        string? @namespace = null,
        int? timeoutSeconds = null,
        bool showLogs = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(releaseName);
        if (!RequestValidator.IsHistoryLabel(releaseName))
            return Invalid("ReleaseName");

        try
        {
            OperationContext context;
            try
            {
                context = await _contexts.CreateAsync(cancellationToken);
            }
            catch (Exception error) when (IsStorageOrTransportError(error))
            {
                cancellationToken.ThrowIfCancellationRequested();
                return LoadError(error);
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (context.Options.ServerSideApply)
                return Invalid(nameof(HelmExecutionOptions.ServerSideApply), "validation.unsupported");
            var ns = context.ResolveNamespace(@namespace);
            if (string.IsNullOrWhiteSpace(ns))
                return Invalid("Namespace");
            var timeout = context.ResolveTimeout(timeoutSeconds);
            if (timeout <= 0 || (long)timeout * 1000 > uint.MaxValue - 1)
                return Invalid("TimeoutSeconds");

            using var operation = OperationTimeout.StartIfPositive(cancellationToken, timeout);
            var result = await RunAsync(context.Options, releaseName, ns, timeout, showLogs, operation, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }
        catch (Exception error) when (error is not OperationCanceledException && cancellationToken.IsCancellationRequested)
        {
            // Even a failed metadata save must not turn caller cancellation into a result.
            throw new OperationCanceledException(cancellationToken);
        }
    }

    private async Task<HelmOperationResult<HelmTestRun>> RunAsync(
        HelmExecutionOptions options, string releaseName, string ns, int timeout, bool showLogs,
        OperationTimeout operation, CancellationToken caller)
    {
        var loading = true;
        try
        {
            using var session = await _sessions.OpenAsync(options, null, null, operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            var record = await session.Store.GetLatestAsync(releaseName, ns, operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            if (record is null)
                return LoadError("release.not_found");
            if (record.Revision <= 0 || record.Name != releaseName || record.Namespace != ns)
                return LoadError("storage.read");

            var run = new ReleaseTestExecution(record, ns);
            var diagnostics = new List<HelmDiagnostic>();
            if (showLogs)
                diagnostics.Add(new HelmDiagnostic(Operation, "test.logs_unavailable", HelmOperationPhase.Test, record.Revision));

            operation.Token.ThrowIfCancellationRequested();
            if (run.Tests.Count == 0)
                return new(true, new HelmTestRun(record, run.Tests), diagnostics, HelmClusterMutation.None,
                    new HelmOperationEvidence(recovery: HelmRecoveryState.NotAttempted));

            loading = false;
            var executor = new HelmHookExecutor(session.Client, options.FieldManager, timeout);
            return await ExecuteAsync(run, record, session.Store, executor, diagnostics, operation, caller);
        }
        catch (OperationCanceledException) when (loading && operation.HasTimedOut && !caller.IsCancellationRequested)
        {
            return LoadError("operation.timeout");
        }
        catch (Exception error) when (loading && IsStorageOrTransportError(error))
        {
            return LoadError(error);
        }
    }

    private static async Task<HelmOperationResult<HelmTestRun>> ExecuteAsync(
        ReleaseTestExecution run, HelmReleaseRecord record, HelmReleaseStore store, HelmHookExecutor executor,
        List<HelmDiagnostic> diagnostics, OperationTimeout operation, CancellationToken caller)
    {
        var save = HelmStepOutcome.Unknown;
        try
        {
            await run.ExecuteAsync(executor, operation, caller);
            if (run.Outcomes.Contains(HelmStepOutcome.Failed))
                diagnostics.Add(new HelmDiagnostic(Operation, "test.failed", HelmOperationPhase.Test, record.Revision));
            if (run.Outcomes.Contains(HelmStepOutcome.TimedOut))
                diagnostics.Add(new HelmDiagnostic(Operation, "operation.timeout", HelmOperationPhase.Test, record.Revision));
        }
        finally
        {
            // Reload the same revision once, even during cancellation. A missing revision
            // is not a confirmed write. Keep hook observations if finalization fails.
            try
            {
                if (await run.PersistAsync(store))
                    save = HelmStepOutcome.Succeeded;
                else
                {
                    save = HelmStepOutcome.NotRun;
                    diagnostics.Add(new HelmDiagnostic(Operation, "release.revision_missing", HelmOperationPhase.Save, record.Revision));
                }
            }
            catch (Exception error) when (IsStorageOrTransportError(error))
            {
                var status = HttpStatus(error);
                if (status is 401 or 403)
                    save = HelmStepOutcome.Failed;
                diagnostics.Add(new HelmDiagnostic(Operation, "storage.save", HelmOperationPhase.Save, record.Revision, status));
            }
        }

        var steps = run.Outcomes.Select((outcome, i) => new HelmOperationStep(HelmOperationPhase.Test, outcome, i))
            .Append(new HelmOperationStep(HelmOperationPhase.Save, save)).ToArray();
        var saved = save == HelmStepOutcome.Succeeded;
        var evidence = new HelmOperationEvidence(record.Revision, saved ? record.Revision : null, steps: steps);
        var passed = run.Outcomes.All(outcome => outcome == HelmStepOutcome.Succeeded);
        if (passed && saved)
            return new(true, new HelmTestRun(record, run.Tests), diagnostics, HelmClusterMutation.Succeeded, evidence);

        // A failed hook may have applied resources or attempted cleanup. A confirmed
        // release save alone cannot resolve those effects.
        var mutation = passed && executor.HasAppliedResource && save != HelmStepOutcome.Unknown
            ? HelmClusterMutation.Partial
            : HelmClusterMutation.Unknown;
        return new(false, null, diagnostics, mutation, evidence);
    }

    private static HelmOperationResult<HelmTestRun> Invalid(string field, string code = "validation.invalid_option")
        => new(false, null, [new HelmDiagnostic(Operation, code, HelmOperationPhase.Validate, field: field)], HelmClusterMutation.None);

    private static HelmOperationResult<HelmTestRun> LoadError(Exception error)
    {
        var status = HttpStatus(error);
        return LoadError(error switch
        {
            HelmReleaseStoreException or InvalidDataException or YamlException => "storage.read",
            IOException or UnauthorizedAccessException => "operation.io",
            _ => status == 403 ? "kube.forbidden" : "kube.failed"
        }, status);
    }

    private static HelmOperationResult<HelmTestRun> LoadError(string code, int? status = null)
        => new(false, null, [new HelmDiagnostic(Operation, code, HelmOperationPhase.Load, httpStatus: status)], HelmClusterMutation.None);

    private static bool IsStorageOrTransportError(Exception error)
        => error is HelmReleaseStoreException or InvalidDataException or YamlException or KubeConfigException
            or IOException or UnauthorizedAccessException or HttpOperationException or KubernetesException or HttpRequestException;

    private static int? HttpStatus(Exception error)
    {
        var status = error switch
        {
            HttpOperationException http => (int?)http.Response?.StatusCode,
            KubernetesException kube => kube.Status?.Code,
            HttpRequestException request => (int?)request.StatusCode,
            _ => null
        };
        return status is >= 100 and <= 599 ? status : null;
    }
}

/// <summary>Successful release test run. Names are authorized domain data, not diagnostics.</summary>
public sealed class HelmTestRun : HelmReleaseIdentity
{
    internal HelmTestRun(HelmReleaseRecord record, IReadOnlyList<HelmHook> hooks) : base(record)
        => Tests = Array.AsReadOnly(hooks.Select(hook => new HelmPassedTest(hook)).ToArray());

    /// <summary>Passed hooks in execution order. Empty when the deployed revision has no tests.</summary>
    public IReadOnlyList<HelmPassedTest> Tests { get; }
}

/// <summary>One completed hook, without its manifest, progress messages or pod logs.</summary>
public sealed class HelmPassedTest
{
    internal HelmPassedTest(HelmHook hook)
    {
        Name = hook.Name;
        Kind = hook.Kind;
        StartedAt = hook.LastRunStartedAt;
        CompletedAt = hook.LastRunCompletedAt;
    }

    /// <summary>Resource name stored with the hook.</summary>
    public string Name { get; }
    /// <summary>Resource kind stored with the hook.</summary>
    public string Kind { get; }
    /// <summary>Start of this execution.</summary>
    public DateTimeOffset? StartedAt { get; }
    /// <summary>Completion of this execution.</summary>
    public DateTimeOffset? CompletedAt { get; }
}
