using System.Text.Json;
using HelmSharp.Action;

namespace HelmSharp.Tests;

public sealed class HelmOperationResultTests
{
    private const string Operation = nameof(IHelmClient.UpgradeInstallAsync);
    private const string Marker = "SYNTHETIC_PRIVATE_MARKER";
    private static readonly HelmDiagnostic Error = new(Operation, "storage.save", HelmOperationPhase.Save);

    [Fact]
    public void SuccessPreservesEmptyValueAndOrderedWarningsWithoutReadingCommandText()
    {
        var diagnostics = new List<HelmDiagnostic>
        {
            new(nameof(IHelmClient.DependencyListAsync), "dependency.none"),
            new(nameof(IHelmClient.DependencyListAsync), "operation.completed")
        };

        var result = new HelmOperationResult<string[]>(true, [], diagnostics, HelmClusterMutation.None);
        diagnostics.Clear();

        Assert.True(result.Succeeded);
        Assert.Empty(result.Value!);
        Assert.Equal([HelmDiagnosticSeverity.Warning, HelmDiagnosticSeverity.Info],
            result.Diagnostics.Select(d => d.Severity));
        Assert.Throws<NotSupportedException>(() => ((IList<HelmDiagnostic>)result.Diagnostics).Clear());
        var copy = RoundTrip(result);
        Assert.True(copy.Succeeded);
        Assert.Empty(copy.Value!);
        Assert.Equal("dependency.none", copy.Diagnostics[0].Code);
        Assert.Equal(HelmClusterMutation.None, copy.ClusterMutation);
    }

    [Theory]
    [InlineData(HelmClusterMutation.None, "release.pending")]
    [InlineData(HelmClusterMutation.Failed, "kube.forbidden")]
    [InlineData(HelmClusterMutation.Partial, "storage.save")]
    [InlineData(HelmClusterMutation.Unknown, "operation.timeout")]
    public void FailureHasNoSuccessValueAndKeepsMutationCertainty(HelmClusterMutation mutation, string code)
    {
        var result = new HelmOperationResult<string>(false, null, [new(Operation, code)], mutation);
        var copy = RoundTrip(result);
        Assert.False(copy.Succeeded);
        Assert.Null(copy.Value);
        Assert.Null(copy.Evidence);
        Assert.Equal(mutation, copy.ClusterMutation);
        Assert.Equal(code, Assert.Single(copy.Diagnostics).Code);
    }

    [Fact]
    public void ConfirmedEvidenceSurvivesUncertaintyAndRecoveryWithoutBecomingSuccess()
    {
        var steps = new List<HelmOperationStep>
        {
            new(HelmOperationPhase.Apply, HelmStepOutcome.Succeeded, itemIndex: 0),
            new(HelmOperationPhase.Save, HelmStepOutcome.Unknown),
            new(HelmOperationPhase.Recover, HelmStepOutcome.Succeeded)
        };
        var evidence = new HelmOperationEvidence(attemptedRevision: 4, recovery: HelmRecoveryState.Succeeded, steps: steps);
        steps.Clear();
        var result = new HelmOperationResult<string>(false, null, [Error], HelmClusterMutation.Unknown, evidence);

        var copy = RoundTrip(result);
        Assert.False(copy.Succeeded);
        Assert.Equal(HelmClusterMutation.Unknown, copy.ClusterMutation);
        Assert.Equal(4, copy.Evidence!.AttemptedRevision);
        Assert.Null(copy.Evidence.PersistedRevision);
        Assert.Equal(HelmRecoveryState.Succeeded, copy.Evidence.Recovery);
        Assert.Equal(0, copy.Evidence.Steps[0].ItemIndex);
        Assert.Equal([HelmStepOutcome.Succeeded, HelmStepOutcome.Unknown, HelmStepOutcome.Succeeded],
            copy.Evidence.Steps.Select(step => step.Outcome));
        Assert.Throws<NotSupportedException>(() => ((IList<HelmOperationStep>)copy.Evidence.Steps).Clear());
    }

