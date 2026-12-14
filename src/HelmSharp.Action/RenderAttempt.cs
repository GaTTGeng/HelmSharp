using System.Text.Json;
using HelmSharp.Chart;
using HelmSharp.Engine;
using HelmSharp.Registry;
using HelmSharp.Release;
using k8s;
using k8s.Autorest;
using k8s.Exceptions;
using YamlDotNet.Core;

namespace HelmSharp.Action;

internal enum RenderStep { Options, Namespace, OpenReader, History, Resolve, Load, Values, Render }

/// <summary>One typed invocation. Only known failures at their point of origin become diagnostics.</summary>
internal sealed class RenderAttempt(string operation, CancellationToken token)
{
    private readonly List<HelmDiagnostic> _diagnostics = [];
    private RenderStep _step;

    internal void Enter(RenderStep step)
    {
        token.ThrowIfCancellationRequested();
        _step = step;
    }

    internal void BeforeReader(string ns)
    {
        Enter(RenderStep.Namespace);
        ArgumentException.ThrowIfNullOrWhiteSpace(ns);
        Enter(RenderStep.OpenReader);
    }

    internal void Report(string code, HelmOperationPhase phase)
        => _diagnostics.Add(new HelmDiagnostic(operation, code, phase));

    internal async Task<HelmOperationResult<T>> RunAsync<T>(
        string chart,
        Func<RenderAttempt, Task<T>> execute,
        string? releaseName = null,
        string? outputDir = null) where T : class
    {
        token.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(chart))
            return Invalid<T>(nameof(HelmTemplateRequest.Chart));
        if (releaseName is not null && (string.IsNullOrWhiteSpace(releaseName) ||
            operation == nameof(IHelmClient.DiffAsync) && !RequestValidator.IsHistoryLabel(releaseName)))
            return Invalid<T>(nameof(HelmTemplateRequest.ReleaseName));
        if (!string.IsNullOrWhiteSpace(outputDir))
            return Invalid<T>(nameof(HelmTemplateRequest.OutputDir), "validation.unsupported");

        T value;
        try
        {
            value = await execute(this);
        }
        catch (TimeoutException) when (token.IsCancellationRequested)
        {
            throw new OperationCanceledException(token);
        }
        catch (Exception error) when (Classify(error) is { } diagnostic)
        {
            token.ThrowIfCancellationRequested();
            _diagnostics.Add(diagnostic);
            return new(false, null, _diagnostics, HelmClusterMutation.None);
        }

        token.ThrowIfCancellationRequested();
        var success = !_diagnostics.Any(d => d.Severity == HelmDiagnosticSeverity.Error);
        return new(success, success ? value : null, _diagnostics, HelmClusterMutation.None);
    }

    private HelmOperationResult<T> Invalid<T>(string field, string code = "validation.invalid_option") where T : class
        => new(false, null, [new(operation, code, HelmOperationPhase.Validate, field: field)], HelmClusterMutation.None);

    internal static bool IsRenderError(Exception error)
        => error is TemplateParseException or UnsupportedTemplateFeatureException or InvalidOperationException
            or FormatException or NotSupportedException or ArgumentException or YamlException;

    private HelmDiagnostic? Classify(Exception error)
    {
        const HelmOperationPhase load = HelmOperationPhase.Load;
        if (error is OperationCanceledException || _step == RenderStep.Options)
            return null;

        if (_step == RenderStep.Namespace && error is ArgumentException)
            return new(operation, "validation.invalid_option", HelmOperationPhase.Validate,
                field: nameof(HelmTemplateRequest.Namespace));
        if (_step == RenderStep.History && error is HelmReleaseStoreException or InvalidDataException or YamlException)
            return new(operation, "storage.read", load);
        if (_step is RenderStep.OpenReader or RenderStep.History)
        {
            if (error is KubeConfigException or YamlException)
                return new(operation, "kube.failed", load);
            if (error is HttpOperationException or KubernetesException or HttpRequestException)
            {
                var status = error switch
                {
                    HttpOperationException api => (int?)api.Response?.StatusCode,
                    KubernetesException kube => kube.Status?.Code,
                    HttpRequestException http => (int?)http.StatusCode,
                    _ => null
                };
                return new(operation, status == 403 ? "kube.forbidden" : "kube.failed", load,
                    httpStatus: status is >= 100 and <= 599 ? status : null);
            }
        }

        if (_step == RenderStep.Resolve &&
            error is OciRegistryException or RegistryCredentialStoreException or HttpRequestException)
            return new(operation, "registry.unavailable", load);
        if (_step is RenderStep.Load or RenderStep.Resolve &&
            error is InvalidOperationException or InvalidDataException or ChartArchiveLimitExceededException
                or YamlException or ArgumentException or FormatException)
            return new(operation, "chart.invalid", load);
        if (_step == RenderStep.Values && error is YamlException or JsonException or ArgumentException or FormatException)
            return new(operation, "validation.invalid_option", HelmOperationPhase.Validate);
        if (_step == RenderStep.Render && IsRenderError(error))
            return new(operation, "render.failed", HelmOperationPhase.Render);
        if (error is IOException or UnauthorizedAccessException)
            return new(operation, "operation.io", _step == RenderStep.Render ? HelmOperationPhase.Render : load);
        return null;
    }
}
