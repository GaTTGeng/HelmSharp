using HelmSharp.Kube;
using HelmSharp.Release;
using k8s;
using k8s.Autorest;
using k8s.Exceptions;
using YamlDotNet.Core;

namespace HelmSharp.Action;

/// <summary>One ordered run. LastRun on a skipped hook may belong to a previous invocation.</summary>
internal sealed class ReleaseTestExecution
{
    private readonly HelmReleaseRecord _record;
    private readonly string _namespace;
    private readonly List<HelmHook> _hooks;

    internal ReleaseTestExecution(HelmReleaseRecord record, string namespaceName)
    {
        _record = record;
        _namespace = namespaceName;
        _hooks = StoredHookCodec.ResolveStoredManifest(record, namespaceName).Hooks;
        Tests = _hooks.Where(h => h.Events.Contains(HelmHookEvent.Test))
            .OrderBy(h => h.Weight)
            .ThenBy(h => h.Name, StringComparer.Ordinal)
            .ThenBy(h => h.Kind, StringComparer.Ordinal)
            .ThenBy(h => h.Path, StringComparer.Ordinal)
            .ToList();
        Outcomes = Enumerable.Repeat(HelmStepOutcome.NotRun, Tests.Count).ToArray();
    }

    internal IReadOnlyList<HelmHook> Tests { get; }
    internal HelmStepOutcome[] Outcomes { get; }

    internal Task<bool> PersistAsync(HelmReleaseStore store)
        => HookExecutionWriter.PersistHookExecutionAsync(store, _record, _hooks);

    internal async Task ExecuteAsync(
        HelmHookExecutor executor,
        OperationTimeout operation,
        CancellationToken caller,
        Action<string>? legacyOutput = null)
    {
        // Execute separately so each hook gets its own cleanup and an ordinary failure
        // doesn't stop subsequent tests. Only the command boundary receives raw output.
        for (var i = 0; i < Tests.Count; i++)
        {
            var hook = Tests[i];
            try
            {
                await foreach (var line in executor.ExecuteHooksAsync(
                    [hook], HelmHookEvent.Test, _namespace, operation.Token))
                    legacyOutput?.Invoke(line);

                Outcomes[i] = HelmStepOutcome.Succeeded;
                legacyOutput?.Invoke($"PASSED: {hook.Name}");
            }
            catch (OperationCanceledException) when (caller.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException ex) when (operation.HasTimedOut)
            {
                Outcomes[i] = HelmStepOutcome.TimedOut;
                legacyOutput?.Invoke($"FAILED: {hook.Name}: {ex.Message}");
                break;
            }
            catch (Exception ex) when (legacyOutput is not null || IsHookFailure(ex))
            {
                // A local Pod/Job wait can expire independently of the linked deadline.
                Outcomes[i] = ex is TimeoutException ? HelmStepOutcome.TimedOut : HelmStepOutcome.Failed;
                legacyOutput?.Invoke($"FAILED: {hook.Name}: {ex.Message}");
            }
        }
    }

    // Preserve the command's catch-all above. Typed calls propagate unexpected faults
    // and cancellations not owned by either token, even when wrapped by the applier.
    private static bool IsHookFailure(Exception error)
        => error is KubernetesResourceOperationException { InnerException: { } cause }
            ? IsHookFailure(cause)
            : error is InvalidOperationException or TimeoutException or HttpOperationException
                or KubernetesException or HttpRequestException or KubernetesApiResourceNotFoundException
                or IOException or UnauthorizedAccessException or YamlException or InvalidDataException;
}
