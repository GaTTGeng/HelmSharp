using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class OsPathRenderingTests
{
    // Run both lexical policies on every host. No native Windows environment is needed.
    [Theory]
    [InlineData("osBase", @"charts\blue\values.yaml", @"charts\blue\values.yaml", "values.yaml")]
    [InlineData("osBase", @"C:\", @"C:\", @"\")]
    [InlineData("osBase", @"D:values.yaml", "D:values.yaml", "values.yaml")]
    [InlineData("osBase", @"\\demo\charts", @"\\demo\charts", @"\")]
    [InlineData("osClean", @"C:/charts\.\blue/../values.yaml", "C:/values.yaml", @"C:\charts\values.yaml")]
    [InlineData("osClean", "C:/../../blue", "../blue", @"C:\blue")]
    [InlineData("osClean", @"C:charts\..", @"C:charts\..", "C:.")]
    [InlineData("osClean", @"C:..\blue", @"C:..\blue", @"C:..\blue")]
    [InlineData("osClean", @"//demo/charts/../blue", "/demo/blue", @"\\demo\charts\blue")]
    [InlineData("osClean", @"//demo/charts", "/demo/charts", @"\\demo\charts")]
    [InlineData("osClean", "charts/../C:blue", "C:blue", @".\C:blue")]
    [InlineData("osClean", @"\..\blue", @"\..\blue", @"\blue")]
    [InlineData("osDir", "C:/charts/./blue", "C:/charts", @"C:\charts")]
    [InlineData("osDir", @"C:values.yaml", ".", "C:.")]
    [InlineData("osDir", @"\\demo\charts", ".", @"\\demo\charts")]
    [InlineData("osDir", @"\\demo\charts\blue", ".", @"\\demo\charts\")]
    [InlineData("osExt", @"charts.v2\values", @".v2\values", "")]
    [InlineData("osExt", @"charts\雪.yaml", ".yaml", ".yaml")]
    public void LexicalPolicies_UseTheirOwnVolumesAndSeparators(
        string function, string input, string unix, string windows)
    {
        Assert.Equal(unix, new OsPath(windows: false).Apply(function, input));
        Assert.Equal(windows, new OsPath(windows: true).Apply(function, input));
    }

    [Theory]
    [InlineData("", false, false)]
    [InlineData("/charts", true, false)]
    [InlineData(@"\charts", false, false)]
    [InlineData(@"C:charts", false, false)]
    [InlineData("C:/charts", false, true)]
    [InlineData(@"D:\charts", false, true)]
    [InlineData(@"\\demo\charts", false, true)]
    [InlineData("//demo/charts/blue", true, true)]
    public void IsAbsolute_DistinguishesWindowsRootedFromAbsolute(string path, bool unix, bool windows)
    {
        Assert.Equal(unix, new OsPath(windows: false).Apply("osIsAbs", path));
        Assert.Equal(windows, new OsPath(windows: true).Apply("osIsAbs", path));
    }

    [Theory]
    [InlineData("osBase", @"charts\blue\", @"charts\blue\", "blue")]
    [InlineData("osClean", "charts/./blue/../values", "charts/values", @"charts\values")]
    [InlineData("osDir", @"C:\charts/blue\values", @"C:\charts", @"C:\charts\blue")]
    [InlineData("osExt", @"charts.v2\values", @".v2\values", "")]
    [InlineData("osIsAbs", "/charts", "true", "false")]
    public void Render_UsesTheHostForDirectAndPipelineCalls(
        string function, string input, string unix, string windows)
    {
        var expected = OperatingSystem.IsWindows() ? windows : unix;
        Assert.Equal(expected, Render($"{function} `{input}`"));
        Assert.Equal(expected, Render($"`{input}` | {function}"));
    }

    [Theory]
    [InlineData("osBase `charts/` | quote", "\"charts\"")]
    [InlineData("base `charts/` | quote", "\"\"")]
    [InlineData("osDir `values.yaml` | quote", "\".\"")]
    [InlineData("dir `values.yaml` | quote", "\"\"")]
    [InlineData("osExt `blue.` | quote", "\".\"")]
    [InlineData("ext `blue.` | quote", "\"\"")]
    [InlineData("osClean `a/../blue` | osIsAbs", "false")]
    public void Render_LeavesExistingPathHelpersAlone(string expression, string expected) =>
        Assert.Equal(expected, Render(expression));

    [Theory]
    [InlineData("osBase", "wrong number of args for osBase: want 1 got 0")]
    [InlineData("quote osBase", "wrong number of args for osBase: want 1 got 0")]
    [InlineData("osDir osClean", "wrong number of args for osClean: want 1 got 0")]
    [InlineData("osExt 'x'", "expected string; found 'x'")]
    [InlineData("'x' | osIsAbs", "wrong type for value; expected string")]
    [InlineData("`blue` | osDir `charts`", "wrong number of args for osDir: want 1 got 2")]
    [InlineData("osClean nil", "cannot assign nil to string")]
    [InlineData(".Values.missing | osExt", "invalid value; expected string")]
    [InlineData("osIsAbs 42", "expected string")]
    public void Render_RejectsMissingExtraOrNonStringArguments(string expression, string message) =>
        Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => Render(expression)).Message);

    [Fact]
    public void Render_UnknownHelperReportsTheTemplatePath()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render("osJoin `blue`"));
        Assert.Contains("probe.yaml", error.Message);
        Assert.Contains("Helm template function 'osJoin' is not supported", error.Message);
    }

    private static string Render(string expression)
    {
        var chart = new HelmChart
        {
            Name = "path-probe", Version = "1.0.0",
            Templates = { ["templates/probe.yaml"] = "observed: {{ " + expression + " }}" }
        };
        var output = new HelmTemplateRenderer(chart, "probe", "default", new Dictionary<string, object?>()).Render();
        var line = Assert.Single(output.Split('\n'), item => item.StartsWith("observed: ", StringComparison.Ordinal));
        return line["observed: ".Length..].TrimEnd('\r');
    }
}
