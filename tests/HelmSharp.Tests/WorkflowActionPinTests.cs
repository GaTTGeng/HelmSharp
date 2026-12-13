using System.Text.RegularExpressions;
using YamlDotNet.RepresentationModel;

namespace HelmSharp.Tests;

public sealed class WorkflowActionPinTests
{
    private const string Commit = "0123456789abcdef0123456789abcdef01234567";
    private const string Digest = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Fact]
    public void AllWorkflowsUseImmutableReferences()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "HelmSharp.sln")))
            root = root.Parent;
        Assert.NotNull(root);

        var directory = Path.Combine(root.FullName, ".github", "workflows");
        var files = Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Where(path => Path.GetExtension(path).ToLowerInvariant() is ".yml" or ".yaml")
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.NotEmpty(files);

        var errors = files.SelectMany(path => Audit(File.ReadAllText(path), Path.GetRelativePath(root.FullName, path))).ToList();
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    [Theory]
    [InlineData("owner/action@v7")]
    [InlineData("owner/action@v7.0.1")]
    [InlineData("owner/action@main")]
    [InlineData("owner/action@0123456")]
    [InlineData("owner/action@" + Commit + "0")]
    [InlineData("owner/action@0123456789abcdef0123456789abcdef0123456z")]
    [InlineData("owner/action/subpath")]
    [InlineData("docker://alpine:latest")]
    [InlineData("docker://ghcr.io/example/tool@sha256:" + Commit)]
    public void MutableOrIncompleteStepReferenceFails(string reference)
    {
        var errors = Audit($"jobs:\n  build:\n    steps:\n      - uses: '{reference}' # pinned", "ci.yaml");
        Assert.StartsWith("ci.yaml:4:", Assert.Single(errors));
    }

    [Fact]
    public void ChecksReusableWorkflowsAndAliasedStepsButNotInputsOrShellText()
    {
        const string yaml = """
            jobs:
              reusable:
                uses: owner/repo/.github/workflows/build.yml@main
              build:
                steps:
                  - run: |
                      echo "uses: owner/example@v1"
                  - &tool { uses: 'owner/tool@v2', with: { uses: example } }
                  - *tool
            """;
        var errors = Audit(yaml, "build.yml");
        Assert.Equal(3, errors.Count);
        Assert.Contains(errors, e => e.StartsWith("build.yml:3:", StringComparison.Ordinal));
    }

    [Fact]
    public void FullPinsLocalPathsAndContainerDigestsPass()
    {
        const string yaml = $$"""
            jobs:
              local:
                uses: ./.github/workflows/local.yml
              remote:
                uses: "owner/repo/.github/workflows/build.yaml@{{Commit}}"
              build:
                steps:
                  - uses: ./actions/example
                  - uses: owner/repo@{{Commit}} # v1.0.0
                  - uses: owner/repo/subpath@{{Commit}}
                  - uses: docker://ghcr.io/owner/image@sha256:{{Digest}}
            """;
        Assert.Empty(Audit(yaml, "fixture.yml"));
    }

    private static List<string> Audit(string yaml, string path)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        var root = Assert.IsType<YamlMappingNode>(Assert.Single(stream.Documents).RootNode);
        var jobs = Assert.IsType<YamlMappingNode>(Assert.Single(Fields(root, "jobs")));
        var errors = new List<string>();
        foreach (var job in jobs.Children.Values)
        {
            var definition = Assert.IsType<YamlMappingNode>(job);
            Check(definition, isStep: false);
            foreach (var steps in Fields(definition, "steps"))
                foreach (var step in Assert.IsType<YamlSequenceNode>(steps).Children)
                    Check(Assert.IsType<YamlMappingNode>(step), isStep: true);
        }
        return errors;

        void Check(YamlMappingNode entry, bool isStep)
        {
            // Only inspect action dispatch fields, never run blocks, inputs or comments.
            foreach (var node in Fields(entry, "uses"))
            {
                var value = (node as YamlScalarNode)?.Value ?? "";
                if (value.StartsWith("./", StringComparison.Ordinal) && !value.Contains('@'))
                    continue; // Local actions and workflows come from the checkout.

                if (value.StartsWith("docker://", StringComparison.Ordinal))
                {
                    if (!isStep || !Regex.IsMatch(value, @"\Adocker://[^@\s]+@sha256:[0-9a-f]{64}\z"))
                        errors.Add($"{path}:{node.Start.Line}: pin the container by its full sha256 digest.");
                }
                else if (!Regex.IsMatch(value, @"\A[^/@\s]+/[^/@\s]+(?:/[^/@\s]+)*@[0-9a-fA-F]{40}\z"))
                {
                    errors.Add($"{path}:{node.Start.Line}: pin the action or reusable workflow to a full commit SHA.");
                }
            }
        }
    }

    private static IEnumerable<YamlNode> Fields(YamlMappingNode mapping, string name) =>
        mapping.Children
            .Where(pair => pair.Key is YamlScalarNode key && name.Equals(key.Value, StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair.Value);
}
