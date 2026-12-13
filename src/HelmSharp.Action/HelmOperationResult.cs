namespace HelmSharp.Action;

/// <summary>
/// A completed operation. This is not a command transcript or a persisted release record.
/// Caller cancellation propagates as <see cref="OperationCanceledException"/> instead of producing a result.
/// </summary>
/// <typeparam name="T">An immutable reference payload, such as a domain snapshot or read-only collection.</typeparam>
public sealed class HelmOperationResult<T> where T : class
{
    /// <summary>Captures the outcome, copying the diagnostics in order. The payload itself is not cloned.</summary>
    /// <param name="succeeded">Whether the requested work completed successfully.</param>
    /// <param name="value">Required on success, absent on failure. An empty collection is a valid value.</param>
    /// <param name="diagnostics">Never null. Failure requires an error; success allows only information and warnings.</param>
    /// <param name="clusterMutation">What is known about Kubernetes writes, not local or registry effects.</param>
    /// <param name="evidence">Optional confirmed facts, including facts retained after a failure.</param>
    /// <exception cref="ArgumentException">The supplied facts do not describe a consistent terminal result.</exception>
    public HelmOperationResult(
        bool succeeded,
        T? value,
        IReadOnlyList<HelmDiagnostic> diagnostics,
        HelmClusterMutation clusterMutation,
        HelmOperationEvidence? evidence = null)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (!Enum.IsDefined(clusterMutation))
            throw new ArgumentOutOfRangeException(nameof(clusterMutation));
        if (succeeded != (value is not null))
            throw new ArgumentException("Only successful operations must carry a value.", nameof(value));

        var snapshot = diagnostics.ToArray();
        if (Array.Exists(snapshot, diagnostic => diagnostic is null))
            throw new ArgumentException("Diagnostics cannot contain null entries.", nameof(diagnostics));
        var hasErrors = Array.Exists(snapshot, diagnostic => diagnostic.Severity == HelmDiagnosticSeverity.Error);
        if (succeeded == hasErrors)
            throw new ArgumentException("Only failed operations must carry an error.", nameof(diagnostics));
        if (succeeded && clusterMutation is not (HelmClusterMutation.None or HelmClusterMutation.Succeeded))
            throw new ArgumentException("A successful operation cannot have failed or uncertain writes.", nameof(clusterMutation));
        if (clusterMutation is (HelmClusterMutation.None or HelmClusterMutation.Failed) && evidence?.PersistedRevision is not null)
            throw new ArgumentException("A persisted revision requires a confirmed write.", nameof(evidence));

        Succeeded = succeeded;
        Value = value;
        Diagnostics = Array.AsReadOnly(snapshot);
        ClusterMutation = clusterMutation;
        Evidence = evidence;
    }

    /// <summary>True for successful completion, including success with warnings.</summary>
    public bool Succeeded { get; }

    /// <summary>The domain payload on success. It may contain sensitive content; authorize it before serialization.</summary>
    public T? Value { get; }

    /// <summary>Ordered, read-only diagnostics, separate from the domain payload.</summary>
    public IReadOnlyList<HelmDiagnostic> Diagnostics { get; }

    /// <summary>Certainty of this invocation's Kubernetes writes, independent of non-cluster effects.</summary>
    public HelmClusterMutation ClusterMutation { get; }

    /// <summary>Confirmed facts, not a substitute for the success payload.</summary>
    public HelmOperationEvidence? Evidence { get; }
}
