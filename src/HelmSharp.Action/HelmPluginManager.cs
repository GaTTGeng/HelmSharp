using System.Text.Json;

namespace HelmSharp.Action;

/// <summary>
/// Manages Helm plugins — install, list, uninstall, and run.
/// Plugins are stored in ~/.helmsharp/plugins/.
/// </summary>
/// <remarks>
/// Security boundary: plugin names are strictly validated (portable ASCII, no path separators,
/// no Windows device names) and every resolved path must stay inside the configured plugin
/// directory. Plugin directories and entry scripts that are symlinks/reparse points are rejected
/// so a link planted under the plugins root cannot redirect reads or execution outside it.
/// Install only trusted content. Plugins run with the caller's OS privileges, not in a sandbox.
/// A digest only checks the downloaded bytes against the supplied pin. Never expose installation
/// or execution directly to untrusted tenants.
/// </remarks>
public class HelmPluginManager
{
    private readonly PluginSourcePolicy _sources;
    private readonly string _pluginsDir;

    /// <summary>
    /// Creates a manager rooted at <paramref name="pluginsDir"/>, defaulting to
    /// <c>~/.helmsharp/plugins</c>. Accepts trusted local directories and HTTPS sources.
    /// </summary>
    public HelmPluginManager(string? pluginsDir = null)
        : this(pluginsDir, new HelmPluginInstallOptions { AllowLocalDirectories = true })
    {
    }

