using HelmSharp.Chart;
using HelmSharp.Registry;
using YamlDotNet.Core;

namespace HelmSharp.Action;

internal enum DistributionStep { Options, Chart, Package, Download, Publish, Lock, Resolve, Install, WriteLock }

/// <summary>Only known errors at an operation boundary become catalog entries. Never inspect exception text.</summary>
internal sealed class DistributionAttempt(string operation, CancellationToken token)
{
    private readonly List<HelmDiagnostic> _diagnostics = [];
    private DistributionStep _step;

    internal void Enter(DistributionStep step)
    {
        token.ThrowIfCancellationRequested();
        _step = step;
    }

    internal void Warn(string code) => _diagnostics.Add(new(operation, code, HelmOperationPhase.Load));

    internal void Check(DependencyRun run)
    {
        if (run.Failed)
            throw new InvalidDataException("The dependency operation failed.");
        if (run.Digest is null)
            Warn("dependency.none");
    }

    internal async Task<HelmOperationResult<T>> RunAsync<T>(string input, string field,
        Func<Task<T>> execute, string? unsupported = null) where T : class
    {
        token.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(input))
            return Failure<T>(new(operation, "validation.invalid_option", HelmOperationPhase.Validate, field: field));
        if (unsupported is not null)
            return Failure<T>(new(operation, "validation.unsupported", HelmOperationPhase.Validate, field: unsupported));

        try
        {
            var value = await execute();
            token.ThrowIfCancellationRequested();
            return new(true, value, _diagnostics, HelmClusterMutation.None);
        }
        catch (TimeoutException) when (token.IsCancellationRequested)
        {
            throw new OperationCanceledException(token);
        }
        catch (Exception error) when (Classify(error) is { } diagnostic)
        {
            token.ThrowIfCancellationRequested();
            return Failure<T>(diagnostic);
        }
    }

    private HelmOperationResult<T> Failure<T>(HelmDiagnostic error) where T : class
    {
        _diagnostics.Add(error);
        return new(false, null, _diagnostics, HelmClusterMutation.None);
    }

    private HelmDiagnostic? Classify(Exception error)
    {
        if (_step == DistributionStep.Options || error is OperationCanceledException)
            return null;

        var phase = _step is DistributionStep.Package or DistributionStep.Publish or
            DistributionStep.Install or DistributionStep.WriteLock ? HelmOperationPhase.Save : HelmOperationPhase.Load;
        if (error is OciRegistryException or RegistryCredentialStoreException or HttpRequestException)
        {
            var status = error switch
            {
                OciRegistryException registry => (int?)registry.StatusCode,
                HttpRequestException http => (int?)http.StatusCode,
                _ => null
            };
            return new(operation, "registry.unavailable", phase, httpStatus: status is >= 100 and <= 599 ? status : null);
        }
        if (error is NotSupportedException or UnsupportedDependencySourceException)
            return new(operation, "validation.unsupported", phase);
        if (_step == DistributionStep.Lock && error is InvalidDataException or YamlException or FormatException)
            return new(operation, "dependency.invalid_lock", phase);
        if (error is IOException or UnauthorizedAccessException)
            return new(operation, "operation.io", phase);
        if (error is TimeoutException && _step is DistributionStep.Download or DistributionStep.Publish or DistributionStep.Resolve)
            return new(operation, "operation.timeout", phase);
        if (error is ArgumentException or FormatException)
            return new(operation, "validation.invalid_option", HelmOperationPhase.Validate);
        if (error is InvalidOperationException or InvalidDataException or ChartArchiveLimitExceededException or YamlException)
        {
            var code = _step switch
            {
                DistributionStep.Resolve or DistributionStep.Install or DistributionStep.WriteLock => "dependency.failed",
                DistributionStep.Download or DistributionStep.Publish => "registry.unavailable",
                _ => "chart.invalid"
            };
            return new(operation, code, phase);
        }
        return null;
    }
}
