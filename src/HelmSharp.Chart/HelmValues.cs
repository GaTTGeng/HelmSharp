using System.Globalization;
using YamlDotNet.Core;

namespace HelmSharp.Chart;

/// <summary>
/// Builds the effective values tree for a chart using Helm's coalesce algorithm:
/// chart defaults, dependency defaults, user overrides, import-values, and global propagation.
/// </summary>
public static class HelmValues
{
    /// <summary>
    /// Builds merged values following Helm's precedence order (lowest to highest):
    /// chart defaults → subchart defaults → values files (in order) → values content → --set-file → --set-string → --set → --set-json.
    /// </summary>
    /// <param name="chart">Root chart whose values.yaml supplies the defaults.</param>
    /// <param name="valuesFiles">Values files applied in order (equivalent to repeated <c>-f</c>/<c>--values</c>).</param>
    /// <param name="valuesContent">Inline YAML applied after all values files.</param>
    /// <param name="setValues">Key/value overrides with YAML scalar coercion (<c>--set</c>), highest precedence after <c>--set-json</c>.</param>
    /// <param name="setFileValues">Raw file content overrides (<c>--set-file</c>); lowest precedence among set flags.</param>
    /// <param name="setStringValues">String-forced overrides (<c>--set-string</c>); no type coercion.</param>
    /// <param name="setJsonValues">JSON-parsed overrides (<c>--set-json</c>); highest precedence.</param>
    /// <param name="cancellationToken">Cancels values file reads.</param>
    /// <returns>The coalesced values map, including per-dependency subtrees and merged <c>global</c>.</returns>
    public static async Task<Dictionary<string, object?>> BuildAsync(
        HelmChart chart,
        IEnumerable<string>? valuesFiles,
        string? valuesContent,
        Dictionary<string, string>? setValues,
        Dictionary<string, string>? setFileValues,
        Dictionary<string, string>? setStringValues,
        Dictionary<string, string>? setJsonValues,
        CancellationToken cancellationToken)
    {
        var overrides = await BuildOverridesAsync(
            valuesFiles,
            valuesContent,
            setValues,
            setFileValues,
            setStringValues,
            setJsonValues,
            cancellationToken);
        return BuildFromOverrides(chart, overrides);
    }

    /// <summary>
    /// Builds values from a snapshot of the supplied options. Starting with chart defaults,
    /// apply ValuesFile, ValuesFiles in order, ValuesContent, SetFileValues, SetStringValues,
    /// SetValues and finally SetJsonValues. Later sources win at the same path.
    /// </summary>
    /// <param name="chart">Root chart to coalesce.</param>
    /// <param name="options">Pass empty options for chart defaults. Each call snapshots the inputs before reading files.</param>
    /// <param name="cancellationToken">Cancels values file reads. An in-memory build does not poll this token.</param>
    /// <returns>A fresh mutable values map suitable for rendering.</returns>
    /// <exception cref="ArgumentNullException">The chart or options are null.</exception>
    /// <exception cref="ArgumentException">An override key is invalid, its value is null, or a file path is invalid.</exception>
    /// <exception cref="IOException">A values file is missing or cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to a values file was denied.</exception>
    /// <exception cref="YamlException">A YAML source could not be parsed. The error identifies the source without quoting its contents.</exception>
    /// <exception cref="OperationCanceledException">A values file read was cancelled.</exception>
    /// <example>
    /// <code>
    /// var values = await HelmValues.BuildAsync(chart, new HelmValuesOptions
    /// {
    ///     SetValues = new() { ["replicaCount"] = "2" },
    ///     SetStringValues = new() { ["image.tag"] = "001" }
    /// });
    /// </code>
    /// </example>
    public static async Task<Dictionary<string, object?>> BuildAsync(
        HelmChart chart,
        HelmValuesOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(options);

        var snapshot = options.Snapshot();
        var overrides = await CollectOverridesAsync(snapshot.ValuesFiles, snapshot, cancellationToken, redactErrors: true);
        try
        {
            return BuildFromOverrides(chart, overrides);
        }
        catch (YamlException)
        {
            throw new YamlException("Invalid YAML in chart defaults.");
        }
    }

