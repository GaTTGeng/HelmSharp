using System.Collections.Immutable;
using HelmSharp.Chart;

namespace HelmSharp.Action;

/// <summary>The post-rendered YAML, without progress or a file export confirmation.</summary>
public sealed class HelmRender(string manifest)
{
    /// <summary>Rendered YAML. Treat the content as sensitive.</summary>
    public string Manifest { get; } = manifest;
}

/// <summary>A single render with the NOTES template evaluated separately.</summary>
public sealed class HelmRenderWithNotes(string manifest, string? notes)
{
    /// <summary>The post-rendered YAML before any NOTES separator.</summary>
    public string Manifest { get; } = manifest;
    /// <summary>Rendered NOTES text, or null when absent or empty.</summary>
    public string? Notes { get; } = notes;
}

/// <summary>The two inputs of a manifest comparison, not a unified diff.</summary>
public sealed class HelmManifestComparison(string? currentManifest, string proposedManifest)
{
    /// <summary>The latest deployed revision's manifest, or null if no revision is deployed.</summary>
    public string? CurrentManifest { get; } = currentManifest;
    /// <summary>Rendered YAML using the revision after the highest stored revision.</summary>
    public string ProposedManifest { get; } = proposedManifest;
}

/// <summary>Summary of a successful lint pass. Findings are on the operation result.</summary>
public sealed class HelmLintReport(string name, string version, int templateCount, int warningCount)
{
    /// <summary>Chart name.</summary>
    public string Name { get; } = name;
    /// <summary>Chart version.</summary>
    public string Version { get; } = version;
    /// <summary>Number of template files checked.</summary>
    public int TemplateCount { get; } = templateCount;
    /// <summary>Name, version, template presence and render checks plus one syntax check per template.</summary>
    public int CheckCount => 4 + TemplateCount;
    /// <summary>Number of non-fatal findings.</summary>
    public int WarningCount { get; } = warningCount;
}

/// <summary>Chart YAML rendered under the show identity, not a stored release.</summary>
public sealed class HelmChartManifest(string manifest)
{
    /// <summary>Rendered manifest YAML.</summary>
    public string Manifest { get; } = manifest;
}

/// <summary>Unmodified chart defaults, without release values or overrides.</summary>
public sealed class HelmChartDefaults(string valuesYaml)
{
    /// <summary>Original values.yaml content, empty when absent.</summary>
    public string ValuesYaml { get; } = valuesYaml;
}

/// <summary>Chart documentation without a command placeholder.</summary>
public sealed class HelmChartReadme(string? content)
{
    /// <summary>Original text, or null when no README is available.</summary>
    public string? Content { get; } = content;
}

/// <summary>Custom resource definitions in chart loader order.</summary>
public sealed class HelmChartCrds(ImmutableArray<string> documents)
{
    /// <summary>Individual serialized YAML documents, empty when there are no CRDs.</summary>
    public ImmutableArray<string> Documents { get; } = documents;
}

/// <summary>A chart maintainer as declared in Chart.yaml.</summary>
public sealed class HelmChartMaintainer(string? name, string? email, string? url)
{
    /// <summary>Maintainer name.</summary>
    public string? Name { get; } = name;
    /// <summary>Optional contact address.</summary>
    public string? Email { get; } = email;
    /// <summary>Optional profile URL.</summary>
    public string? Url { get; } = url;
}

/// <summary>Declared dependency metadata, not a resolved or downloaded dependency.</summary>
public sealed class HelmChartDependencyInfo
{
    internal HelmChartDependencyInfo(HelmChartDependency dependency)
    {
        Name = dependency.Name;
        Version = dependency.Version;
        Repository = dependency.Repository;
        Condition = dependency.Condition;
        Enabled = dependency.Enabled;
        Alias = dependency.Alias;
    }

    /// <summary>Dependency name.</summary>
    public string Name { get; }
    /// <summary>Declared version constraint.</summary>
    public string? Version { get; }
    /// <summary>Declared repository reference. Authorize this field before exposing it.</summary>
    public string? Repository { get; }
    /// <summary>Values path controlling enablement.</summary>
    public string? Condition { get; }
    /// <summary>Declared enablement, before evaluating values.</summary>
    public bool Enabled { get; }
    /// <summary>Optional alternate name.</summary>
    public string? Alias { get; }
}

