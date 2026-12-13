using HelmSharp.Action;

namespace HelmSharp.Tests;

public sealed class RequestValidatorTests
{
    [Fact]
    public void Upgrade_ChecksRequiredFieldsBeforeRangesThenConflictingFlags()
    {
        Assert.Throws<ArgumentNullException>("request", () => RequestValidator.ValidateUpgradeRequest(null!));
        var request = new HelmUpgradeInstallRequest
        {
            TimeoutSeconds = 0, MaxHistory = -1, ReuseValues = true, ResetValues = true,
            Wait = false, WaitForJobs = true, DryRun = true
        };
        void Validate() => RequestValidator.ValidateUpgradeRequest(request);

        ArgumentError(Validate, "ReleaseName is required.");
        request.ReleaseName = "demo";
        ArgumentError(Validate, "Chart is required.");
        request.Chart = "chart";
        RangeError(Validate, "TimeoutSeconds must be greater than zero.");
        request.TimeoutSeconds = null;
        RangeError(Validate, "MaxHistory cannot be negative.");
        request.MaxHistory = 0;
        ArgumentError(Validate, "ReuseValues and ResetValues cannot both be enabled.");
        request.ResetValues = false;
        ArgumentError(Validate, "WaitForJobs requires Wait or Atomic.");
        request.Atomic = true;
        Assert.Equal("ReuseValues is not supported for DryRun because it requires stored release values.",
            Assert.Throws<NotSupportedException>(Validate).Message);
        request.ReuseValues = false;
        Validate();
    }

    [Fact]
    public void Rollback_AcceptsZeroRevisionButWaitForJobsStillRequiresWait()
    {
        Assert.Throws<ArgumentNullException>("request", () => RequestValidator.ValidateRollbackRequest(null!));
        var request = new HelmRollbackRequest
        {
            Revision = -1, TimeoutSeconds = -1, MaxHistory = -1, Wait = false, WaitForJobs = true
        };
        void Validate() => RequestValidator.ValidateRollbackRequest(request);

        ArgumentError(Validate, "ReleaseName is required.");
        request.ReleaseName = "demo";
        RangeError(Validate, "Revision cannot be negative.");
        request.Revision = 0;
        RangeError(Validate, "TimeoutSeconds must be greater than zero.");
        request.TimeoutSeconds = 1;
        RangeError(Validate, "MaxHistory cannot be negative.");
        request.MaxHistory = 0;
        ArgumentError(Validate, "WaitForJobs requires Wait.");
        request.Wait = true;
        Validate();
    }

    [Fact]
    public async Task UnsupportedOptions_ReportOnlyNamesInOrderOnFirstMoveBeforeCancellation()
    {
        const string marker = "fixture-marker";
        var request = new HelmUpgradeInstallRequest
        {
            ReleaseName = "demo", Chart = "chart", ValuesContent = marker, KubeConfigContent = marker,
            Force = true, NameTemplate = " ", KeyFile = marker, Username = marker, Password = marker,
            RepoUrl = marker, PassCredentials = true, DependencyUpdate = true
        };
        const string expected = "The managed lifecycle API does not support: Force, KeyFile, Username, " +
                                "Password, RepoUrl, PassCredentials, DependencyUpdate.";
        Assert.Equal(expected, Assert.Throws<NotSupportedException>(
            () => RequestValidator.ValidateUpgradeRequest(request)).Message);

        var client = new HelmClient(new UnexpectedOptions());
        var stream = client.UpgradeInstallStreamAsync(request, new CancellationToken(true));
        await using var iterator = stream.GetAsyncEnumerator();
        var error = await Assert.ThrowsAsync<NotSupportedException>(() => iterator.MoveNextAsync().AsTask());
        Assert.Equal(expected, error.Message);
    }

    [Theory]
    [InlineData(" ", "release name is required")]
    [InlineData("demo", "unsupported Kubernetes deletion propagation value: 88")]
    public async Task Uninstall_ReturnsFailureBeforeTimeoutOrOptions(string name, string message)
    {
        var request = new HelmUninstallRequest
        {
            ReleaseName = name, DeletionPropagation = (HelmDeletionPropagation)88, TimeoutSeconds = 1
        };
        Assert.Equal(message, RequestValidator.GetUninstallError(request));
        var result = await new HelmClient(new UnexpectedOptions()).UninstallAsync(request, new CancellationToken(true));
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.StandardOutput);
        Assert.Equal(message, result.StandardError);
    }

    [Fact]
    public async Task InvalidPush_DoesNotEchoTheDestinationOrInspectTheChart()
    {
        const string destination = "oci://example.invalid/charts?fixture-marker";
        Assert.False(RequestValidator.IsValidPushDestination(destination));
        Assert.True(RequestValidator.IsValidPushDestination("oci://example.invalid/charts"));
        var result = await new HelmClient(new UnexpectedOptions()).PushAsync("missing", destination);
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.StandardOutput);
        Assert.Equal("Invalid OCI push destination.", result.StandardError);
    }

    private static void ArgumentError(System.Action validate, string message)
        => Assert.Equal(new ArgumentException(message, "request").Message,
            Assert.Throws<ArgumentException>("request", validate).Message);

    private static void RangeError(System.Action validate, string message)
        => Assert.Equal(new ArgumentOutOfRangeException("request", message).Message,
            Assert.Throws<ArgumentOutOfRangeException>("request", validate).Message);

    private sealed class UnexpectedOptions : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Unexpected options read.");
    }
}
