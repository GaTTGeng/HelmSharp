using System.Text.Json;
using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class UrlByteRenderingTests
{
    [Fact]
    public void BareTextIsNotAByteStream_ButQuotedAndJoinedFieldsAreUnambiguous()
    {
        var rendered = Render("""
            {{- $bad := urlParse "http://x/%FF" }}
            {{- $literal := urlParse "http://x/%25FF" }}
            bare: {{ $bad.path }}
            quoted: {{ $bad.path | quote }}
            encoded: {{ $bad.path | b64enc }}
            joined: {{ $bad | urlJoin }}
            literal: {{ $literal | urlJoin }}
            equal: {{ eq $bad.path $literal.path }}
            """);

        Assert.Contains("bare: /%FF", rendered);
        Assert.Contains("quoted: \"/\\xff\"", rendered);
        Assert.Contains("encoded: L/8=", rendered);
        Assert.Contains("joined: http://x/%FF", rendered);
        Assert.Contains("literal: http://x/%25FF", rendered);
        Assert.Contains("equal: false", rendered);
    }

    [Fact]
    public void JsonKeepsStringFieldsAndReplacesEachInvalidByte()
    {
        var rendered = Render("""
            {{- $url := urlParse "https://exa%FE.test/a%FF/%E2%82/中/%22%5C#f%80" -}}
            {{ dict "field" $url.path "parts" $url "joined" (urlJoin $url) | toJson }}
            """);

        const string separator = "---\n";
        Assert.StartsWith(separator, rendered);
        using var document = JsonDocument.Parse(rendered.AsMemory(separator.Length));
        var root = document.RootElement;
        var parts = root.GetProperty("parts");
        const string expectedPath = "/a\uFFFD/\uFFFD\uFFFD/中/\"\\";
        Assert.Equal(expectedPath, root.GetProperty("field").GetString());
        Assert.Equal(expectedPath, parts.GetProperty("path").GetString());
        Assert.Equal("exa\uFFFD.test", parts.GetProperty("host").GetString());
        Assert.Equal("f\uFFFD", parts.GetProperty("fragment").GetString());
        Assert.Equal("https://exa%FE.test/a%FF/%E2%82/%E4%B8%AD/%22%5C#f%80", root.GetProperty("joined").GetString());
    }

    [Fact]
    public void YamlKeepsScalarsInNestedMappingsAndSequences()
    {
        var rendered = Render("""
            {{- $url := urlParse "https://exa%FE.test/a%FF/%E2%82/中/%22%5C#f%80" -}}
            {{ dict "parts" $url "items" (list $url.path $url.fragment) | toYaml }}
            """);

        var root = HelmYaml.DeserializeDictionary(rendered);
        var parts = Assert.IsType<Dictionary<string, object?>>(root["parts"]);
        var items = Assert.IsType<List<object?>>(root["items"]);
        const string expectedPath = "/a\uFFFD/\uFFFD\uFFFD/中/\"\\";
        Assert.Equal(expectedPath, parts["path"]);
        Assert.Equal("exa\uFFFD.test", parts["host"]);
        Assert.Equal("f\uFFFD", parts["fragment"]);
        Assert.Equal(expectedPath, items[0]);
        Assert.Equal("f\uFFFD", items[1]);
    }

    [Theory]
    [InlineData("https://example.test/%FF%xx")]
    [InlineData("https://example.test/#%80%2")]
    [InlineData("https://%FF%zz@example.test/")]
    [InlineData("https://example%FF%41.test/")]
    public void InvalidBytesDoNotRelaxPercentOrHostValidation(string input)
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            Render("value: {{ \"" + input + "\" | urlParse | urlJoin | quote }}"));
        Assert.Contains("invalid URL escape", exception.ToString());
    }

    private static string Render(string fields)
    {
        var chart = new HelmChart
        {
            Name = "url-bytes",
            Version = "0.1.0",
            ValuesYaml = "",
            Templates = { ["templates/result.yaml"] = fields }
        };
        return new HelmTemplateRenderer(chart, "probe", "default", new Dictionary<string, object?>()).Render();
    }
}
