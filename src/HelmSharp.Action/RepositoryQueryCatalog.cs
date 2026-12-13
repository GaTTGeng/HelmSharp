using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using HelmSharp.Chart;
using HelmSharp.Repo;

namespace HelmSharp.Action;

/// <summary>Read only identities, without opening a repository client or creating its directories.</summary>
internal static class RepositoryQueryCatalog
{
    internal static bool IsIdentity([NotNullWhen(true)] string? text)
        => !string.IsNullOrWhiteSpace(text) && text.All(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-' or '+');

    internal static async Task<(List<HelmRepositorySummary> Entries, bool Omitted)> ReadAsync(
        HelmRepositoryOptions locations, CancellationToken token)
    {
        var repositories = new Dictionary<string, HelmRepositorySummary>(StringComparer.Ordinal);
        var omitted = false;
        var path = HelmChartRepository.ResolveRepositoryConfigPath(locations);
        var yaml = await ReadIfPresentAsync(path, token);
        if (yaml is not null)
        {
            if (string.IsNullOrWhiteSpace(yaml)) return ([], false);
            if (HelmYaml.DeserializeAny(yaml) is not IDictionary<string, object?> config)
                throw new InvalidDataException();
            if (config.TryGetValue("repositories", out var value) && value is not null)
            {
                if (value is not IList<object?> entries)
                    throw new InvalidDataException();
                foreach (var row in entries)
                {
                    token.ThrowIfCancellationRequested();
                    if (row is IDictionary<string, object?> entry)
                        Add(HelmYaml.GetString(entry, "name"), HelmYaml.GetString(entry, "url"));
                    else
                        omitted = true;
                }
            }
        }
        else if (locations.RepositoryConfigPath is null || locations.CacheDirectory is not null)
        {
            // An explicit config file alone must not select a different catalog from the ambient cache.
            var legacy = Path.Combine(HelmChartRepository.ResolveCacheDirectory(locations), "repositories.json");
            var json = await ReadIfPresentAsync(legacy, token);
            if (json is not null)
            {
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException();
                foreach (var item in document.RootElement.EnumerateObject())
                {
                    token.ThrowIfCancellationRequested();
                    Add(StringField(item.Value, "Name"), StringField(item.Value, "Url"));
                }
            }
        }

        return (repositories.Values.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Name, StringComparer.Ordinal).ToList(), omitted);

        void Add(string? name, string? url)
        {
            if (!IsIdentity(name))
            {
                omitted = true;
                return;
            }

            string? origin = null;
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http")
                origin = uri.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);
            if (origin is null)
                omitted = true;
            repositories[name] = new HelmRepositorySummary(name, origin);
        }
    }

    private static async Task<string?> ReadIfPresentAsync(string path, CancellationToken token)
    {
        try
        {
            return await File.ReadAllTextAsync(path, token);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    internal static string? StringField(JsonElement entry, string name)
        => entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty(name, out var value) &&
           value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