    internal static Task<Dictionary<string, object?>> BuildOverridesAsync(
        IEnumerable<string>? valuesFiles,
        string? valuesContent,
        Dictionary<string, string>? setValues,
        Dictionary<string, string>? setFileValues,
        Dictionary<string, string>? setStringValues,
        Dictionary<string, string>? setJsonValues,
        CancellationToken cancellationToken)
        // Legacy callers keep their lazy file enumeration, path handling and diagnostics.
        => CollectOverridesAsync(valuesFiles, new HelmValuesOptions
        {
            ValuesContent = valuesContent,
            SetValues = setValues,
            SetFileValues = setFileValues,
            SetStringValues = setStringValues,
            SetJsonValues = setJsonValues
        }, cancellationToken, redactErrors: false);

    private static async Task<Dictionary<string, object?>> CollectOverridesAsync(
        IEnumerable<string>? valuesFiles,
        HelmValuesOptions inputs,
        CancellationToken cancellationToken,
        bool redactErrors)
    {
        var overrides = new Dictionary<string, object?>(StringComparer.Ordinal);

        // Stage: collect user overrides in Helm precedence order. Values files are
        // merged deeply; the --set family writes through dotted paths, and each
        // family below overwrites the previous one on key collisions.
        if (!string.IsNullOrWhiteSpace(inputs.ValuesFile))
            await MergeFileAsync(inputs.ValuesFile, nameof(inputs.ValuesFile));

        var position = 0;
        foreach (var path in valuesFiles ?? [])
        {
            if (!string.IsNullOrWhiteSpace(path) && path != inputs.ValuesFile)
                await MergeFileAsync(path, redactErrors ? $"{nameof(inputs.ValuesFiles)}[{position}]" : null);
            position++;
        }

        if (!string.IsNullOrWhiteSpace(inputs.ValuesContent))
            MergeYaml(inputs.ValuesContent, redactErrors ? nameof(inputs.ValuesContent) : null);

        // --set-file: raw file content as string (LOWEST precedence among set flags)
        foreach (var (key, value) in inputs.SetFileValues ?? [])
            SetPath(overrides, key, value);

        // --set-string: force string values (no coercion)
        foreach (var (key, value) in inputs.SetStringValues ?? [])
            SetPath(overrides, key, value);

        // --set: coerce scalar types (higher precedence than set-file and set-string)
        foreach (var (key, value) in inputs.SetValues ?? [])
            SetPath(overrides, key, CoerceScalar(value));

        // --set-json: parse JSON values (HIGHEST precedence)
        foreach (var (key, value) in inputs.SetJsonValues ?? [])
            SetPath(overrides, key, ParseJsonValue(value));

        return overrides;

        async Task MergeFileAsync(string path, string? source)
        {
            string yaml;
            try
            {
                yaml = await File.ReadAllTextAsync(path, cancellationToken);
            }
            catch (Exception error) when (source is not null &&
                error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                // File exceptions can carry the full path in both Message and FileName.
                var message = $"Could not read {source}.";
                throw error switch
                {
                    FileNotFoundException => new FileNotFoundException(message),
                    DirectoryNotFoundException => new DirectoryNotFoundException(message),
                    UnauthorizedAccessException => new UnauthorizedAccessException(message),
                    ArgumentException => new ArgumentException(message, source),
                    _ => new IOException(message)
                };
            }

            MergeYaml(yaml, source);
        }

        void MergeYaml(string yaml, string? source)
        {
            try
            {
                MergeInto(overrides, HelmYaml.DeserializeDictionary(yaml));
            }
            catch (YamlException) when (source is not null)
            {
                // Do not retain parser excerpts in the message or an inner exception.
                throw new YamlException($"Invalid YAML in {source}.");
            }
        }
    }

    // Runs the full coalesce pipeline on a prebuilt override map (stage list in
    // ProcessOverrides) — the sync counterpart of BuildAsync's second half.
    internal static Dictionary<string, object?> BuildFromOverrides(
        HelmChart chart,
        Dictionary<string, object?> overrides)
        => ProcessOverrides(chart, overrides, out _);

    internal static Dictionary<string, object?> PrepareForRender(
        HelmChart chart,
        Dictionary<string, object?> values,
        out HelmDependencyNode effectiveGraph)
    {
        if (HelmDependencyProcessor.TryGetProcessedGraph(chart, values, out effectiveGraph))
            return values;

        return ProcessOverrides(chart, values, out effectiveGraph);
    }

