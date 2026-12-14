using System.Text;
using HelmSharp.Kube;
using HelmSharp.Release;
using static HelmSharp.Action.CommandFormatter;
using static HelmSharp.Action.HookExecutionWriter;
using static HelmSharp.Action.ManifestRecovery;
using static HelmSharp.Action.ReleaseHistoryPolicy;
using static HelmSharp.Action.ReleaseLifecycleCoordinator;

namespace HelmSharp.Action;

/// <summary>
/// Roll back to a stored target as a new revision. Only the reservation belongs to
/// this operation; recording its failure does not restore the prior resources.
/// </summary>
internal sealed class RollbackOperation(OperationContextFactory contexts, ReleaseSessionFactory sessions)
{
    internal async Task<CommandResult> RollbackAsync(
        string releaseName,
        int revision,
        string? @namespace = null,
        CancellationToken cancellationToken = default)
        => await RollbackAsync(new HelmRollbackRequest
        {
            ReleaseName = releaseName,
            Revision = revision,
            Namespace = @namespace,
            Wait = false
        }, cancellationToken);

    internal async Task<CommandResult> RollbackAsync(
        HelmRollbackRequest request,
        CancellationToken cancellationToken = default)
        => await RollbackCoreAsync(request, null, cancellationToken);

    internal Task<HelmOperationResult<HelmRollback>> RollbackResultAsync(
        HelmRollbackRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var attempt = new LifecycleAttempt(nameof(RollbackAsync));
        return attempt.RunAsync(() => RollbackCoreAsync(request, attempt, cancellationToken),
            attempt.Rollback, cancellationToken);
    }

