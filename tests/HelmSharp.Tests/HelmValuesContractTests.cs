using HelmSharp.Chart;
using HelmSharp.Engine;
using YamlDotNet.Core;

namespace HelmSharp.Tests;

/// <summary>Observable behavior that the options overload must share with the existing overloads.</summary>
public class HelmValuesContractTests
{
    [Fact]
    public async Task BuildAsync_AppliesEveryLayerAtTheSameNestedPaths()
    {
        var chart = new HelmChart { ValuesYaml = "app: { keep: default, file: default, ports: [1, 2] }" };
        var file = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(file, "app: { file: disk, inline: disk, ports: [3] }");
            var values = await HelmValues.BuildAsync(
                chart,
                valuesFile: file,
                valuesContent: "app: { inline: yaml, raw: yaml }",
                setValues: new() { ["app.enabled"] = "true", ["app.count"] = "4" },
                setFileValues: new() { ["app.raw"] = " false\n", ["app.tag"] = "file", ["app.path"] = file },
                setStringValues: new() { ["app.tag"] = "001", ["app.enabled"] = "false" },
                setJsonValues: new() { ["app"] = """{"count":5,"extra":null}""" },
                CancellationToken.None);

            var app = Assert.IsType<Dictionary<string, object?>>(values["app"]);
            Assert.Equal("default", app["keep"]);
            Assert.Equal("disk", app["file"]);
            Assert.Equal(3L, Assert.Single(Assert.IsType<List<object?>>(app["ports"])));
            Assert.Equal("yaml", app["inline"]);
            Assert.Equal(" false\n", app["raw"]);
            Assert.Equal(file, app["path"]); // Set-file is already content, even if it names a real file.
            Assert.Equal("001", app["tag"]);
            Assert.Equal(true, app["enabled"]);
            Assert.Equal(5d, Assert.IsType<double>(app["count"]));
            Assert.Null(app["extra"]);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task BuildAsync_ReadsEachOccurrenceBeforeRequestingTheNextFile()
    {
        var file = Path.GetTempFileName();
        try
        {
            IEnumerable<string> Files()
            {
                File.WriteAllText(file, "firstOnly: present\nshared: first");
                yield return file;
                File.WriteAllText(file, "shared: second");
                yield return file;
            }

            var values = await HelmValues.BuildAsync(
                new HelmChart(), Files(), null, null, null, null, null, CancellationToken.None);

            Assert.Equal("present", values["firstOnly"]);
            Assert.Equal("second", values["shared"]);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task BuildAsync_ConsumesOverlappingKeysInDictionaryOrder()
    {
        var set = new Dictionary<string, string>
        {
            ["first.child"] = "1",
            ["first"] = "2",
            ["second"] = "3",
            ["second.child"] = "4"
        };
        set["second.child"] = "5";

        var values = await HelmValues.BuildAsync(
            new HelmChart(), valuesFiles: null, null, set, null, null, null, CancellationToken.None);

        Assert.Equal(2L, values["first"]);
        var second = Assert.IsType<Dictionary<string, object?>>(values["second"]);
        Assert.Equal(5L, second["child"]);
    }

    [Fact]
    public async Task BuildAsync_LeavesTemplateExpressionsLiteralUntilTplIsRequested()
    {
        var chart = new HelmChart
        {
            Name = "sample",
            Version = "1.0.0",
            Templates =
            {
                ["templates/values.yaml"] = """
                    literal: {{ .Values.message | quote }}
                    expanded: {{ tpl .Values.message . | quote }}
                    """
            }
        };

        var values = await HelmValues.BuildAsync(
            chart, valuesFile: null, "message: '{{ .Release.Name }}'", null, null, null, null, CancellationToken.None);
        var manifest = new HelmTemplateRenderer(chart, "preview", "default", values).Render();

        Assert.Equal("{{ .Release.Name }}", values["message"]);
        Assert.Contains("literal: \"{{ .Release.Name }}\"", manifest);
        Assert.Contains("expanded: \"preview\"", manifest);
    }

    [Fact]
    public async Task BuildAsync_RejectsDuplicateYamlKeys()
    {
        var chart = new HelmChart();
        await Assert.ThrowsAnyAsync<YamlException>(() => HelmValues.BuildAsync(
            chart, valuesFiles: null, "key: first\nkey: second", null, null, null, null, CancellationToken.None));
    }

    [Fact]
    public async Task BuildAsync_KeepsUnparseableJsonAsText()
    {
        var json = new Dictionary<string, string>
        {
            ["incomplete"] = "[1,",
            ["duplicate"] = """{"key":1,"key":2}"""
        };
        var values = await HelmValues.BuildAsync(
            new HelmChart(), valuesFiles: null, null, null, null, null, json, CancellationToken.None);

        Assert.Equal(json["incomplete"], values["incomplete"]);
        Assert.Equal(json["duplicate"], values["duplicate"]);
    }

    [Fact]
    public async Task BuildAsync_ObservesCancellationOnFileReadsButNotForInMemoryValues()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var chart = new HelmChart();

        var values = await HelmValues.BuildAsync(
            chart, valuesFiles: [" ", ""], "ready: true", null, null, null, null, source.Token);
        Assert.Equal(true, values["ready"]);

        var file = Path.GetTempFileName();
        try
        {
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => HelmValues.BuildAsync(
                chart, valuesFile: file, null, null, null, null, null, source.Token));
            Assert.Equal(source.Token, error.CancellationToken);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