    private static Dictionary<string, object?> ProcessOverrides(
        HelmChart chart,
        Dictionary<string, object?> overrides,
        out HelmDependencyNode effectiveGraph)
    {
        // Helm first coalesces all loaded dependencies to evaluate enablement, then
        // removes disabled nodes before importing child values and doing the final merge.
        //
        // Coalesce pipeline stages:
        //   1. Evaluation pass over the full dependency graph (including disabled
        //      nodes) so tag/condition enablement sees every candidate's values.
        //   2. Effective graph: dependencies disabled by tags/conditions drop out.
        //   3. Final merge: chart defaults + each enabled child's coalesced subtree.
        //   4. import-values: fill parent keys exported by children (never overwrite).
        //   5. User overrides re-applied on top of the coalesced tree.
        //   6. Global propagation down the effective graph.
        //   7. Result cached under a values fingerprint for later render passes.
        var evaluationValues = BuildChartValues(chart, overrides, HelmDependencyProcessor.BuildAll(chart));
        effectiveGraph = HelmDependencyProcessor.BuildEffective(chart, evaluationValues);
        var result = BuildChartValues(chart, new Dictionary<string, object?>(), effectiveGraph);
        ProcessImports(effectiveGraph, result);
        MergeInto(result, overrides);
        PropagateGlobals(effectiveGraph, result, GetMap(result, "global"));
        HelmDependencyProcessor.RegisterProcessedValues(chart, result, effectiveGraph);

        return result;
    }

    private static Dictionary<string, object?> BuildChartValues(
        HelmChart chart,
        IDictionary<string, object?> overrides,
        HelmDependencyNode node)
    {
        // Stage: chart defaults, null-pruned so placeholder keys do not shadow
        // user overrides, then the incoming override slice on top.
        var result = HelmYaml.DeserializeDictionary(chart.ValuesYaml);
        PruneNullMapEntries(result);
        MergeInto(result, CloneDictionary(overrides));

        // Each child is coalesced under its identity key (dependency name or alias),
        // receiving the parent's scoped slice plus the parent's global map as input.
        foreach (var child in node.Children)
        {
            var childOverrides = GetMap(result, child.Identity) is { } configured
                ? CloneDictionary(configured)
                : new Dictionary<string, object?>(StringComparer.Ordinal);
            MergeGlobalValues(childOverrides, GetMap(result, "global"));
            var childValues = BuildChartValues(child.Chart, childOverrides, child);
            result[child.Identity] = childValues;
        }

        return result;
    }

    private static void ProcessImports(HelmDependencyNode node, Dictionary<string, object?> values)
    {
        foreach (var child in node.Children)
        {
            if (GetMap(values, child.Identity) is { } childValues)
                ProcessImports(child, childValues);
        }

        // import-values lets a child export a subtree ("exports.<name>" form) or
        // remap a child path to a parent path (child/parent form). Imports only fill
        // keys the parent does not already define, matching Helm's coalesce rules.
        var imported = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var child in node.Children)
        {
            if (child.Metadata?.ImportValues is not { Count: > 0 } importValues ||
                GetMap(values, child.Identity) is not { } childValues)
                continue;

            foreach (var importValue in importValues)
            {
                if (importValue is string exportName)
                {
                    if (GetMapAtPath(childValues, $"exports.{exportName}") is { } exported)
                        MergeMissing(imported, exported);
                    continue;
                }

                if (importValue is not IDictionary<string, object?> mapping)
                    continue;

                mapping.TryGetValue("child", out var childValue);
                mapping.TryGetValue("parent", out var parentValue);
                var childPath = Convert.ToString(childValue) ?? string.Empty;
                var parentPath = Convert.ToString(parentValue) ?? string.Empty;
                if (GetMapAtPath(childValues, childPath) is not { } source)
                    continue;

                MergeMissing(imported, WrapAtPath(parentPath, source));
            }
        }