    [Fact]
    public void FailedTestsCanHaveConfirmedClusterWrites()
    {
        var evidence = new HelmOperationEvidence(persistedRevision: 3, steps:
        [
            new(HelmOperationPhase.Test, HelmStepOutcome.Failed, 0),
            new(HelmOperationPhase.Test, HelmStepOutcome.TimedOut, 1),
            new(HelmOperationPhase.Test, HelmStepOutcome.NotRun, 2)
        ]);
        var result = new HelmOperationResult<string>(false, null,
            [new(nameof(IHelmClient.TestAsync), "test.failed")], HelmClusterMutation.Succeeded, evidence);
        Assert.False(result.Succeeded);
        Assert.Equal(3, RoundTrip(result).Evidence!.PersistedRevision);
    }

    [Fact]
    public void DiagnosticMessageAndSeverityAreDerivedEvenForUntrustedJson()
    {
        var supplied = JsonSerializer.Serialize(new
        {
            Operation, Code = "validation.invalid_option", Severity = "Info",
            Category = Marker, Message = Marker, Exception = Marker, Field = "WaitForJobs",
            Revision = 4, HttpStatus = 400, Phase = "Validate"
        });
        var diagnostic = JsonSerializer.Deserialize<HelmDiagnostic>(supplied)!;
        Assert.Equal(HelmDiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("Validation", diagnostic.Category);
        Assert.Equal("WaitForJobs", diagnostic.Field);
        Assert.Equal(4, diagnostic.Revision);
        Assert.Equal(400, diagnostic.HttpStatus);
        Assert.Equal(HelmOperationPhase.Validate, diagnostic.Phase);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(diagnostic));
    }