/// <summary>Immutable metadata from the loaded chart. This is domain content, not safe diagnostic text.</summary>
public sealed class HelmChartMetadata
{
    internal HelmChartMetadata(HelmChart chart)
    {
        ApiVersion = chart.ApiVersion;
        Name = chart.Name;
        Version = chart.Version;
        AppVersion = chart.AppVersion;
        Description = chart.Description;
        Type = chart.Type ?? "application";
        Deprecated = chart.Deprecated;
        Home = chart.Home;
        Icon = chart.Icon;
        KubeVersion = chart.KubeVersion;
        Sources = [.. (chart.Sources ?? []).OfType<string>()];
        Keywords = [.. (chart.Keywords ?? []).OfType<string>()];
        Maintainers = [.. (chart.Maintainers ?? []).OfType<IDictionary<string, object?>>().Select(entry =>
            new HelmChartMaintainer(HelmYaml.GetString(entry, "name"), HelmYaml.GetString(entry, "email"),
                HelmYaml.GetString(entry, "url")))];
        Dependencies = [.. chart.Dependencies.Select(dependency => new HelmChartDependencyInfo(dependency))];
        TemplatePaths = [.. chart.Templates.Keys.Order(StringComparer.Ordinal)];
    }

    /// <summary>Chart metadata API version.</summary>
    public string ApiVersion { get; }
    /// <summary>Chart name.</summary>
    public string Name { get; }
    /// <summary>Chart version.</summary>
    public string Version { get; }
    /// <summary>Informational application version.</summary>
    public string? AppVersion { get; }
    /// <summary>Chart description.</summary>
    public string? Description { get; }
    /// <summary>Chart type, defaulting to application.</summary>
    public string Type { get; }
    /// <summary>Whether the chart declares itself deprecated.</summary>
    public bool Deprecated { get; }
    /// <summary>Optional home page.</summary>
    public string? Home { get; }
    /// <summary>Optional icon reference.</summary>
    public string? Icon { get; }
    /// <summary>Declared Kubernetes version constraint.</summary>
    public string? KubeVersion { get; }
    /// <summary>Declared source strings in order.</summary>
    public ImmutableArray<string> Sources { get; }
    /// <summary>Declared keyword strings in order.</summary>
    public ImmutableArray<string> Keywords { get; }
    /// <summary>Maintainer entries in declaration order.</summary>
    public ImmutableArray<HelmChartMaintainer> Maintainers { get; }
    /// <summary>Declared dependencies in order.</summary>
    public ImmutableArray<HelmChartDependencyInfo> Dependencies { get; }
    /// <summary>Chart-relative template paths in ordinal order.</summary>
    public ImmutableArray<string> TemplatePaths { get; }
}

/// <summary>Chart contents taken from a single load, with no CLI headings or placeholders.</summary>
public sealed class HelmChartContents
{
    internal HelmChartContents(HelmChart chart, string? notes)
    {
        Metadata = new HelmChartMetadata(chart);
        ValuesYaml = chart.ValuesYaml;
        Templates = chart.Templates.ToImmutableSortedDictionary(StringComparer.Ordinal);
        Crds = [.. chart.Crds.Select(HelmYaml.Serialize)];
        Notes = notes;
    }

    /// <summary>Loaded chart metadata.</summary>
    public HelmChartMetadata Metadata { get; }
    /// <summary>Original default values.</summary>
    public string ValuesYaml { get; }
    /// <summary>Original template text keyed by chart-relative path, in ordinal order.</summary>
    public ImmutableSortedDictionary<string, string> Templates { get; }
    /// <summary>Individual CRD YAML documents in loader order.</summary>
    public ImmutableArray<string> Crds { get; }
    /// <summary>Notes rendered with the show-all identity, or null when absent or empty.</summary>
    public string? Notes { get; }
}
