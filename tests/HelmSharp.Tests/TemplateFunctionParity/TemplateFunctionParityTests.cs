using System.Text.Json.Nodes;
using HelmSharp.Chart;
using HelmSharp.Engine;
using Xunit.Abstractions;

namespace HelmSharp.Tests;

/// <summary>One test per named call, using the same isolated chart for both renderers.</summary>
public sealed class TemplateFunctionParityTests(ITestOutputHelper output)
{
    private const string DeclaredOracle = "v4.2.2";
    private const string Release = "function-test";
    private const string Namespace = "default";
    private const string ResultPrefix = "  observed: ";
    private static readonly Lazy<Task<HelmCliResult>> Version =
        new(() => HelmCliRunner.GetVersionShortAsync(CancellationToken.None));

    // Keep test identities serializable and never put generated values into a test name.
    public static IEnumerable<object[]> NamedCases => Cases(differences: false);
    public static IEnumerable<object[]> KnownDifferences => Cases(differences: true);

    private static IEnumerable<object[]> Cases(bool differences) =>
        FunctionParityManifest.Cases.Where(c => (c.Difference is not null) == differences)
            .Select(c => new object[] { c.Function, c.Scenario });

    [HelmCliTheory]
    [MemberData(nameof(NamedCases))]
    public Task Render_MatchesHelm(string function, string scenario) => CompareAsync(function, scenario);

    [HelmCliTheory]
    [MemberData(nameof(KnownDifferences))]
    public Task Render_CharacterizesKnownDifference(string function, string scenario) => CompareAsync(function, scenario);

    private async Task CompareAsync(string function, string scenario)
    {
        var test = FunctionParityManifest.Cases.Single(c => c.Function == function && c.Scenario == scenario);
        var version = await Version.Value;
        Assert.Equal(0, version.ExitCode);
        Assert.StartsWith("v", version.Stdout.Trim(), StringComparison.Ordinal);
        output.WriteLine("Helm CLI: {0}; CI oracle: {1}", version.Stdout.Trim(), DeclaredOracle);

        var directory = Directory.CreateTempSubdirectory("helmsharp-function-");
        try
        {
            var path = directory.CreateSubdirectory("chart").FullName;
            Directory.CreateDirectory(Path.Combine(path, "templates"));
            if (test.Helpers is not null)
                await File.WriteAllTextAsync(Path.Combine(path, "templates", "_helpers.tpl"), test.Helpers);
            await File.WriteAllTextAsync(Path.Combine(path, "Chart.yaml"),
                "apiVersion: v2\nname: function-probe\nversion: 1.0.0\n");
            // Encode the value before YAML parsing so string whitespace and embedded
            // newlines survive intact. Do not compare Helm's document/source headers.
            var setup = test.Setup is null ? "" : "{{ " + test.Setup + " }}";
            if (test.Observe is not null)
                setup += "{{ $result := " + test.Invocation + " }}";
            await File.WriteAllTextAsync(Path.Combine(path, "templates", "probe.yaml"),
                "apiVersion: v1\nkind: ConfigMap\nmetadata:\n  name: probe\ndata:\n" +
                ResultPrefix + setup + "{{ " + (test.Observe ?? test.Invocation) + " | toJson }}\n");

            // Even on a workstation with a live context, these are client-only probes.
            var kubeConfig = Path.Combine(directory.FullName, "empty-kubeconfig");
            await File.WriteAllTextAsync(kubeConfig, "apiVersion: v1\nkind: Config\nclusters: []\ncontexts: []\nusers: []\n");
            var oracle = await HelmCliRunner.TemplateAsync(path, Release, Namespace, null, CancellationToken.None, kubeConfig);
            var chart = await HelmChartLoader.LoadAsync(path, CancellationToken.None);
            var renderer = new HelmTemplateRenderer(chart, Release, Namespace, new Dictionary<string, object?>(),
                HelmCliRunner.TemplateKubeVersion, apiVersions: [], isUpgrade: false);

            if (test.Error is { } error)
            {
                Assert.NotEqual(0, oracle.ExitCode);
                Assert.Contains(error.Helm, oracle.Stderr, StringComparison.Ordinal);
                var failure = Record.Exception(() => renderer.Render());
                Assert.NotNull(failure);
                Assert.IsType(error.ManagedType ?? typeof(InvalidOperationException), failure);
                Assert.Contains(error.Managed ?? error.Helm, failure.Message, StringComparison.Ordinal);
                return;
            }

            if (test.Difference is { HelmError: { } diagnostic } rejection)
            {
                Assert.NotEqual(0, oracle.ExitCode);
                Assert.Contains(diagnostic, oracle.Stderr, StringComparison.Ordinal);
                Assert.NotNull(rejection.ManagedJson);
                Assert.True(JsonNode.DeepEquals(JsonNode.Parse(rejection.ManagedJson), ReadResult(renderer.Render())),
                    "Managed output no longer matches the recorded result for a rejected Helm call.");
                return;
            }

            Assert.Equal(0, oracle.ExitCode);
            var expected = ReadResult(oracle.Stdout);
            if (test.Difference is { ManagedError: { } exception } managedFailure)
            {
                Assert.NotNull(managedFailure.HelmJson);
                Assert.True(JsonNode.DeepEquals(JsonNode.Parse(managedFailure.HelmJson), expected),
                    "Helm no longer matches the recorded result for a rejected managed call.");
                Assert.IsType(exception, Record.Exception(() => renderer.Render()));
                return;
            }

            var actual = ReadResult(renderer.Render());
            if (test.Difference is { } difference)
            {
                Assert.False(JsonNode.DeepEquals(expected, actual), "Results now agree; promote this to a parity case.");
                Assert.NotNull(difference.HelmJson);
                Assert.True(JsonNode.DeepEquals(JsonNode.Parse(difference.HelmJson), expected),
                    "Helm no longer matches the recorded result.");
                Assert.NotNull(difference.ManagedJson);
                Assert.True(JsonNode.DeepEquals(JsonNode.Parse(difference.ManagedJson), actual),
                    "Managed output no longer matches the recorded result.");
            }
            else if (test.ValidShape is { } valid)
            {
                Assert.True(valid(expected), "Helm CLI result did not match the required shape.");
                Assert.True(valid(actual), "Managed result did not match the required shape.");
            }
            else
            {
                Assert.True(JsonNode.DeepEquals(expected, actual), "Managed result differs from the Helm CLI result.");
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static JsonNode? ReadResult(string manifest)
    {
        var results = HelmCliRunner.NormalizeLineEndings(manifest).Split('\n')
            .Where(line => line.StartsWith(ResultPrefix, StringComparison.Ordinal)).ToArray();
        Assert.True(results.Length == 1, "Expected one observed value in the probe manifest.");
        return JsonNode.Parse(results[0][ResultPrefix.Length..]);
    }
}
