using HelmSharp.Action;

namespace HelmSharp.Tests;

public sealed class ReleaseNameGeneratorTests
{
    [Theory]
    [InlineData("charts/demo.tar.gz", null, "demo.tar-123")]
    [InlineData("charts/abcdefghijklmnopqrstu.tgz", " \t", "abcdefghijklmnopqrst-123")]
    [InlineData(".tgz", "", "-123")]
    [InlineData("", null, "-123")]
    public void Default_UsesTruncatedStemAndWholeUnixSeconds(string chart, string? template, string expected)
    {
        var clock = new Clock();
        Assert.Equal(expected, ReleaseNameGenerator.Generate(chart, template, clock));
        Assert.Equal(1, clock.Reads);
    }

    [Theory]
    [InlineData("%release-name%/%Release-Name%", "dir/web.tgz/dir/web.tgz")]
    [InlineData(" {{ .Chart.Name }} ", " {{ .Chart.Name }} ")]
    public void Template_UsesOriginalInputWithoutReadingClock(string template, string expected)
    {
        var clock = new Clock();
        Assert.Equal(expected, ReleaseNameGenerator.Generate("dir/web.tgz", template, clock));
        Assert.Equal(0, clock.Reads);
        Assert.Equal(expected, HelmClient.GenerateReleaseName("dir/web.tgz", template));
    }

    private sealed class Clock : TimeProvider
    {
        public int Reads { get; private set; }

        public override DateTimeOffset GetUtcNow()
        {
            Reads++;
            return DateTimeOffset.FromUnixTimeMilliseconds(123_999);
        }
    }
}
