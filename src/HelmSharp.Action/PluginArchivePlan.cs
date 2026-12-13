using System.Text;
using HelmSharp.Chart;

namespace HelmSharp.Action;

/// <summary>Validated relative names and ordinary file contents. Never materializes links or archive modes.</summary>
internal sealed class PluginArchivePlan(string root)
{
    private readonly string _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
    private readonly HashSet<string> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _directories = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);

    internal bool HasFiles => _files.Count != 0;

    internal void Add(string name, byte[]? content)
    {
        var directory = content is null;
        if (directory && name is "." or "./") return;

        var relative = Normalize(name, directory);
        var path = HelmArchivePath.ResolveSafeDestination(_root, relative);
        if (!_entries.Add(path))
            throw new InvalidDataException();

        var parent = Path.GetDirectoryName(path);
        while (parent is not null && !string.Equals(parent, _root, StringComparison.Ordinal))
        {
            ReserveDirectory(parent);
            parent = Path.GetDirectoryName(parent);
        }
        if (parent is null)
            throw new InvalidDataException();

        if (directory)
            ReserveDirectory(path);
        else if (_directories.Contains(path))
            throw new InvalidDataException();
        else
            _files.Add(path, content!);
    }

    private void ReserveDirectory(string path)
    {
        if (_files.ContainsKey(path) ||
            (_directories.TryGetValue(path, out var previous) && !string.Equals(previous, path, StringComparison.Ordinal)))
            throw new InvalidDataException();
        _directories.Add(path);
    }

    private static string Normalize(string name, bool directory)
    {
        if (name.Length > 1024) throw new InvalidDataException();
        name = name.Replace('\\', '/');
        if (name.StartsWith("./", StringComparison.Ordinal)) name = name[2..];
        if (directory && name.EndsWith('/')) name = name[..^1];

        var relative = HelmArchivePath.NormalizeEntryName(name.Normalize(NormalizationForm.FormC));
        var parts = relative.Split('/');
        if (parts.Length > 32 || parts[0].Equals("plugin.json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException();

        foreach (var part in parts)
        {
            if (Encoding.UTF8.GetByteCount(part) > 255 || part.EndsWith(' ') || part.EndsWith('.') ||
                part.Any(c => char.IsControl(c) || c is '<' or '>' or ':' or '"' or '|' or '?' or '*') ||
                HelmPluginManager.IsWindowsDeviceName(part.Split('.')[0].TrimEnd().Normalize(NormalizationForm.FormKC)))
                throw new InvalidDataException();
        }

        return relative;
    }

    internal async Task WriteAsync(CancellationToken ct)
    {
        // Only the new plugin root may exist. Create parents first, without merging into outside trees.
        foreach (var path in _directories.OrderBy(path => path.Length))
        {
            ct.ThrowIfCancellationRequested();
            CheckParents(path);
            var directory = new DirectoryInfo(path);
            if (directory.Exists || directory.LinkTarget is not null) throw new InvalidDataException();
            directory.Create();
        }

        foreach (var (path, data) in _files)
        {
            ct.ThrowIfCancellationRequested();
            CheckParents(path);
            await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 4096, useAsync: true);
            await file.WriteAsync(data, ct);
        }
    }

    private void CheckParents(string path)
    {
        for (var parent = Directory.GetParent(path); parent is not null; parent = parent.Parent)
        {
            if (!parent.Exists || parent.LinkTarget is not null || (parent.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException();
            if (parent.FullName.Equals(_root, StringComparison.Ordinal)) return;
        }
        throw new InvalidDataException();
    }
}