        MergeMissing(values, imported);
    }

    private static void PropagateGlobals(
        HelmDependencyNode node,
        Dictionary<string, object?> values,
        Dictionary<string, object?>? globalValues)
    {
        // The root chart's global map is visible to every subchart recursively;
        // per-subchart global keys never bubble back up to the parent.
        foreach (var child in node.Children)
        {
            if (GetMap(values, child.Identity) is not { } childValues)
                continue;
            MergeGlobalValues(childValues, globalValues);
            PropagateGlobals(child, childValues, globalValues);
        }
    }

    // Invariant: parent global keys win over the child's existing global scalars
    // and lists (maps deep-merge), and both inputs are cloned so neither map is
    // mutated or aliased into the result.
    private static void MergeGlobalValues(
        Dictionary<string, object?> values,
        Dictionary<string, object?>? globalValues)
    {
        if (globalValues is null)
            return;

        var merged = GetMap(values, "global") is { } existing
            ? CloneDictionary(existing)
            : new Dictionary<string, object?>(StringComparer.Ordinal);
        MergeInto(merged, CloneDictionary(globalValues));
        values["global"] = merged;
    }

    private static Dictionary<string, object?> WrapAtPath(
        string path,
        Dictionary<string, object?> values)
    {
        if (string.IsNullOrWhiteSpace(path) || path == ".")
            return CloneDictionary(values);

        Dictionary<string, object?> current = CloneDictionary(values);
        foreach (var segment in path.Split('.', StringSplitOptions.RemoveEmptyEntries).Reverse())
        {
            current = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                [segment] = current
            };
        }
        return current;
    }

    private static Dictionary<string, object?>? GetMapAtPath(
        IDictionary<string, object?> values,
        string path)
    {
        object? current = values;
        foreach (var segment in path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (current is not IDictionary<string, object?> dictionary ||
                !dictionary.TryGetValue(segment, out current))
                return null;
        }
        return current as Dictionary<string, object?>
               ?? (current as IDictionary<string, object?>)?.ToDictionary(
                   pair => pair.Key,
                   pair => pair.Value,
                   StringComparer.Ordinal);
    }

    private static Dictionary<string, object?>? GetMap(
        IDictionary<string, object?> values,
        string key)
        => values.TryGetValue(key, out var value)
            ? value as Dictionary<string, object?>
              ?? (value as IDictionary<string, object?>)?.ToDictionary(
                  pair => pair.Key,
                  pair => pair.Value,
                  StringComparer.Ordinal)
            : null;

    private static Dictionary<string, object?> CloneDictionary(IDictionary<string, object?> source)
        => source.ToDictionary(pair => pair.Key, pair => CloneValue(pair.Value), StringComparer.Ordinal);

    private static object? CloneValue(object? value)
        => value switch
        {
            IDictionary<string, object?> dictionary => CloneDictionary(dictionary),
            IList<object?> list => list.Select(CloneValue).ToList(),
            _ => value
        };

    private static void MergeMissing(
        Dictionary<string, object?> target,
        IDictionary<string, object?> source)
    {
        // Import semantics: never overwrite an existing parent key, only add absent
        // ones (recursing into maps so nested defaults can still fill gaps).
        // Source values are cloned on insert; later mutation of one side cannot
        // leak into the other.
        foreach (var (key, value) in source)
        {
            if (!target.TryGetValue(key, out var existing))
            {
                target[key] = CloneValue(value);
                continue;
            }

            if (existing is Dictionary<string, object?> existingMap &&
                value is IDictionary<string, object?> sourceMap)
                MergeMissing(existingMap, sourceMap);
        }
    }

    /// <summary>
    /// Builds merged values. Convenience overload that accepts a single values file.
    /// Equivalent to calling <see cref="BuildAsync(HelmChart,IEnumerable{string}?,string?,Dictionary{string,string}?,Dictionary{string,string}?,Dictionary{string,string}?,Dictionary{string,string}?,CancellationToken)"/>
    /// with a single-element enumerable when <paramref name="valuesFile"/> is non-null.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "ReSharper",
        "UnusedMember.Global",
        Justification = "This public convenience overload is part of the supported values-building API for external callers.")]
    public static Task<Dictionary<string, object?>> BuildAsync(
        HelmChart chart,
        string? valuesFile,
        string? valuesContent,
        Dictionary<string, string>? setValues,
        Dictionary<string, string>? setFileValues,
        Dictionary<string, string>? setStringValues,
        Dictionary<string, string>? setJsonValues,
        CancellationToken cancellationToken)
    {
        var valuesFiles = valuesFile is not null ? new[] { valuesFile } : null;
        return BuildAsync(chart, valuesFiles, valuesContent, setValues, setFileValues, setStringValues, setJsonValues, cancellationToken);
    }

    /// <summary>
    /// Builds scoped values for a subchart. Extracts the subchart's portion from parent values
    /// and merges with the subchart's own defaults.
    /// </summary>
    /// <param name="subchart">Subchart whose values.yaml supplies the defaults.</param>
    /// <param name="parentValues">Parent chart's coalesced values.</param>
    /// <param name="subchartName">Key under which the subchart is scoped in parent values (dependency name or alias).</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "ReSharper",
        "UnusedMember.Global",
        Justification = "This public helper is part of the supported API for callers that prepare values for a subchart.")]
    public static Dictionary<string, object?> BuildSubchartValues(
        HelmChart subchart,
        Dictionary<string, object?> parentValues,
        string subchartName)
    {
        var result = HelmYaml.DeserializeDictionary(subchart.ValuesYaml);
        PruneNullMapEntries(result);

        // Extract subchart-scoped values from parent
        if (parentValues.TryGetValue(subchartName, out var scopedObj) &&
            scopedObj is Dictionary<string, object?> scopedValues)
        {
            MergeInto(result, scopedValues);
        }

        // Also merge global values
        if (parentValues.TryGetValue("global", out var globalObj) &&
            globalObj is Dictionary<string, object?> globalValues)
        {
            if (!result.ContainsKey("global"))
                result["global"] = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            if (result["global"] is Dictionary<string, object?> resultGlobal)
                MergeInto(resultGlobal, globalValues);
        }

        return result;
    }

    /// <summary>Serializes a values map to YAML using Helm-compatible key ordering and quoting.</summary>
    public static string ToYaml(Dictionary<string, object?> values)
        => HelmYaml.Serialize(values);

    /// <summary>
    /// Merges <paramref name="source"/> into <paramref name="target"/> recursively;
    /// scalars and lists from the source replace existing values.
    /// </summary>
    internal static void MergeInto(Dictionary<string, object?> target, Dictionary<string, object?> source)
    {
        foreach (var (key, value) in source)
        {
            if (target.TryGetValue(key, out var existing) &&
                existing is Dictionary<string, object?> existingDict &&
                value is Dictionary<string, object?> valueDict)
            {
                MergeInto(existingDict, valueDict);
                continue;
            }

            target[key] = value;
        }
    }

    // Explicit null keys in a chart's values.yaml act as placeholders in Helm and
    // must not be presented to templates as null values before user overrides apply.
    private static void PruneNullMapEntries(Dictionary<string, object?> values)
    {
        foreach (var key in values.Keys.ToList())
        {
            if (values[key] is null)
            {
                values.Remove(key);
                continue;
            }

            if (values[key] is Dictionary<string, object?> child)
                PruneNullMapEntries(child);
        }
    }

    /// <summary>
    /// Sets a value at a dotted path, supporting list index notation:
    /// e.g. "servers[0].port" or "items[1].name".
    /// Matches Helm's --set path syntax.
    /// </summary>
    private static void SetPath(Dictionary<string, object?> root, string path, object? value)
    {
        // Regex matches: fieldName or fieldName[index] (capturing name and optional index)
        var segmentRegex = new System.Text.RegularExpressions.Regex(
            @"([^\[\].]+)(?:\[(\d+)\])?", System.Text.RegularExpressions.RegexOptions.Compiled);

        var matches = segmentRegex.Matches(path);
        if (matches.Count == 0)
            return;

        var current = root;
        for (var i = 0; i < matches.Count - 1; i++)
        {
            var name = matches[i].Groups[1].Value;
            var indexGroup = matches[i].Groups[2];

            if (indexGroup.Success)
            {
                var index = int.Parse(indexGroup.Value);
                EnsureListElement(current, name, index, out var nextDict);
                current = nextDict;
            }
            else
            {
                if (!current.TryGetValue(name, out var child) || child is not Dictionary<string, object?> childDict)
                {
                    childDict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    current[name] = childDict;
                }
                current = childDict;
            }
        }

        // Last segment — if it has an index, set directly in the list element
        var lastName = matches[^1].Groups[1].Value;
        var lastIndexGroup = matches[^1].Groups[2];

        if (lastIndexGroup.Success)
        {
            var index = int.Parse(lastIndexGroup.Value);
            if (!current.TryGetValue(lastName, out var existing) || existing is not List<object?> list)
            {
                list = new List<object?>();
                current[lastName] = list;
            }
            while (list.Count <= index)
                list.Add(null);
            list[index] = value;
        }
        else
        {
            if (current.TryGetValue(lastName, out var existing) &&
                existing is Dictionary<string, object?> existingDict &&
                value is Dictionary<string, object?> valueDict)
            {
                MergeInto(existingDict, valueDict);
                return;
            }

            current[lastName] = value;
        }
    }

    /// <summary>
    /// Ensures a list exists at <paramref name="name"/> with at least
    /// <paramref name="index"/>+1 elements. Element at <paramref name="index"/>
    /// is a Dictionary, and the method outputs it via <paramref name="element"/>.
    /// </summary>
    private static void EnsureListElement(
        Dictionary<string, object?> parent,
        string name,
        int index,
        out Dictionary<string, object?> element)
    {
        if (!parent.TryGetValue(name, out var existing) || existing is not List<object?> list)
        {
            list = new List<object?>();
            parent[name] = list;
        }

        // Pad the list to ensure index exists
        while (list.Count <= index)
            list.Add(new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase));

        var item = list[index];
        if (item is not Dictionary<string, object?> itemDict)
        {
            itemDict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            list[index] = itemDict;
        }

        element = itemDict;
    }

    /// <summary>
    /// Coerces a --set value following Helm's semantics: first attempt YAML parsing
    /// (which handles numbers, booleans, null, lists, and dicts), then fall back to string.
    /// This matches Helm's approach of YAML-parsing --set values for type detection.
    /// </summary>
    private static object? CoerceScalar(string value)
    {
        // Empty string stays as empty string (Helm semantics)
        if (value.Length == 0)
            return string.Empty;

        // Try YAML parse first — matches Helm's approach
        // YAML handles: int, float, bool, null, lists, dicts, quoted strings
        try
        {
            var yamlValue = HelmYaml.DeserializeAny(value);
            // DeserializeAny returns null for bare null/~, but for scalar coercion
            // we only want structured types; a bare string "hello" would also parse to "hello"
            if (yamlValue is not string str)
                return yamlValue;

            if (value.StartsWith('"') || value.StartsWith('\''))
                return yamlValue;

            // If YAML returned a string identical to input (no quotes), try scalar coercion
            // bool
            if (bool.TryParse(str, out var b)) return b;
            // long
            if (long.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l))
            {
                // A bare "true"/"false" should be bool, not long (YAML handles this already)
                // A bare integer should be long
                return l;
            }
            // double (only if it looks like a number)
            if (double.TryParse(str, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) &&
                str.Length > 0 && (char.IsDigit(str[0]) || str[0] == '-' || str[0] == '.'))
                return d;
            // string
            return str;
        }
        catch
        {
            return value;
        }
    }

    // --set-json: values are JSON-parsed; invalid JSON falls back to a plain string,
    // matching Helm's lenient handling of malformed --set-json input.
    private static object? ParseJsonValue(string value)
    {
        try
        {
            var doc = System.Text.Json.JsonDocument.Parse(value);
            return JsonElementToObject(doc.RootElement);
        }
        catch
        {
            return value;
        }
    }

    private static object? JsonElementToObject(System.Text.Json.JsonElement element)
    {
        return element.ValueKind switch
        {
            System.Text.Json.JsonValueKind.String => element.GetString(),
            System.Text.Json.JsonValueKind.Number => element.TryGetInt64(out var l) ? l : element.GetDouble(),
            System.Text.Json.JsonValueKind.True => true,
            System.Text.Json.JsonValueKind.False => false,
            System.Text.Json.JsonValueKind.Null or System.Text.Json.JsonValueKind.Undefined => null,
            System.Text.Json.JsonValueKind.Array => element.EnumerateArray().Select(JsonElementToObject).ToList(),
            System.Text.Json.JsonValueKind.Object => element.EnumerateObject().ToDictionary(
                p => p.Name,
                p => JsonElementToObject(p.Value),
                StringComparer.OrdinalIgnoreCase),
            _ => null
        };
    }
}