    [Fact]
    public void NestedEvidenceCannotCarryInputTextOrLogs()
    {
        var supplied = JsonSerializer.Serialize(new
        {
            Succeeded = false,
            ClusterMutation = "Partial",
            Diagnostics = new[] { new { Operation, Code = "storage.save", Message = Marker, Body = Marker } },
            Evidence = new
            {
                AttemptedRevision = 6, Values = Marker, Manifest = Marker,
                Steps = new[] { new { Phase = "Hook", Outcome = "Failed", Log = Marker } }
            }
        });
        var copy = JsonSerializer.Deserialize<HelmOperationResult<string>>(supplied)!;
        Assert.Equal(6, copy.Evidence!.AttemptedRevision);
        Assert.Equal(HelmOperationPhase.Hook, Assert.Single(copy.Evidence.Steps).Phase);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(copy));
    }

    [Theory]
    [InlineData("SYNTHETIC_PRIVATE_MARKER")]
    [InlineData("https://example.invalid/?placeholder=SYNTHETIC_PRIVATE_MARKER")]
    [InlineData("Chart\nSYNTHETIC_PRIVATE_MARKER")]
    public void UnknownIdentifiersAreRejectedWithoutEchoingTheirValues(string input)
    {
        var errors = new[]
        {
            Assert.Throws<ArgumentException>(() => new HelmDiagnostic(input, "storage.save")),
            Assert.Throws<ArgumentException>(() => new HelmDiagnostic(Operation, input)),
            Assert.Throws<ArgumentException>(() => new HelmDiagnostic(Operation, "storage.save", field: input))
        };
        Assert.All(errors, error => Assert.DoesNotContain(Marker, error.ToString()));
    }

    [Fact]
    public void DiagnosticsNeverAbsorbTheProtectedDomainPayload()
    {
        var result = new HelmOperationResult<string>(true, Marker, [new(Operation, "operation.completed")],
            HelmClusterMutation.Succeeded, new HelmOperationEvidence(1, 1));
        Assert.Equal(Marker, RoundTrip(result).Value);
        Assert.DoesNotContain(Marker, result.ToString()!);
        Assert.DoesNotContain(Marker, JsonSerializer.Serialize(new { result.Diagnostics, result.Evidence }));
    }

    [Fact]
    public void ConstructorRejectsInconsistentOutcomesAndNullEntries()
    {
        Assert.Throws<ArgumentException>(() => new HelmOperationResult<string>(true, null, [], HelmClusterMutation.None));
        Assert.Throws<ArgumentException>(() => new HelmOperationResult<string>(false, "value", [Error], HelmClusterMutation.Failed));
        Assert.Throws<ArgumentException>(() => new HelmOperationResult<string>(true, "value", [Error], HelmClusterMutation.None));
        Assert.Throws<ArgumentException>(() => new HelmOperationResult<string>(false, null, [], HelmClusterMutation.None));
        Assert.Throws<ArgumentException>(() => new HelmOperationResult<string>(true, "value", [], HelmClusterMutation.Unknown));
        Assert.Throws<ArgumentException>(() => new HelmOperationResult<string>(false, null, [Error], HelmClusterMutation.Failed,
            new HelmOperationEvidence(persistedRevision: 1)));
        Assert.Throws<ArgumentNullException>(() => new HelmOperationResult<string>(true, "value", null!, HelmClusterMutation.None));
        Assert.Throws<ArgumentException>(() => new HelmOperationResult<string>(true, "value", [null!], HelmClusterMutation.None));
        Assert.Throws<ArgumentException>(() => new HelmOperationEvidence(steps: [null!]));
    }

    [Fact]
    public void InvalidNumericContextAndUndefinedEnumMembersAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelmDiagnostic(Operation, "operation.io", revision: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelmDiagnostic(Operation, "operation.io", httpStatus: 600));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelmDiagnostic(Operation, "operation.io", (HelmOperationPhase)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelmOperationEvidence(attemptedRevision: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelmOperationEvidence(recovery: (HelmRecoveryState)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelmOperationStep(HelmOperationPhase.Test, HelmStepOutcome.Failed, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelmOperationStep(HelmOperationPhase.Test, (HelmStepOutcome)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HelmOperationResult<string>(false, null, [Error], (HelmClusterMutation)99));
    }

    [Fact]
    public void PublicContractIsReadOnlyAndDoesNotChangeTheCommandSurface()
    {
        var result = typeof(HelmOperationResult<string>);
        Assert.NotNull(result.GetConstructor([typeof(bool), typeof(string), typeof(IReadOnlyList<HelmDiagnostic>),
            typeof(HelmClusterMutation), typeof(HelmOperationEvidence)]));
        Assert.Equal(["ClusterMutation", "Diagnostics", "Evidence", "Succeeded", "Value"],
            result.GetProperties().Select(property => property.Name).Order(StringComparer.Ordinal));
        foreach (var type in new[] { result, typeof(HelmDiagnostic), typeof(HelmOperationEvidence), typeof(HelmOperationStep) })
        {
            Assert.True(type.IsSealed);
            Assert.All(type.GetProperties(), property => Assert.False(property.CanWrite));
        }

        foreach (var method in typeof(IHelmClient).GetMethods())
        {
            Assert.Equal(method.Name, new HelmDiagnostic(method.Name, "operation.completed").Operation);
            Assert.Equal(method.Name == nameof(IHelmClient.UpgradeInstallStreamAsync)
                ? typeof(IAsyncEnumerable<string>) : typeof(Task<CommandResult>), method.ReturnType);
        }
        var command = new CommandResult { ExitCode = 1, StandardOutput = "output", StandardError = "error" };
        Assert.False(command.Succeeded);
        command.ExitCode = 0;
        Assert.True(command.Succeeded);
        Assert.Equal("output", command.StandardOutput);
        Assert.Equal("error", command.StandardError);
    }

    [Fact]
    public async Task CallerCancellationStillThrowsRatherThanProducingADiagnostic()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        IHelmClient client = new HelmClient(new CancelledOptions());
        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.TemplateAsync(new HelmTemplateRequest { Chart = "preview", ReleaseName = "sample" }, cancellation.Token));
        Assert.Equal(cancellation.Token, exception.CancellationToken);
    }

    private sealed class CancelledOptions : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromCanceled<HelmExecutionOptions>(cancellationToken);
    }

    private static HelmOperationResult<T> RoundTrip<T>(HelmOperationResult<T> result) where T : class
        => JsonSerializer.Deserialize<HelmOperationResult<T>>(JsonSerializer.Serialize(result))!;
}