    private async Task<CommandResult> RollbackCoreAsync(
        HelmRollbackRequest request, LifecycleAttempt? attempt, CancellationToken cancellationToken)
    {
        // --- 1. Validate request and pin down the operation scope ---
        RequestValidator.ValidateRollbackRequest(request, attempt is null ? null : attempt.InvalidField);
        attempt?.Validate(request.ReleaseName, request.TimeoutSeconds);
        attempt?.LoadingOptions(cancellationToken);
        var context = await contexts.CreateAsync(cancellationToken);
        var options = context.Options;
        attempt?.Options(options, request.ReleaseName, context.ResolveTimeout(request.TimeoutSeconds));
        RequestValidator.ValidateServerSideApplyOption(options);
        var timeout = context.ResolveTimeout(request.TimeoutSeconds);
        using var operation = OperationTimeout.Start(cancellationToken, timeout);
        var operationToken = operation.Token;
        var ns = context.ResolveNamespace(request.Namespace);
        attempt?.Start(request.ReleaseName, ns, operationToken);
        using var session = await sessions.OpenAsync(options, request.KubeConfigPath, request.KubeConfigContent, operationToken);
        var client = session.Client;
        var store = session.Store;

        // --- 2. Load release history and guard against concurrent operations ---
        var current = await store.GetLatestAsync(request.ReleaseName, ns, operationToken);
        if (current is null)
        {
            attempt?.Stop("release.not_found");
            return Fail(ReleaseNotFound(request.ReleaseName));
        }
        attempt?.Check(current);

        var storedHistory = await store.HistoryAsync(request.ReleaseName, ns, operationToken);
        attempt?.CheckHistory(storedHistory);
        if (HasActivePendingOperation(storedHistory))
        {
            attempt?.Stop("release.pending", storedHistory.Max(record => record.Revision));
            return Fail(OperationInProgress(request.ReleaseName));
        }

        // --- 3. Select the target revision ---
        // Explicit revision > 0 picks that exact record; revision 0 means "previous", the
        // highest revision below the current one (skipping uninstalled records).
        var targetRecord = request.Revision > 0
            ? storedHistory.FirstOrDefault(x => x.Revision == request.Revision)
            : storedHistory
                .Where(x => x.Status != "uninstalled" && x.Revision < current.Revision)
                .OrderByDescending(x => x.Revision)
                .FirstOrDefault();

        if (targetRecord is null)
        {
            attempt?.Stop("release.revision_missing", request.Revision);
            return Fail($"release has no revision {request.Revision}");
        }
        attempt?.Select(targetRecord.Revision);

        // --- 4. Build and reserve the pending-rollback record ---
        // The rollback is stored as a NEW revision (next number) carrying the target's
        // chart/manifest; reserving it up front marks the operation in-flight so a
        // concurrent lifecycle is rejected by the pending-op guard above.
        var (mainManifest, hooks) = StoredHookCodec.ResolveStoredManifest(targetRecord, ns);
        var (currentMainManifest, _) = StoredHookCodec.ResolveStoredManifest(current, ns);
        var hookExecutor = new HelmHookExecutor(client, options.FieldManager, timeout);
        var newRevision = await store.NextRevisionAsync(request.ReleaseName, ns, operationToken);
        var rollbackRecord = new HelmReleaseRecord
        {
            Name = request.ReleaseName,
            Namespace = ns,
            Revision = newRevision,
            Status = "pending-rollback",
            ChartName = targetRecord.ChartName,
            ChartVersion = targetRecord.ChartVersion,
            AppVersion = targetRecord.AppVersion,
            ChartApiVersion = targetRecord.ChartApiVersion,
            ChartDescription = targetRecord.ChartDescription,
            ChartType = targetRecord.ChartType,
            ChartKubeVersion = targetRecord.ChartKubeVersion,
            ChartValuesYaml = targetRecord.ChartValuesYaml,
            RawChartJson = targetRecord.RawChartJson,
            Manifest = mainManifest,
            ValuesYaml = targetRecord.ValuesYaml,
            ComputedValuesYaml = targetRecord.ComputedValuesYaml,
            FirstDeployedAt = targetRecord.FirstDeployedAt,
            UpdatedAt = DateTimeOffset.UtcNow,
            Description = request.Description ?? "Rollback complete",
            Notes = targetRecord.Notes,
            Hooks = hooks.Select(ToReleaseHook).ToList(),
            Labels = ResolveReleaseLabels([targetRecord], true, request.Labels)
        };

        var operationId = Guid.NewGuid().ToString("N");
        attempt?.Writing(newRevision);
        bool reserved;
        try
        {
            reserved = await store.TryCreateAsync(rollbackRecord, operationToken, operationId);
        }
        catch (Exception ex)
        {
            await PersistFailedRollbackAsync(attempt, store, WithHookExecution(rollbackRecord, hooks), operationId, ex);
            throw;
        }
        if (!reserved)
        {
            attempt?.Conflict();
            return Fail($"release revision {newRevision} already exists for {request.ReleaseName}");
        }
        attempt?.Saved(newRevision);

        var output = new StringBuilder();
        var appliedRollbackResources = new List<string>();
        var deletedRollbackResources = new List<string>();
        (string Manifest, IReadOnlyList<string> KeptResources) rollbackDeletion = (string.Empty, []);

        try
        {
            // --- 5. Pre-rollback hooks ---
            if (!request.DisableHooks && hooks.Any(h => h.Events.Contains(HelmHookEvent.PreRollback)))
            {
                attempt?.Enter(HelmOperationPhase.Hook);
                await foreach (var hookLine in hookExecutor.ExecuteHooksWithFailureHandlingAsync(hooks, HelmHookEvent.PreRollback, ns, operationToken))
                {
                    output.AppendLine(hookLine);
                }
                attempt?.HookCompleted(hookExecutor.HasAppliedResource);
            }

            // --- 6. Re-apply the target manifest, then remove current-only resources ---
            // Apply first so shared resources transition in place; afterwards delete what the
            // current revision added on top of the target (rollback-only delta), so nothing
            // from the rolled-away revision is left running. Keep-annotated resources survive.
            attempt?.Enter(HelmOperationPhase.Apply);
            var applier = new KubernetesManifestApplier(client, options.FieldManager)
            {
                ObserveDeletion = attempt is null ? null : attempt.Deleted
            };
            var rollbackOnlyManifest = await GetAttemptedOnlyManifestAsync(
                applier,
                mainManifest,
                currentMainManifest,
                ns,
                operationToken);
            rollbackDeletion = FilterManifestForDeletion(rollbackOnlyManifest, ns);

            await foreach (var resource in applier.ApplyAsync(mainManifest, ns, operationToken))
            {
                output.AppendLine($"Rolled back {resource}");
                attempt?.Applied();
                appliedRollbackResources.Add($"Applied {resource}");
            }

            attempt?.Enter(HelmOperationPhase.Cleanup);
            foreach (var keptResource in rollbackDeletion.KeptResources)
            {
                attempt?.Kept();
                output.AppendLine($"Kept rollback resource {keptResource} (helm.sh/resource-policy: keep)");
            }
            await foreach (var resource in applier.DeleteAsync(
                               rollbackDeletion.Manifest,
                               ns,
                               propagationPolicy: "Background",
                               cancellationToken: operationToken))
            {
                output.AppendLine($"Removed rollback resource {resource}");
                deletedRollbackResources.Add(resource);
            }

            // --- 7. Post-rollback hooks ---
            if (!request.DisableHooks && hooks.Any(h => h.Events.Contains(HelmHookEvent.PostRollback)))
            {
                attempt?.Enter(HelmOperationPhase.Hook);
                await foreach (var hookLine in hookExecutor.ExecuteHooksWithFailureHandlingAsync(hooks, HelmHookEvent.PostRollback, ns, operationToken))
                {
                    output.AppendLine(hookLine);
                }
                attempt?.HookCompleted(hookExecutor.HasAppliedResource);
            }

            // --- 8. Optionally wait for the restored resources to become ready ---
            if (request.Wait)
            {
                attempt?.Enter(HelmOperationPhase.Wait);
                output.AppendLine($"Waiting for resources to be ready (timeout: {timeout}s)...");
                var waiter = new KubernetesResourceWaiter(client, timeout);
                await foreach (var line in waiter.WaitForReadyAsync(mainManifest, ns, request.WaitForJobs, operationToken))
                    output.AppendLine(line);
            }

            // --- 9. Persist the new deployed revision ---
            // The manifest has been applied. Complete the durable release-state transition
            // independently of the operation deadline so history cannot retain two deployed
            // revisions when the timeout expires during this final save.
            attempt?.Enter(HelmOperationPhase.Save);
            await store.SaveAsync(rollbackRecord with
            {
                Status = "deployed",
                UpdatedAt = DateTimeOffset.UtcNow,
                Hooks = hooks.Select(ToReleaseHook).ToList()
            }, CancellationToken.None);
            attempt?.Saved(newRevision);
        }
        catch (Exception ex)
        {
            await PersistFailedRollbackAsync(
                attempt,
                store,
                WithHookExecution(rollbackRecord with
                {
                    AppliedManifest = GetSuccessfullyAppliedManifest(mainManifest, appliedRollbackResources, ns),
                    DeletedManifest = GetSuccessfullyDeletedManifest(
                        rollbackDeletion.Manifest, deletedRollbackResources, ns)
                }, hooks),
                operationId,
                ex);
            throw;
        }

        // --- 10. Supersede prior revisions and prune history ---
        var history = await store.HistoryAsync(request.ReleaseName, ns, CancellationToken.None);
        await SupersedeDeployedReleasesAsync(store, history.Where(record => record.Revision != newRevision), CancellationToken.None);
        var maxHistory = request.MaxHistory ?? options.MaxHistory;
        if (maxHistory > 0)
            await PruneOldReleasesAsync(store, request.ReleaseName, ns, maxHistory, CancellationToken.None);

        output.AppendLine($"Rollback to revision {targetRecord.Revision} was successful.");
        attempt?.Completed();
        return Ok(output.ToString());
    }

