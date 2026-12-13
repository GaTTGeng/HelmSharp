using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit.Abstractions;

namespace HelmSharp.Tests;

/// <summary>These checks run even when the optional Helm CLI tests are skipped.</summary>
public sealed class TemplateFunctionParityInventoryTests(ITestOutputHelper output)
{
    [Fact]
    public void NamedCases_HaveUniqueIdentitiesAndExplicitExpectations()
    {
        var families = FunctionParityManifest.Families;
        Assert.Equal(new[] { 358, 359, 360, 361, 362 }, families.Select(f => f.Issue).Order());
        Assert.All(families.SelectMany(f => f.OwnedNames).GroupBy(name => name), g => Assert.Single(g));
        Assert.All(FunctionParityManifest.Cases.GroupBy(c => (c.Function, c.Scenario)), g => Assert.Single(g));
        Assert.NotEmpty(FunctionParityManifest.Cases);
        foreach (var test in FunctionParityManifest.Cases)
        {
            Assert.False(string.IsNullOrWhiteSpace(test.Scenario));
            if (test.Difference is { } difference)
            {
                Assert.Null(test.Error);
                Assert.Null(test.ValidShape);
                if (difference.ManagedError is { } exception)
                {
                    Assert.Null(difference.ManagedJson);
                    Assert.True(typeof(Exception).IsAssignableFrom(exception));
                    Assert.Null(difference.HelmError);
                    Assert.NotNull(difference.HelmJson);
                    _ = JsonNode.Parse(difference.HelmJson);
                    continue;
                }
                Assert.NotNull(difference.ManagedJson);
                var managed = JsonNode.Parse(difference.ManagedJson);
                if (difference.HelmError is { } diagnostic)
                {
                    Assert.Null(difference.HelmJson);
                    Assert.False(string.IsNullOrWhiteSpace(diagnostic));
                }
                else
                {
                    Assert.NotNull(difference.HelmJson);
                    Assert.False(JsonNode.DeepEquals(JsonNode.Parse(difference.HelmJson), managed),
                        $"Expected distinct results for {test.Function}/{test.Scenario}.");
                }
            }
            if (test.Error is { } error)
            {
                Assert.Null(test.ValidShape);
                Assert.False(string.IsNullOrWhiteSpace(error.Helm));
                Assert.False(string.IsNullOrWhiteSpace(error.Managed ?? error.Helm));
            }
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("zh")]
    public void EverySupportedFunction_HasOneOwner(string language)
    {
        var (supported, extensions) = ReadMatrix(language);
        var families = FunctionParityManifest.Families;
        var assigned = families.SelectMany(f => f.OwnedNames).ToArray();
        var missing = supported.Except(assigned).ToArray();
        Assert.True(missing.Length == 0, $"Missing named parity assignments: {string.Join(", ", missing)}");
        Assert.Equal(supported.Order(StringComparer.Ordinal), assigned.Order(StringComparer.Ordinal));
        Assert.Equal(FunctionParityManifest.RendererOnly, extensions);
        foreach (var family in families)
        {
            output.WriteLine("#{0}: {1} owned; {2} parity cases; {3} known differences; pending named cases: {4}",
                family.Issue, family.OwnedNames.Count(), family.Cases.Count(c => c.Difference is null),
                family.Cases.Count(c => c.Difference is not null), string.Join(", ", family.Pending));
        }
    }

    private static (List<string> Supported, List<string> Extensions) ReadMatrix(string language)
    {
        using var stream = typeof(TemplateFunctionParityInventoryTests).Assembly
            .GetManifestResourceStream($"TemplateFunctionMatrix.{language}.md");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream);
        var lines = reader.ReadToEnd().ReplaceLineEndings("\n").Split('\n');
        var supported = new List<string>();
        var extensions = new List<string>();
        var allNames = new HashSet<string>(StringComparer.Ordinal);
        var rendererOnly = false;

        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith("## ", StringComparison.Ordinal))
                rendererOnly = lines[i].StartsWith("## HelmSharp ", StringComparison.Ordinal);

            var heading = Regex.Match(lines[i], @"^### (.+?) ?[(（](\d+)[)）]$");
            if (!heading.Success) continue;

            // Only the leading comma-separated code spans form the inventory. The
            // explanatory prose after a list may mention more functions.
            var row = lines.Skip(i + 1).First(line => !string.IsNullOrWhiteSpace(line));
            var names = Regex.Matches(row, @"\G(?:, )?`([A-Za-z0-9_]+)`")
                .Select(match => match.Groups[1].Value).ToArray();
            Assert.Equal(int.Parse(heading.Groups[2].Value, CultureInfo.InvariantCulture), names.Length);
            Assert.All(names, name => Assert.True(allNames.Add(name), $"Duplicate matrix name: {name}"));
            if (heading.Groups[1].Value is "Supported" or "已支持")
                (rendererOnly ? extensions : supported).AddRange(names);
        }

        var summary = lines.Single(line => line.StartsWith("| Supported |", StringComparison.Ordinal) ||
            line.StartsWith("| 已支持 |", StringComparison.Ordinal));
        Assert.Equal(int.Parse(summary.Split('|')[2], CultureInfo.InvariantCulture), supported.Count + extensions.Count);
        return (supported, extensions);
    }
}
