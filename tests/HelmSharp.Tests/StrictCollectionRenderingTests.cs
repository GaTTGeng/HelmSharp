using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

public class StrictCollectionRenderingTests
{
    [Theory]
    [InlineData("chunk 2 (list 1 2 3 4 5)", "[[1 2] [3 4] [5]]")]
    [InlineData("list 1 2 3 4 | mustChunk 2", "[[1 2] [3 4]]")]
    [InlineData("chunk 2 (list (dict \"x\" 1) nil (list 3 4))", "[[map[x:1] <nil>] [[3 4]]]")]
    [InlineData("chunk 3 (list)", "[]")]
    [InlineData("chunk -2 (list 1)", "[[1]]")]
    [InlineData("mustChunk -2 (list 1 2 3)", "[]")]
    [InlineData("mustChunk (int \"4294967296\") (list 1 2)", "[[1 2]]")]
    [InlineData("mustFirst (list 4 5)", "4")]
    [InlineData("list false true | mustLast", "true")]
    [InlineData("mustFirst list | toJson", "null")]
    [InlineData("mustLast (list 1 nil) | toJson", "null")]
    [InlineData("mustInitial (list \"a\" \"b\" \"c\")", "[a b]")]
    [InlineData("tuple 1 nil false | mustRest", "[<nil> false]")]
    [InlineData("mustInitial (list) | toJson", "null")]
    [InlineData("mustRest (list) | kindOf", "slice")]
    [InlineData("mustRest (list 1) | toJson", "[]")]
    [InlineData("mustSlice (list) -1 3 | toJson", "null")]
    [InlineData("mustSlice (list 0 1 2) 2 2 | toJson", "[]")]
    [InlineData("mustSlice (mustSlice (list 1 2 3) 1 3) 0 1", "[2]")]
    [InlineData("mustSlice (list 0 1 2 3) \"01\" \"0x03\"", "[1 2]")]
    [InlineData("2 | mustSlice (list 0 1 2) 1", "[1]")]
    [InlineData("mustSlice (list 0 1 2) true 2.9 9", "[1]")]
    [InlineData("mustSlice (list 0 1 2) \"bad\"", "[0 1 2]")]
    [InlineData("mustChunk 2 (list 1 2 3) | mustFirst | mustLast", "2")]
    public void Render_PreservesCollectionShapeAndOperandOrder(string expression, string expected)
        => Assert.Equal(expected, Render(expression));

    [Theory]
    [InlineData("chunk 0 (list 1)", "error calling chunk: runtime error: makeslice: len out of range")]
    [InlineData("mustChunk -1 (list 1 2 3)", "error calling mustChunk: runtime error: makeslice: len out of range")]
    [InlineData("chunk 0 false", "Cannot chunk type bool")]
    [InlineData("chunk \"2\" (list)", "expected integer; found \"2\"")]
    [InlineData("mustChunk (int64 2) (list)", "wrong type for value; expected int")]
    [InlineData("mustChunk 2", "wrong number of args for mustChunk: want 2 got 1")]
    [InlineData("mustFirst (list 1) 2", "wrong number of args for mustFirst: want 1 got 2")]
    [InlineData("mustFirst (int64 2)", "Cannot find first on type int64")]
    [InlineData("mustInitial 3", "Cannot find initial on type int")]
    [InlineData("mustLast nil", "error calling mustLast: runtime error: invalid memory address")]
    [InlineData(".Values.missing | mustRest", "error calling mustRest: runtime error: invalid memory address")]
    [InlineData("nil | mustFirst", "nil is not a command")]
    [InlineData("(nil) | mustChunk 2", "nil is not a command")]
    [InlineData("mustSlice (list 1 2) (( nil ))", "nil is not a command")]
    [InlineData("mustSlice", "wrong number of args for mustSlice: want at least 1 got 0")]
    [InlineData("list 0 1 2 | mustSlice 1", "list should be type of slice or array but int")]
    [InlineData("mustSlice (list 1 2) -1", "slice index out of bounds")]
    [InlineData("mustSlice (list 1 2) 2 1", "slice index out of bounds")]
    [InlineData("mustSlice (list 1 2) 0 3", "slice index out of bounds")]
    [InlineData("mustSlice (mustSlice (list 1 2 3) 0 1) 0 3", "slice index out of bounds")]
    [InlineData("mustSlice (list 1 2) 4294967296", "slice index out of bounds")]
    [InlineData("mustSlice (list) 0 1 (fail \"evaluated\")", "evaluated")]
    public void Render_ReportsInvalidCallsWithoutClampingOrSwallowingErrors(string expression, string message)
        => Assert.Contains(message, Assert.Throws<InvalidOperationException>(() => Render(expression)).Message);

    [Fact]
    public void Render_AcceptsTypedListsAndArraysWithoutModifyingTheSource()
    {
        int[] array = [3, 1, 2];
        Assert.Equal("[[3 1] [2]]", Render("chunk 2 .Values.input", array));
        Assert.Equal("[1 2]", Render(".Values.input | mustRest", array));
        Assert.Equal("[3 1]", Render("mustInitial .Values.input", array));
        Assert.Equal("[1]", Render("mustSlice .Values.input 1 2", array));
        Assert.Equal(new[] { 3, 1, 2 }, array);
        Assert.Equal("b", Render("mustLast .Values.input", new List<string> { "a", "b" }));
    }

    [Theory]
    [InlineData("chunk 2")]
    [InlineData("mustChunk 1")]
    [InlineData("mustRest")]
    [InlineData("mustInitial")]
    [InlineData("mustSlice")]
    public void Render_RejectsOverBudgetCopiesBeforeReadingElements(string expression)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render(expression + " .Values.input", new CountOnlyList()));
        Assert.Contains("100000 element limit", error.Message);
    }

    // Simulate the length only; the backing array is empty and cannot be indexed.
    private sealed class CountOnlyList : System.Collections.ArrayList
    {
        public override int Count => 100_002;
    }

    [Fact]
    public void Render_PreservesLegacyPermissiveHelpers()
    {
        Assert.Equal("null", Render("first \"bad\" | toJson"));
        Assert.Equal("[]", Render("rest (list) | toJson"));
        Assert.Equal("[3]", Render("slice (list 1 2 3) -1 9 | toJson"));
    }

    private static string Render(string expression, object? input = null)
    {
        var chart = new HelmChart
        {
            Name = "collections", Version = "1.0.0",
            Templates = { ["templates/list.yaml"] = "observed: <{{ " + expression + " }}>" }
        };
        var values = new Dictionary<string, object?> { ["input"] = input };
        var output = new HelmTemplateRenderer(chart, "probe", "default", values).Render();
        var line = Assert.Single(output.Split('\n'), item => item.StartsWith("observed: <", StringComparison.Ordinal));
        return line.TrimEnd('\r')["observed: <".Length..^1];
    }
}
