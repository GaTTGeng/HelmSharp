using System.Text;
using static HelmSharp.Action.CommandFormatter;

namespace HelmSharp.Action;

/// <summary>Own the command session and output. The legacy showLogs flag remains a no-op.</summary>
internal sealed class ReleaseTestOperation(OperationContextFactory contexts, ReleaseSessionFactory sessions)
{
    public async Task<CommandResult> TestAsync(
        string releaseName,
        string? @namespace = null,
        int? timeoutSeconds = null,
        bool showLogs = false,
        CancellationToken cancellationToken = default)
    {
        var context = await contexts.CreateAsync(cancellationToken);
        var options = context.Options;
        RequestValidator.ValidateServerSideApplyOption(options);
        var ns = context.ResolveNamespace(@namespace);
        var timeout = context.ResolveTimeout(timeoutSeconds);
        using var operation = OperationTimeout.StartIfPositive(cancellationToken, timeout);
        var operationToken = operation.Token;
        using var session = await sessions.OpenAsync(options, null, null, operationToken);
        var latest = await session.Store.GetLatestAsync(releaseName, ns, operationToken);
        if (latest is null)
            return Fail(ReleaseNotFound(releaseName));

        var run = new ReleaseTestExecution(latest, ns);
        if (run.Tests.Count == 0)
            return Ok($"No test hooks found for release {releaseName}");

        var output = new StringBuilder();
        output.AppendLine($"TESTING: {releaseName}");
        try
        {
            var executor = new HelmHookExecutor(session.Client, options.FieldManager, timeout);
            await run.ExecuteAsync(executor, operation, cancellationToken, line => output.AppendLine(line));
        }
        finally
        {
            await run.PersistAsync(session.Store);
        }

        var passed = run.Outcomes.Count(o => o == HelmStepOutcome.Succeeded);
        var failed = run.Outcomes.Count(o => o is HelmStepOutcome.Failed or HelmStepOutcome.TimedOut);
        output.AppendLine();
        output.AppendLine($"TEST RESULTS: {passed} passed, {failed} failed, {run.Tests.Count} total");

        return failed > 0
            ? Fail(output.ToString())
            : Ok(output.ToString());
    }
}
