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
