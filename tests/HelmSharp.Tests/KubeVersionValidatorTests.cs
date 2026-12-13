using HelmSharp.Action;
using HelmSharp.Chart;

namespace HelmSharp.Tests;

/// <summary>
/// Kubernetes version constraint validation: compatibility checks, detailed results,
/// error messages, and <c>v</c>-prefixed cluster versions.
/// </summary>
public class KubeVersionValidatorTests
{
    // Helm v4.2.2 pkg/chart/v2/util/compatible_test.go: IsCompatibleRange
    // compares the supplied versions directly, before any caller normalization.
    [Theory]
    [InlineData("v2.0.0-alpha.4", "v2.0.0-alpha.4", true)]
    [InlineData("v2.0.0-alpha.3", "v2.0.0-alpha.4", false)]
    [InlineData("v2.0.0", "v2.0.0-alpha.4", false)]
    [InlineData("v2.0.0-alpha.4", "v2.0.0", false)]
    [InlineData("~v2.0.0", "v2.0.1", true)]
    [InlineData("v2", "v2.0.0", true)]
    [InlineData(">2.0.0", "v2.1.1", true)]
    [InlineData("v2.1.*", "v2.1.1", true)]
    [InlineData("v2", "v2.1.1", true)]
    [InlineData("v2", "v3.0.0", false)]
    [InlineData("v2.1.*", "v2.2.0", false)]
    [InlineData("<=1.30", "v1.30.6", true)]
    [InlineData(">1.30", "v1.30.6", false)]
    [InlineData(">=1.21.0 <1.30.0", "v1.30.0", false)]
    [InlineData(">= 1.21, < 1.30", "v1.29.2", true)]
    [InlineData(">= 1.21, < 1.30", "v1.30.0", false)]
    [InlineData("1.27.x || >=1.29.0", "v1.28.0", false)]
    [InlineData("1.27.x || >=1.29.0", "v1.30.0", true)]
    [InlineData(">=1.22.0", "v1.23.0-beta.1", false)]
    [InlineData(">=1.22.0-0 <1.30.0", "v1.30.0-rc.1", true)]
    [InlineData(">=1.22.0-0 <1.30.0-0", "v1.30.0-rc.1", false)]
    [InlineData(">=1.22.0-0 <1.23.0 || >=1.29.0", "v1.30.0-rc.1", false)]
    [InlineData(">=1.29.0-rc.10", "v1.29.0-rc.2", false)]
    [InlineData("1.29.0+chart", "v1.29.0+build.1", true)]
    public void DirectChecks_CompareSemanticVersions(string constraint, string cluster, bool expected)
    {
        Assert.Equal(expected, KubeVersionValidator.IsCompatible(constraint, cluster));
        var (compatible, message) = KubeVersionValidator.Validate(constraint, cluster);
        Assert.Equal(expected, compatible);
        Assert.Contains(constraint, message);
        Assert.Contains(cluster, message);
    }

    [Theory]
    [InlineData("cert-manager", "v1.22.0-beta.1", "v1.21.9")]
    [InlineData("ingress-nginx", "v1.21.0-rc.1", "v1.20.9")]
    [InlineData("podinfo", "v1.23.0+build.1", "v1.22.9")]
    public async Task RealCharts_RespectMinimumVersion(string chartName, string accepted, string rejected)
    {
        var chart = await HelmChartLoader.LoadAsync(
            TestFixtures.ChartPath($"real/{chartName}"), CancellationToken.None);
        Assert.NotNull(chart.KubeVersion);
        Assert.True(KubeVersionValidator.IsCompatible(chart.KubeVersion, accepted));
        Assert.False(KubeVersionValidator.IsCompatible(chart.KubeVersion, rejected));
    }

    [Theory]
    [InlineData(">=invalid", "v1.29.0", "constraint")]
    [InlineData("not-a-version", "v1.29.0", "constraint")]
    [InlineData(">=1.30.0", "v1.29.0suffix", "cluster version")]
    [InlineData(">=1.30.0", "v1.999999999999.0", "cluster version")]
    public void UnparseableInputs_SkipCheckAndExplainWhy(string constraint, string cluster, string reason)
    {
        Assert.True(KubeVersionValidator.IsCompatible(constraint, cluster));
        var (compatible, message) = KubeVersionValidator.Validate(constraint, cluster);
        Assert.True(compatible);
        Assert.Contains("Could not parse", message);
        Assert.Contains(reason, message);
    }

    // Helm v4.2.2 uses the normalized core for the chart check, not the full
    // version that remains visible to templates and in rejection diagnostics.
    [Theory]
    [InlineData(">=1.29.0", "v1.29.0-gke.123", true)]
    [InlineData("1.29.0-rc.2", "v1.29.0-rc.2", false)]
    [InlineData(">=1.22.0-0 <1.30.0", "v1.30.0-rc.1", false)]
    [InlineData(">= 1.22.0-0, < 1.30.0", "v1.29.4+build.1", true)]
    [InlineData(">= 1.22.0-0, < 1.30.0", "v1.30.0", false)]
    public async Task UpgradeInstallDryRun_ChecksChartBeforeRendering(
        string constraint, string cluster, bool compatible)
    {
        var chart = Directory.CreateTempSubdirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(chart.FullName, "Chart.yaml"), $"""
                apiVersion: v2
                name: kube-version
                version: 0.1.0
                kubeVersion: "{constraint}"
                """);
            var templates = chart.CreateSubdirectory("templates");
            await File.WriteAllTextAsync(Path.Combine(templates.FullName, "configmap.yaml"), """
                apiVersion: v1
                kind: ConfigMap
                metadata:
                  name: probe
                data:
                  version: {{ .Capabilities.KubeVersion.Version | quote }}
                """);

