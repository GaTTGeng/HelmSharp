using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class BoundedTextRenderingTests
{
    [Theory]
    [InlineData("abbrevboth 5 10 \"abcdefghijklmno\"", "...fghi...")]
    [InlineData("\"abcdefghijklmno\" | abbrevboth 99 8", "...klmno")]
    [InlineData("abbrevboth 0 6 \"雪山之巅\"", "雪...")]
    [InlineData("abbrevboth 5 8 \"雪山之巅\" | b64enc", "Li4useQuLi4=")]
    [InlineData("abbrevboth 2 6 \"abcdefghij\"", "abcdefghij")]
    [InlineData("(splitn \"::\" 2 \"red::blue::green\")._1", "blue::green")]
    [InlineData("(\"雪🙂blue\" | splitn \"\" 3)._1", "🙂")]
    [InlineData("splitn \"\" -1 \"\" | len", "0")]
    [InlineData("splitn \",\" (int \"2\") \"a,b,c\" | len", "2")]
    [InlineData("splitn \",\" 0 \"a,b\" | len", "0")]
    [InlineData("splitn \",\" -1 \",a,,b,\" | len", "5")]
    [InlineData("splitn \",\" 4294967296 \"a,b\" | len", "2")]
    public void Render_UsesBoundedStringHelpers(string expression, string expected) =>
        Assert.Contains("observed: " + expected, Render(expression));

    [Theory]
    [InlineData("abbrevboth 1", "wrong number of args for abbrevboth")]
    [InlineData("abbrevboth 1 7 5", "expected string")]
    [InlineData("splitn \",\" \"2\" \"a,b\"", "expected integer")]
    [InlineData("splitn \",\" (int64 2) \"a,b,c\"", "expected int")]
    [InlineData("true | splitn \",\" 2", "expected string")]
    [InlineData(".Values.missing | abbrevboth 0 4", "expected string")]
    public void Render_ReportsInvalidArguments(string expression, string diagnostic)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render(expression));
        Assert.Contains(diagnostic, error.Message);
    }

    [Theory]
    [InlineData("$n := 2", "(splitn \",\" $n \"a,b,c\")._1", "b,c")]
    [InlineData("$n := 2", "(splitn \",\" ($n) \"a,b,c\")._1", "b,c")]
    [InlineData("$row := dict \"n\" 2", "(splitn \",\" $row.n \"a,b,c\")._1", "b,c")]
    [InlineData("$n := int64 2", "(splitn \",\" (int $n) \"a,b,c\")._1", "b,c")]
    [InlineData("$n := 2", "eq $n (int64 $n)", "true")]
    [InlineData("$n := 2", "typeOf $n", "System.Int64")]
    public void Render_KeepsLiteralIdentityWithoutChangingNumericValues(string setup, string expression, string expected) =>
        Assert.Contains("observed: " + expected, Render(expression, setup));

    [Theory]
    [InlineData("$n := int64 2", "splitn \",\" $n \"a,b,c\"")]
    [InlineData("$n := 2 | int64", "\"a,b,c\" | splitn \",\" $n")]
    [InlineData("$n := 2", "splitn \",\" (int64 $n) \"a,b,c\"")]
    [InlineData("$n := int64 2", "splitn \",\" (index (list $n) 0) \"a,b,c\"")]
    [InlineData("$n := dict \"width\" (int64 10)", "abbrevboth 5 $n.width \"abcdefghijklmno\"")]
    [InlineData("$n := int64 5", "\"abcdefghijklmno\" | abbrevboth $n 10")]
    public void Render_RejectsComputedInt64EvenAfterAssignment(string setup, string expression)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render(expression, setup));
        Assert.Contains("expected int", error.Message);
    }

    private static string Render(string expression, string? setup = null)
    {
        var prefix = setup is null ? "" : "{{ " + setup + " }}";
        var chart = new HelmChart
        {
            Name = "text", Version = "1.0.0", ValuesYaml = "",
            Templates = { ["templates/strings.yaml"] = prefix + "observed: {{ " + expression + " }}\n" }
        };
        return new HelmTemplateRenderer(chart, "demo", "default", new Dictionary<string, object?>()).Render();
    }
}
