using HelmSharp.Action;

namespace HelmSharp.Tests;

public sealed class CommandFormatterTests
{
    [Fact]
    public void Json_UsesIndentedWebDefaultsWithNoFinalNewline()
    {
        var json = CommandFormatter.FormatJson(new { ReleaseName = "demo", Notes = "ready\n", Revision = 2 });
        var result = CommandFormatter.Ok(json);
        Assert.Equal(0, result.ExitCode);
        Assert.Empty(result.StandardError);
        Assert.Equal("""
            {
              "releaseName": "demo",
              "notes": "ready\n",
              "revision": 2
            }
            """.ReplaceLineEndings(), result.StandardOutput);
    }

    [Fact]
    public void Lint_ReportsWarningsBeforeErrorsOnTheFailingStream()
    {
        var result = CommandFormatter.Lint(["first", "second"], ["third"]);
        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.StandardOutput);
        Assert.Equal("[WARNING]\n  first\n  second\n[ERROR]\n  third\n".ReplaceLineEndings(), result.StandardError);
        Assert.Equal("[WARNING]\n  first\n".ReplaceLineEndings(), CommandFormatter.Lint(["first"], []).StandardOutput);
        Assert.Equal("Lint OK: no issues found" + Environment.NewLine, CommandFormatter.Lint([], []).StandardOutput);
    }

    [Fact]
    public void ReleaseDiagnostics_KeepTextAndDoNotAppendNewlines()
    {
        Assert.Equal("release: not found: demo", CommandFormatter.ReleaseNotFound("demo"));
        Assert.Equal("another operation is in progress for release demo", CommandFormatter.OperationInProgress("demo"));
    }
}
