using HelmSharp.Chart;
using HelmSharp.Engine;
using YamlDotNet.Core;

namespace HelmSharp.Tests;

public class HelmValuesOptionsTests
{
    [Fact]
    public async Task BuildAsync_EmptyOptionsUseDefaultsAndRequireNonNullArguments()
    {
        var chart = new HelmChart { ValuesYaml = "enabled: true" };
        var values = await HelmValues.BuildAsync(chart, new HelmValuesOptions());

        Assert.Equal(true, values["enabled"]);
        await Assert.ThrowsAsync<ArgumentNullException>(() => HelmValues.BuildAsync(null!, new HelmValuesOptions()));
        await Assert.ThrowsAsync<ArgumentNullException>(() => HelmValues.BuildAsync(chart, null!));
    }

    [Fact]
    public async Task BuildAsync_UsesTheExistingPipelineForAllSourcesAndRendering()
    {
        var chart = new HelmChart
        {
            Name = "sample",
            Version = "1.0.0",
            ValuesYaml = "app: { keep: default, file: default }",
            Templates = { ["templates/test.yaml"] = "message: {{ tpl .Values.message . | quote }}" }
        };
        var first = Path.GetTempFileName();
        var second = Path.GetTempFileName();
        try
        {
            var options = new HelmValuesOptions
            {
                ValuesFile = first,
                ValuesFiles = [" ", second, first],
                ValuesContent = "app: { inline: yaml, raw: yaml }\nmessage: '{{ .Release.Name }}'",
                SetFileValues = new() { ["app.raw"] = " false\n", ["app.tag"] = "file", ["app.path"] = first },
                SetStringValues = new() { ["app.tag"] = "001", ["app.enabled"] = "false", ["empty"] = "" },
                SetValues = new() { ["app.enabled"] = "true", ["app.count"] = "4", ["servers[0].port"] = "80" },
                SetJsonValues = new() { ["app"] = """{"count":5,"extra":null}""", ["incomplete"] = "[1," }
            };
            await File.WriteAllTextAsync(first, "app: { file: first, onlyFirst: true }");
            await File.WriteAllTextAsync(second, "app: { file: second, inline: disk }");

            var expected = await HelmValues.BuildAsync(
                chart, [first, second], options.ValuesContent, options.SetValues, options.SetFileValues,
                options.SetStringValues, options.SetJsonValues, CancellationToken.None);
            var actual = await HelmValues.BuildAsync(chart, options);

            Assert.Equal(HelmValues.ToYaml(expected), HelmValues.ToYaml(actual));
            var app = Assert.IsType<Dictionary<string, object?>>(actual["app"]);
            Assert.Equal("second", app["file"]);
            Assert.Equal("001", app["tag"]);
            Assert.Equal(true, app["enabled"]);
            Assert.Equal(5d, Assert.IsType<double>(app["count"]));
            Assert.Equal("[1,", actual["incomplete"]);
            Assert.Equal("", actual["empty"]);
            Assert.Equal("{{ .Release.Name }}", actual["message"]);
            var manifest = new HelmTemplateRenderer(chart, "preview", "default", actual).Render();
            Assert.Contains("message: \"preview\"", manifest);

            options.ValuesFile = null;
            options.ValuesFiles = [first, second, first];
            var repeated = await HelmValues.BuildAsync(chart, options);
            Assert.Equal("first", Assert.IsType<Dictionary<string, object?>>(repeated["app"])["file"]);
        }
        finally
        {
            File.Delete(first);
            File.Delete(second);
        }
    }

    [Fact]
    public async Task BuildAsync_SnapshotsInputsPerCallAndPreservesOverlappingPathOrder()
    {
        var file = Path.GetTempFileName();
        try
        {
            var options = new HelmValuesOptions
            {
                ValuesFiles = [file],
                SetValues = new(StringComparer.OrdinalIgnoreCase)
                {
                    ["app.child"] = "1",
                    ["app"] = "2",
                    ["name"] = "first"
                }
            };
            await File.WriteAllTextAsync(file, "source: disk");
            var chart = new HelmChart();
            var pending = HelmValues.BuildAsync(chart, options);
            options.ValuesFiles.Clear();
            options.SetValues["NAME"] = "second";

            var first = await pending;
            var second = await HelmValues.BuildAsync(chart, options);
            Assert.Equal("disk", first["source"]);
            Assert.Equal(2L, first["app"]);
            Assert.Equal("first", first["name"]);
            Assert.False(second.ContainsKey("source"));
            Assert.Equal("second", second["name"]);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".name")]
    [InlineData("app..name")]
    [InlineData("app[")]
    [InlineData("app[]")]
    [InlineData("app[-1]")]
    [InlineData("app[0]child")]
    [InlineData("app[0][1]")]
    [InlineData("app[2147483648]")]
    public async Task BuildAsync_RejectsMalformedKeysWithoutReportingTheirValues(string key)
    {
        var options = new HelmValuesOptions { SetFileValues = new() { [key] = "private-content" } };
        var error = await Assert.ThrowsAsync<ArgumentException>(() => HelmValues.BuildAsync(new HelmChart(), options));
        Assert.Equal(nameof(options.SetFileValues), error.ParamName);
        Assert.Contains($"'{key}'", error.Message);
        Assert.DoesNotContain("private-content", error.ToString());
        Assert.DoesNotContain("private-content", options.ToString());
    }

    [Fact]
    public async Task BuildAsync_NullOverrideIdentifiesSourceAndKey()
    {
        var options = new HelmValuesOptions { SetJsonValues = new() { ["app.name"] = null! } };
        var error = await Assert.ThrowsAsync<ArgumentException>(() => HelmValues.BuildAsync(new HelmChart(), options));
        Assert.Equal(nameof(options.SetJsonValues), error.ParamName);
        Assert.Contains("app.name", error.Message);
    }

    [Fact]
    public async Task BuildAsync_ReportsOnlyTheFailingSourceInReadAndYamlErrors()
    {
        var chart = new HelmChart();
        var file = Path.GetTempFileName();
        try
        {
            var missing = file + ".missing";
            var options = new HelmValuesOptions { ValuesFiles = ["", missing], ValuesContent = "private: [unfinished" };
            var read = await Assert.ThrowsAsync<FileNotFoundException>(() => HelmValues.BuildAsync(chart, options));
            Assert.Contains("ValuesFiles[1]", read.Message);
            Assert.DoesNotContain(missing, read.ToString());

            options.ValuesFiles = null;
            var inline = await Assert.ThrowsAsync<YamlException>(() => HelmValues.BuildAsync(chart, options));
            Assert.Contains("ValuesContent", inline.Message);
            Assert.DoesNotContain("unfinished", inline.ToString());

            await File.WriteAllTextAsync(file, "private-key: one\nprivate-key: two");
            options.ValuesFile = file;
            var yaml = await Assert.ThrowsAsync<YamlException>(() => HelmValues.BuildAsync(chart, options));
            Assert.Contains("ValuesFile", yaml.Message);
            Assert.DoesNotContain("private-key", yaml.ToString());
            Assert.DoesNotContain(file, yaml.ToString());
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task BuildAsync_OnlyFileReadsObserveTheCancellationToken()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var chart = new HelmChart();
        var options = new HelmValuesOptions { ValuesFiles = [" "], ValuesContent = "ready: true" };
        var values = await HelmValues.BuildAsync(chart, options, source.Token);
        Assert.Equal(true, values["ready"]);

        options.ValuesFile = "unused.yaml";
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => HelmValues.BuildAsync(chart, options, source.Token));
        Assert.Equal(source.Token, error.CancellationToken);
    }
}
