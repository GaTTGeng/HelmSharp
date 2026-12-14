using System.Text.Json.Nodes;
using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public sealed class TomlRenderingTests
{
    [Fact]
    public void Render_TablesRemainAddressableAndCaseSensitive()
    {
        var result = Render("fromToml .Values.input",
            "Name='blue'\nname='green'\n[service]\nports=[80,443]\n[[zones]]\nkey='primary'");
        Assert.Equal("blue", result["Name"]!.GetValue<string>());
        Assert.Equal("green", result["name"]!.GetValue<string>());
        Assert.Equal(443, result["service"]!["ports"]![1]!.GetValue<int>());
        Assert.Equal("primary", result["zones"]![0]!["key"]!.GetValue<string>());
    }

    [Fact]
    public void Render_DecodedDataCanBePassedToTheEncoder()
    {
        var result = Render(".Values.input | fromToml | toToml",
            "z=1\nname='web'\n[service]\nports=[80,443]\n[[zones]]\nkey='primary'");
        Assert.Equal("name = \"web\"\nz = 1\n\n[service]\n  ports = [80, 443]\n\n[[zones]]\n  key = \"primary\"\n",
            result.GetValue<string>());
    }

    [Theory]
    [InlineData("color='blue'\ncolor='green'")]
    [InlineData("items=['one',")]
    [InlineData("value=unquoted")]
    public void Render_MalformedInputReturnsOnlyAnError(string input)
    {
        var result = Render(".Values.input | fromToml", input);
        var field = Assert.Single(result.AsObject());
        Assert.Equal("Error", field.Key);
        Assert.Equal("toml: invalid document", field.Value!.GetValue<string>());
    }

    [Fact]
    public void Render_NativeTimestampsPreserveOffsetsAndTicks()
    {
        var value = new DateTimeOffset(2024, 2, 29, 12, 34, 56, TimeSpan.FromMinutes(330)).AddTicks(1234567);
        Assert.Equal("2024-02-29T12:34:56.1234567+05:30", Render("toToml .Values.input", value).GetValue<string>());
        Assert.Equal("2024-02-29T07:04:56.1234567Z",
            Render(".Values.input | toToml", value.UtcDateTime).GetValue<string>());
        Assert.Equal("generated = 1970-01-01T00:00:00Z\n",
            Render("dict \"generated\" .Values.input | toToml", DateTimeOffset.UnixEpoch).GetValue<string>());
        Assert.Equal("\"now\"", Render("toToml \"now\"", "").GetValue<string>());
    }

    [Fact]
    public void Render_RejectsOversizedInputBeforeDecoding()
    {
        var result = Render("fromToml .Values.input", new string(' ', 64 * 1024 + 1));
        Assert.Equal("toml: document too large", result["Error"]!.GetValue<string>());
    }

    [Fact]
    public void Render_ConversionLimitsAreStringOrMapResults()
    {
        object table = "end";
        for (var i = 0; i < 34; i++) table = new Dictionary<string, object?> { ["group"] = table };
        Assert.Equal("toml: maximum depth exceeded", Render("toToml .Values.input", table).GetValue<string>());
        Assert.Equal("toml: cannot encode array with nil element",
            Render("toToml (list 1 nil)", "").GetValue<string>());
    }

    private static JsonNode Render(string expression, object input)
    {
        var chart = new HelmChart
        {
            Name = "sample",
            Version = "1.0.0",
            ValuesYaml = "",
            Templates = { ["templates/test.yaml"] = "value: {{ " + expression + " | toJson }}\n" }
        };
        var renderer = new HelmTemplateRenderer(chart, "demo", "default",
            new Dictionary<string, object?> { ["input"] = input });
        var observed = Assert.Single(renderer.Render().Split('\n'), line => line.StartsWith("value: ", StringComparison.Ordinal));
        return JsonNode.Parse(observed["value: ".Length..])!;
    }
}
