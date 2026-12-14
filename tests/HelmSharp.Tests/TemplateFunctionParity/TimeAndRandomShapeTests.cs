using System.Globalization;
using System.Text.Json.Nodes;

namespace HelmSharp.Tests;

/// <summary>Exercise the structural checks with fixed examples even when Helm is unavailable.</summary>
public class TimeAndRandomShapeTests
{
    [Theory]
    [InlineData("randAlpha", "abcdefG", "abcde1G")]
    [InlineData("randAlphaNum", "abc123A", "abc123!")]
    [InlineData("randNumeric", "0123456", "012345６")]
    [InlineData("randAscii", " !#7Az~", " !#7Az\n")]
    public void TextChecksAlphabetAndExactLength(string function, string accepted, string rejected)
    {
        var valid = Shape(function, "alphabet");
        Assert.True(valid(JsonValue.Create(accepted)));
        Assert.False(valid(JsonValue.Create(rejected)));
        Assert.False(valid(JsonValue.Create(accepted[..^1])));
        Assert.False(valid(JsonValue.Create(accepted + accepted[0])));
        Assert.False(valid(null));
    }

    [Fact]
    public void IntegerRequiresAnIntegralValueInTheHalfOpenRange()
    {
        var valid = Shape("randInt", "half-open");
        Assert.True(valid(JsonNode.Parse("-2")));
        Assert.True(valid(JsonNode.Parse("2")));
        Assert.False(valid(JsonNode.Parse("-3")));
        Assert.False(valid(JsonNode.Parse("3")));
        Assert.False(valid(JsonNode.Parse("0.5")));
        Assert.False(valid(JsonValue.Create("1")));
    }

    [Fact]
    public void PermutationPreservesCountsEvenWhenTheOrderIsUnchanged()
    {
        var valid = Shape("shuffle", "repetitions");
        Assert.True(valid(JsonValue.Create("aBbBa!")));
        Assert.True(valid(JsonValue.Create("!aaBBb")));
        Assert.False(valid(JsonValue.Create("!aaaBb")));
        Assert.False(valid(JsonValue.Create("!aaBB")));
    }

    [Fact]
    public void TimeRequiresARecentTimestampWithAnExplicitOffset()
    {
        var valid = Shape("now", "timestamp");
        var current = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5.5));
        Assert.True(valid(JsonValue.Create(current.ToString("O", CultureInfo.InvariantCulture))));
        Assert.False(valid(JsonValue.Create("1970-01-01T00:00:00Z")));
        Assert.False(valid(JsonValue.Create(current.DateTime.ToString("O", CultureInfo.InvariantCulture))));
        Assert.False(valid(JsonValue.Create("not a timestamp")));
    }

    private static Func<JsonNode?, bool> Shape(string name, string scenario) =>
        FunctionParityManifest.Cases.Single(c => c.Function == name && c.Scenario == scenario).ValidShape!;
}
