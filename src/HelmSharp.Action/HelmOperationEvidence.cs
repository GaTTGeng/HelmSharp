using System.Text.Json.Serialization;

namespace HelmSharp.Action;

/// <summary>What is known about Kubernetes writes made by this invocation, including release storage.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HelmClusterMutation>))]
public enum HelmClusterMutation
{
    /// <summary>A material write has an unresolved outcome. This takes precedence over partial success.</summary>
    Unknown,
    /// <summary>No cluster write was dispatched.</summary>
    None,
    /// <summary>Requested cluster changes and required persistence are confirmed.</summary>
    Succeeded,
    /// <summary>A write was definitively rejected and no earlier write took effect.</summary>
    Failed,
    /// <summary>The operation failed after confirmed writes and the relevant effects are known.</summary>
    Partial
}

/// <summary>Result of compensation, separate from the original operation.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HelmRecoveryState>))]
public enum HelmRecoveryState
{
    /// <summary>Recovery could not be confirmed.</summary>
    Unknown,
    /// <summary>No recovery was attempted.</summary>
    NotAttempted,
    /// <summary>Recovery was confirmed; the original failure still stands.</summary>
    Succeeded,
    /// <summary>Recovery failed.</summary>
    Failed
}

/// <summary>Safe context for a diagnostic or an observed step, never user-supplied text.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HelmOperationPhase>))]
public enum HelmOperationPhase
{
    /// <summary>The phase is unspecified.</summary>
    Unknown,
    /// <summary>Validate inputs or preconditions.</summary>
    Validate,
    /// <summary>Read or resolve inputs.</summary>
    Load,
    /// <summary>Render chart content.</summary>
    Render,
    /// <summary>Apply resources.</summary>
    Apply,
    /// <summary>Run a lifecycle hook.</summary>
    Hook,
    /// <summary>Execute a release test.</summary>
    Test,
    /// <summary>Wait for readiness or deletion.</summary>
    Wait,
    /// <summary>Persist a record.</summary>
    Save,
    /// <summary>Remove or clean up resources.</summary>
    Cleanup,
    /// <summary>Attempt compensation.</summary>
    Recover
}

/// <summary>Observation for a single step. Caller cancellation is not a step outcome.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HelmStepOutcome>))]
public enum HelmStepOutcome
{
    /// <summary>The step's effect could not be confirmed.</summary>
    Unknown,
    /// <summary>The step was not reached.</summary>
    NotRun,
    /// <summary>The step completed successfully.</summary>
    Succeeded,
    /// <summary>The step failed.</summary>
    Failed,
    /// <summary>An operation-owned deadline expired.</summary>
    TimedOut
}

/// <summary>One observation, using an optional item ordinal instead of names, manifests or raw logs.</summary>
public sealed class HelmOperationStep
{
    /// <summary>Captures a phase, its outcome and optionally a zero-based index within the phase.</summary>
    public HelmOperationStep(HelmOperationPhase phase, HelmStepOutcome outcome, int? itemIndex = null)
    {
        if (!Enum.IsDefined(phase)) throw new ArgumentOutOfRangeException(nameof(phase));
        if (!Enum.IsDefined(outcome)) throw new ArgumentOutOfRangeException(nameof(outcome));
        if (itemIndex < 0) throw new ArgumentOutOfRangeException(nameof(itemIndex));

        Phase = phase;
        Outcome = outcome;
        ItemIndex = itemIndex;
    }

    /// <summary>Phase in which the observation occurred.</summary>
    public HelmOperationPhase Phase { get; }

    /// <summary>What happened to this step, not the overall operation.</summary>
    public HelmStepOutcome Outcome { get; }

    /// <summary>Zero-based item index, or null for a phase-level observation.</summary>
    public int? ItemIndex { get; }
}

/// <summary>Structured facts retained even if a later step fails. No arbitrary text is captured.</summary>
public sealed class HelmOperationEvidence
{
    /// <summary>Copies observations in order. Omit unconfirmed revisions rather than substituting zero.</summary>
    public HelmOperationEvidence(
        int? attemptedRevision = null,
        int? persistedRevision = null,
        HelmRecoveryState recovery = HelmRecoveryState.Unknown,
        IReadOnlyList<HelmOperationStep>? steps = null)
    {
        if (attemptedRevision <= 0) throw new ArgumentOutOfRangeException(nameof(attemptedRevision));
        if (persistedRevision <= 0) throw new ArgumentOutOfRangeException(nameof(persistedRevision));
        if (!Enum.IsDefined(recovery)) throw new ArgumentOutOfRangeException(nameof(recovery));
        var snapshot = steps?.ToArray() ?? [];
        if (Array.Exists(snapshot, step => step is null))
            throw new ArgumentException("Steps cannot contain null entries.", nameof(steps));

        AttemptedRevision = attemptedRevision;
        PersistedRevision = persistedRevision;
        Recovery = recovery;
        Steps = Array.AsReadOnly(snapshot);
    }

    /// <summary>Positive revision intended by the operation, if known.</summary>
    public int? AttemptedRevision { get; }

    /// <summary>Positive revision confirmed written by this operation, if any.</summary>
    public int? PersistedRevision { get; }

    /// <summary>Compensation outcome. Do not infer this from a request flag.</summary>
    public HelmRecoveryState Recovery { get; }

    /// <summary>Read-only step observations in execution order.</summary>
    public IReadOnlyList<HelmOperationStep> Steps { get; }
}