    /// <summary>Creates a manager with an explicit source policy for every installation.</summary>
    /// <param name="pluginsDir">Trusted plugin directory, created if missing. Null selects the default.</param>
    /// <param name="installOptions">Installation policy. Local directories require explicit opt-in.</param>
    /// <exception cref="ArgumentException">A configured SHA-256 is invalid or a required pin is missing.</exception>
    public HelmPluginManager(string? pluginsDir, HelmPluginInstallOptions installOptions)
    {
        _sources = new PluginSourcePolicy(installOptions);
        _pluginsDir = Path.GetFullPath(pluginsDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".helmsharp", "plugins"));
        Directory.CreateDirectory(_pluginsDir);
    }

    /// <summary>
    /// Installs a trusted plugin from a permitted directory or URL. Remote downloads require
    /// HTTPS by default. The source policy is checked before each request, including up to five
    /// redirects. Never include credentials in a plugin URL.
    /// </summary>
    /// <remarks>
    /// Optional integrity checks apply to the final response bytes before creating the plugin directory.
    /// ZIP (.zip) and gzip-compressed tar (.tgz, .tar.gz) downloads must match the source extension.
    /// Only ordinary files and directories are extracted, without restoring permissions or running
    /// scripts. Verified scripts are stored byte for byte. A digest does not establish publisher identity.
    /// The payload and metadata are staged under the trusted plugins root, then published by a
    /// same-directory rename. Cancellation before publication leaves the final name available
    /// unless another install wins. Existing installations are not replaced.
    /// </remarks>
    /// <example>
    /// Pin the download using a SHA-256 obtained independently from the trusted publisher.
    /// <code>
    /// var manager = new HelmPluginManager(pluginDirectory, new HelmPluginInstallOptions
    /// {
    ///     AllowedHosts = ["packages.example.org"],
    ///     ExpectedSha256 = trustedReleaseSha256,
    ///     RequireSha256 = true
    /// });
    /// await manager.InstallAsync("demo", "https://packages.example.org/releases/demo.zip", ct);
    /// </code>
    /// </example>
    /// <param name="name">Portable ASCII name using letters, digits, dots, underscores and hyphens,
    /// starting and ending with a letter or digit.</param>
    /// <param name="source">An existing trusted directory path or an absolute URL without credentials.</param>
    /// <param name="ct">Cancels the installation.</param>
    /// <returns>The full path of the installed plugin directory.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> is not a portable plugin name.</exception>
    /// <exception cref="InvalidOperationException">The source is not permitted or the target already exists.</exception>
    /// <exception cref="InvalidDataException">The download is incomplete or fails content verification.</exception>
    public async Task<string> InstallAsync(string name, string source, CancellationToken ct = default)
    {
        var pluginDir = ResolvePluginDirectory(name);
        EnsureAvailable(pluginDir, name);
        ct.ThrowIfCancellationRequested();

        var uri = _sources.Resolve(source);
        if (uri is null)
        {
            var directory = new DirectoryInfo(source);
            var files = GetLocalFiles(directory, ct);
            return await PublishAsync(name, stage => CopyLocalFilesAsync(directory.FullName, files, stage, ct), ct);
        }

        var format = PluginArchive.FormatFor(uri);
        var bytes = await _sources.DownloadAsync(uri, format, ct);
        return await PublishAsync(name, async stage =>
        {
            if (format == PluginFormat.Script)
            {
                await File.WriteAllBytesAsync(Path.Combine(stage, "plugin.sh"), bytes, ct);
                return;
            }

            var plan = await PluginArchive.ReadAsync(stage, format, bytes, ct);
            await plan.WriteAsync(ct);
        }, ct);
    }

    // The leading dot makes staging names invalid for run, install and uninstall.
    private const string StagePrefix = ".helmsharp-install-";

    // One publication boundary for all sources. The writer receives only its own staging path.
    internal async Task<string> PublishAsync(string name, Func<string, Task> writeContent, CancellationToken ct)
    {
        var target = ResolvePluginDirectory(name);
        ct.ThrowIfCancellationRequested();
        EnsureAvailable(target, name);

        var stage = new DirectoryInfo(Path.Combine(_pluginsDir, StagePrefix + Guid.NewGuid().ToString("N")));
        if (stage.Exists || stage.LinkTarget is not null)
            throw new IOException("The temporary plugin directory is unavailable.");

        stage.Create();
        try
        {
            stage.Refresh();
            if (!stage.Exists || IsLink(stage))
                throw new IOException("The temporary plugin directory is unavailable.");

            await writeContent(stage.FullName);
            ct.ThrowIfCancellationRequested();
            var metadata = new
            {
                name,
                version = "1.0.0",
                installedAt = DateTimeOffset.UtcNow.ToString("o")
            };
            await File.WriteAllTextAsync(
                Path.Combine(stage.FullName, "plugin.json"),
                JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = true }),
                ct);

            // A competing installer may have won while the payload was being written.
            EnsureAvailable(target, name);
            ct.ThrowIfCancellationRequested();
            Directory.Move(stage.FullName, target);
        }
        catch
        {
            // Never delete a final path, another installation's stage or a redirected directory.
            try
            {
                stage.Refresh();
                if (stage.Exists && !IsLink(stage))
                    stage.Delete(recursive: true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            throw;
        }

        // Once the rename succeeds the plugin is installed, even if cancellation follows.
        return target;
    }

    private static void EnsureAvailable(string target, string name)
    {
        EnsurePluginDirectoryIsNotLink(target, name);
        if (Directory.Exists(target))
            throw new InvalidOperationException($"Plugin '{name}' is already installed");
    }

    private static async Task CopyLocalFilesAsync(
        string source, List<string> files, string stage, CancellationToken ct)
    {
        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            var dest = Path.Combine(stage, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            if (!OperatingSystem.IsWindows())
            {
                // Preserve existing Unix file modes for trusted local plugins.
                File.Copy(file, dest);
                continue;
            }

            // Copy bytes rather than inheriting read-only attributes that prevent rollback.
            await using var input = File.OpenRead(file);
            await using var output = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await input.CopyToAsync(output, ct);
        }
    }

    /// <summary>
    /// Lists installed plugins with metadata from plugin.json. Symlinked plugin directories
    /// are skipped so a planted link cannot surface as a trusted plugin entry.
    /// </summary>
    public List<HelmPluginInfo> List()
    {
        var plugins = new List<HelmPluginInfo>();
        if (!Directory.Exists(_pluginsDir))
            return plugins;

        foreach (var dir in Directory.GetDirectories(_pluginsDir))
        {
            var name = Path.GetFileName(dir);
            if (name.StartsWith(StagePrefix, StringComparison.Ordinal) || IsLink(new DirectoryInfo(dir)))
                continue;

            var metadataFile = Path.Combine(dir, "plugin.json");
            var version = "unknown";
            var description = "";

            if (File.Exists(metadataFile))
            {
                try
                {
                    var doc = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(metadataFile));
                    if (doc.TryGetProperty("version", out var v)) version = v.GetString() ?? "unknown";
                    if (doc.TryGetProperty("description", out var d)) description = d.GetString() ?? "";
                }
                catch (JsonException) { }
                catch (InvalidOperationException) { }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            plugins.Add(new HelmPluginInfo
            {
                Name = name,
                Version = version,
                Description = description,
                Path = dir
            });
        }

        return plugins;
    }

    /// <summary>
    /// Uninstalls a plugin by deleting its directory tree. Plugin names must use only ASCII
    /// letters, digits, dots, underscores, and hyphens, and must begin and end with a letter or digit.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> is not a portable plugin name.</exception>
    /// <exception cref="InvalidOperationException">The plugin is not installed, or its directory is a symlink.</exception>
    public void Uninstall(string name)
    {
        var pluginDir = ResolvePluginDirectory(name);
        EnsurePluginDirectoryIsNotLink(pluginDir, name);
        if (!Directory.Exists(pluginDir))
            throw new InvalidOperationException($"Plugin '{name}' is not installed");

        Directory.Delete(pluginDir, recursive: true);
    }

    /// <summary>
    /// Runs a plugin command. Plugin names must use only ASCII letters, digits, dots, underscores,
    /// and hyphens, and must begin and end with a letter or digit. The entry script is resolved
    /// from well-known names (plugin.sh, run, ...); symlinked candidates are ignored. stdout and
    /// stderr are captured and returned with the process exit code.
    /// </summary>
    /// <remarks>
    /// Executes trusted code with the caller's OS privileges. No sandbox or publisher check is provided.
    /// Never expose this operation directly to untrusted tenants. Use an external sandbox for isolation.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="name"/> is not a portable plugin name.</exception>
    public async Task<CommandResult> RunAsync(string name, string[] args, CancellationToken ct = default)
    {
        var pluginDir = ResolvePluginDirectory(name);
        EnsurePluginDirectoryIsNotLink(pluginDir, name);
        if (!Directory.Exists(pluginDir))
            return new CommandResult { ExitCode = 1, StandardError = $"Plugin '{name}' is not installed" };

        // Find the plugin executable
        var exe = FindPluginExecutable(pluginDir);
        if (exe is null)
            return new CommandResult { ExitCode = 1, StandardError = $"No executable found for plugin '{name}'" };

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = exe,
            WorkingDirectory = pluginDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        using var process = System.Diagnostics.Process.Start(psi);
        if (process is null)
            return new CommandResult { ExitCode = 1, StandardError = "Failed to start plugin process" };

        var stdout = await process.StandardOutput.ReadToEndAsync(ct);
        var stderr = await process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);

        return new CommandResult
        {
            ExitCode = process.ExitCode,
            StandardOutput = stdout,
            StandardError = stderr
        };
    }

    // Inventory the source before creating the destination. Do not follow links while walking it.
    private static List<string> GetLocalFiles(DirectoryInfo source, CancellationToken ct)
    {
        var files = new List<string>();
        var pending = new Stack<DirectoryInfo>();
        pending.Push(source);
        while (pending.TryPop(out var directory))
        {
            if (IsLink(directory))
                throw new InvalidOperationException("Local plugin directories must not be symbolic links or reparse points.");
            foreach (var entry in directory.EnumerateFileSystemInfos())
            {
                ct.ThrowIfCancellationRequested();
                if (entry is DirectoryInfo child)
                    pending.Push(child);
                else if (IsLink(entry))
                    throw new InvalidOperationException("Local plugin files must not be symbolic links or reparse points.");
                else
                    files.Add(entry.FullName);
            }
        }

        return files;
    }

    private static string? FindPluginExecutable(string pluginDir)
    {
        // Check for common executable patterns
        var candidates = new[] { "plugin.sh", "plugin.py", "plugin.rb", "main.sh", "main.py", "run.sh", "run" };
        foreach (var candidate in candidates)
        {
            var path = Path.Combine(pluginDir, candidate);
            if (File.Exists(path) && !IsLink(new FileInfo(path)))
                return path;
        }

        // Check for any executable file
        foreach (var file in Directory.GetFiles(pluginDir))
        {
            if (!IsLink(new FileInfo(file)) &&
                (Path.GetFileName(file).StartsWith("plugin.") || Path.GetFileName(file).StartsWith("run.")))
                return file;
        }

        return null;
    }

    // Resolves the plugin directory and enforces the containment boundary: the name must be
    // portable (no separators, no traversal, no Windows device names) and the combined path
    // must remain under _pluginsDir even after normalization.
    private string ResolvePluginDirectory(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (!IsPortablePluginName(name) ||
            Path.IsPathRooted(name) ||
            name.Contains(Path.DirectorySeparatorChar) ||
            name.Contains(Path.AltDirectorySeparatorChar) ||
            name.Contains('/') ||
            name.Contains('\\'))
        {
            throw new ArgumentException(
                "Plugin names must use only ASCII letters, digits, dots, underscores, and hyphens, and must begin and end with a letter or digit.",
                nameof(name));
        }

        var pluginDir = Path.GetFullPath(Path.Combine(_pluginsDir, name));
        var root = Path.TrimEndingDirectorySeparator(_pluginsDir);
        var rootPrefix = Path.EndsInDirectorySeparator(root)
            ? root
            : root + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (!pluginDir.StartsWith(rootPrefix, comparison))
            throw new ArgumentException("Plugin name resolves outside the configured plugin directory.", nameof(name));

        return pluginDir;
    }

    // Portable across filesystems: ASCII alphanumerics plus . _ -, starting and ending
    // alphanumeric. Also rejects Windows reserved device stems (CON, COM1, ...).
    private static bool IsPortablePluginName(string name)
    {
        if (name.Length == 0 ||
            !IsAsciiLetterOrDigit(name[0]) ||
            !IsAsciiLetterOrDigit(name[^1]) ||
            IsWindowsDeviceName(name))
            return false;

        foreach (var character in name)
        {
            if (!IsAsciiLetterOrDigit(character) && character is not ('.' or '_' or '-'))
                return false;
        }

        return true;
    }

    // Windows reserves CON/PRN/AUX/NUL and COM1-9/LPT1-9 regardless of extension; a plugin
    // named after one of these cannot be materialized as a file on Windows.
    internal static bool IsWindowsDeviceName(string name)
    {
        var dotIndex = name.IndexOf('.');
        var stem = dotIndex >= 0 ? name[..dotIndex] : name;

        if (stem.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("NUL", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return stem is [_, _, _, >= '1' and <= '9'] &&
               (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
                stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsAsciiLetterOrDigit(char character) =>
        character is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9';

    // Defense against link-based escape: a symlinked plugin directory could point outside
    // the plugins root, so install/uninstall/run refuse to operate through it.
    private static void EnsurePluginDirectoryIsNotLink(string pluginDir, string name)
    {
        var directory = new DirectoryInfo(pluginDir);
        if (directory.Exists && IsLink(directory))
            throw new InvalidOperationException($"Plugin '{name}' directory cannot be a symbolic link or reparse point");
    }

    private static bool IsLink(FileSystemInfo entry) =>
        entry.LinkTarget is not null || (entry.Attributes & FileAttributes.ReparsePoint) != 0;
}

/// <summary>Metadata describing an installed plugin.</summary>
// ReSharper disable UnusedAutoPropertyAccessor.Global, PropertyCanBeMadeInitOnly.Global // Public result setters are consumed by library callers.
public class HelmPluginInfo
{
    /// <summary>Plugin directory name; the identifier used with run/uninstall.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Version from plugin.json; "unknown" when absent or unreadable.</summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>Description from plugin.json; empty when absent.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Full path of the plugin directory.</summary>
    public string Path { get; set; } = string.Empty;
}
// ReSharper restore UnusedAutoPropertyAccessor.Global
