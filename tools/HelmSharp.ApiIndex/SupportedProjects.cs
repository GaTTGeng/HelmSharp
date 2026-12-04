using System.Xml.Linq;

namespace HelmSharp.ApiIndex;

/// <summary>
/// Discovers supported packable HelmSharp library projects and their declared target frameworks.
/// </summary>
public static class SupportedProjects
{
    public static IReadOnlyList<string> DiscoverProjectFiles(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);

        var srcDir = Path.Combine(repositoryRoot, "src");
        if (!Directory.Exists(srcDir))
        {
            throw new DirectoryNotFoundException($"Source directory not found: {srcDir}");
        }

        return Directory.EnumerateDirectories(srcDir, "HelmSharp.*", SearchOption.TopDirectoryOnly)
            .Select(dir => Path.Combine(dir, Path.GetFileName(dir) + ".csproj"))
            .Where(File.Exists)
            .OrderBy(p => Path.GetFileNameWithoutExtension(p), StringComparer.Ordinal)
            .ToArray();
    }

    public static IReadOnlyList<string> ReadTargetFrameworks(string projectFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectFilePath);

        var fullPath = Path.GetFullPath(projectFilePath);
        var tfms = TryReadTargetFrameworksFromXml(fullPath);
        if (tfms.Count > 0)
        {
            return tfms;
        }

        // Fall back to nearest Directory.Build.props up the directory tree.
        var dir = Path.GetDirectoryName(fullPath);
        while (!string.IsNullOrEmpty(dir))
        {
            var propsPath = Path.Combine(dir, "Directory.Build.props");
            if (File.Exists(propsPath))
            {
                tfms = TryReadTargetFrameworksFromXml(propsPath);
                if (tfms.Count > 0)
                {
                    return tfms;
                }
            }

            dir = Path.GetDirectoryName(dir);
        }

        throw new InvalidOperationException($"Could not determine TargetFramework(s) for project '{projectFilePath}'.");
    }

    private static IReadOnlyList<string> TryReadTargetFrameworksFromXml(string xmlPath)
    {
        var doc = XDocument.Load(xmlPath);
        var root = doc.Root;
        if (root is null)
        {
            return Array.Empty<string>();
        }

        var tfmsValue = root.Descendants()
            .FirstOrDefault(e => e.Name.LocalName == "TargetFrameworks")?.Value;

        if (!string.IsNullOrWhiteSpace(tfmsValue))
        {
            return tfmsValue
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(t => t, TargetFrameworkComparer.Instance)
                .ToArray();
        }

        var tfmValue = root.Descendants()
            .FirstOrDefault(e => e.Name.LocalName == "TargetFramework")?.Value;

        if (!string.IsNullOrWhiteSpace(tfmValue))
        {
            return [tfmValue.Trim()];
        }

        return Array.Empty<string>();
    }
}