    /// <summary>
    /// Records a failed rollback: reserves the pending-rollback record if it is not yet
    /// observable, then marks it failed. Storage errors never replace the operation error.
    /// </summary>
    private static async Task PersistFailedRollbackAsync(
        LifecycleAttempt? attempt,
        HelmReleaseStore store,
        HelmReleaseRecord rollbackRecord,
        string operationId,
        Exception error)
    {
        attempt?.Interrupted(error);
        try
        {
            // A create response can be canceled before the API server makes its write
            // observable. Retrying the same create-only reservation settles that
            // ambiguity without replacing another operation's revision.
            if (await store.TryCreateAsync(rollbackRecord, CancellationToken.None, operationId))
                attempt?.Saved(rollbackRecord.Revision);
            var markedFailed = await store.TryMarkPendingRollbackFailedAsync(
                rollbackRecord,
                operationId,
                $"Rollback failed: {error.Message}",
                CancellationToken.None);
            if (markedFailed)
            {
                attempt?.Saved(rollbackRecord.Revision);
                await store.SaveAsync(rollbackRecord with
                {
                    Status = "failed",
                    UpdatedAt = DateTimeOffset.UtcNow,
                    Description = $"Rollback failed: {error.Message}"
                }, CancellationToken.None);
                attempt?.Saved(rollbackRecord.Revision);
            }
            attempt?.Recovery(markedFailed);
        }
        catch (Exception recoveryError)
        {
            attempt?.Recovery(false, recoveryError);
            // Preserve the operation failure when its lifecycle evidence cannot be stored.
        }
    }
}