            // Always exercise the SDK, even without the CLI. Older Helm versions
            // do not necessarily normalize distribution suffixes the same way.
            if (HelmCliRunner.IsAvailable())
            {
                var cli = await HelmCliRunner.GetVersionShortAsync(CancellationToken.None);
                Assert.True(cli.ExitCode == 0, cli.Stderr);
                if (cli.Stdout.Trim().Split('+')[0] == "v4.2.2")
                {
                    var helm = await HelmCliRunner.TemplateCapabilitiesAsync(
                        chart.FullName, cluster, [], CancellationToken.None);
                    Assert.Equal(compatible, helm.ExitCode == 0);
                    if (!compatible)
                        Assert.Contains("chart requires kubeVersion:", helm.Stderr);
                }
            }

            var client = new HelmClient(new OptionsProvider(cluster));
            var request = new HelmUpgradeInstallRequest
            {
                ReleaseName = "probe",
                Chart = chart.FullName,
                DryRun = true
            };
            if (compatible)
            {
                var result = await client.UpgradeInstallAsync(request);
                Assert.Equal(0, result.ExitCode);
                Assert.Contains($"version: \"{cluster}\"", result.StandardOutput);
            }
            else
            {
                var error = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => client.UpgradeInstallAsync(request));
                Assert.Contains("incompatible", error.Message);
                Assert.Contains(constraint, error.Message);
                Assert.Contains(cluster, error.Message);
            }
        }
        finally
        {
            chart.Delete(recursive: true);
        }
    }

    private sealed class OptionsProvider(string version) : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(new HelmExecutionOptions { KubeVersion = version });
    }

    [Theory]
    [InlineData(">=1.20", "v1.25.0", true)]
    [InlineData(">=1.20", "v1.20.0", true)]
    [InlineData(">=1.20", "v1.19.0", false)]
    [InlineData(">=1.20.0", "v1.20.0", true)]
    [InlineData(">1.20", "v1.21.0", true)]
    [InlineData(">1.20", "v1.20.0", false)]
    [InlineData("<1.30", "v1.25.0", true)]
    [InlineData("<1.30", "v1.30.0", false)]
    [InlineData("<=1.30", "v1.30.0", true)]
    [InlineData("<=1.30", "v1.31.0", false)]
    [InlineData("~1.25", "v1.25.5", true)]
    [InlineData("~1.25", "v1.26.0", false)]
    [InlineData("^1.20", "v1.29.0", true)]
    [InlineData("^1.20", "v2.0.0", false)]
    [InlineData("1.25.x", "v1.25.3", true)]
    [InlineData("1.25.x", "v1.26.0", false)]
    [InlineData("1.25.*", "v1.25.0", true)]
    [InlineData("1.25", "v1.25.3", true)]
    [InlineData("1.25", "v1.26.0", false)]
    [InlineData("", "v1.25.0", true)]
    public void IsCompatible_ReturnsCorrectResult(string constraint, string clusterVersion, bool expected)
    {
        var result = KubeVersionValidator.IsCompatible(constraint, clusterVersion);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(">=1.20", "v1.25.0", true)]
    [InlineData(">=1.20", "v1.19.0", false)]
    public void Validate_ReturnsDetailedResult(string constraint, string clusterVersion, bool expected)
    {
        var (compatible, message) = KubeVersionValidator.Validate(constraint, clusterVersion);
        Assert.Equal(expected, compatible);
        Assert.NotNull(message);
        Assert.NotEmpty(message);
    }

    [Fact]
    public void Validate_IncompatibleResult_HasUsefulMessage()
    {
        var (compatible, message) = KubeVersionValidator.Validate(">=1.25", "v1.20.0");
        Assert.False(compatible);
        Assert.Contains("1.25", message);
        Assert.Contains("1.20", message);
    }

    [Fact]
    public void Validate_NullClusterVersion_ReturnsCompatible()
    {
        var (compatible, _) = KubeVersionValidator.Validate(">=1.20", "");
        Assert.True(compatible);
    }

    [Fact]
    public void Validate_NullConstraint_ReturnsCompatible()
    {
        var (compatible, _) = KubeVersionValidator.Validate("", "v1.25.0");
        Assert.True(compatible);
    }

    [Fact]
    public void IsCompatible_WithVPrefix()
    {
        Assert.True(KubeVersionValidator.IsCompatible(">=1.20", "v1.25.0"));
        Assert.True(KubeVersionValidator.IsCompatible(">=1.20", "V1.25.0"));
    }

    [Fact]
    public void IsCompatible_ComplexRange()
    {
        Assert.True(KubeVersionValidator.IsCompatible(">=1.20", "v1.25.0"));
        Assert.False(KubeVersionValidator.IsCompatible(">=1.20", "v1.19.0"));
        Assert.True(KubeVersionValidator.IsCompatible("<1.30", "v1.25.0"));
        Assert.False(KubeVersionValidator.IsCompatible("<1.30", "v1.30.0"));
    }

    [Fact]
    public void Validate_CompatibleResult_HasPositiveMessage()
    {
        var (compatible, message) = KubeVersionValidator.Validate(">=1.20", "v1.25.0");
        Assert.True(compatible);
        Assert.Contains("compatible", message);
    }
}
