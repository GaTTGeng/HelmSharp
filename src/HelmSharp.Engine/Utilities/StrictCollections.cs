using System.Collections;

namespace HelmSharp.Engine;

/// <summary>Sprig list helpers with error semantics distinct from the legacy permissive helpers.</summary>
internal static class StrictCollections
{
    private const int MaxCopiedItems = 100_000;

    internal static object? Evaluate(
        IReadOnlyList<string> tokens, TemplateContext context, object? pipelineValue,
        string? pipelineSource, IEvaluationContext eval)
    {
        var name = tokens[0];
        var chunk = name is "chunk" or "mustChunk";
        var count = tokens.Count - 1 + (pipelineSource is null ? 0 : 1);
        var required = chunk ? 2 : 1;
        if (pipelineSource is not null) RejectNilCommand(pipelineSource);
        if (name == "mustSlice" ? count < 1 : count != required)
        {
            var want = name == "mustSlice" ? "at least 1" : chunk ? "2" : "1";
            throw new InvalidOperationException($"wrong number of args for {name}: want {want} got {count}");
        }

        // A pipeline value, even a missing key, is always the final argument.
        object? Argument(int i)
        {
            if (i == tokens.Count) return pipelineValue;
            if (tokens[i][0] == '(') RejectNilCommand(tokens[i]);
            if (tokens[i] is "list" or "tuple") return new TemplateData.Slice();
            if (SprigFloat.IsLiteral(tokens[i])) return SequenceFunctions.Literal(tokens[i]);
            return eval.EvaluateToken(tokens[i], context);
        }

        var size = chunk ? SequenceFunctions.Integer(Argument(1), tokens[1], false, context) : 0;
        var value = Argument(required);
        // Sprig uses only the first two indices. Go evaluates the remaining
        // operands too, even for an empty list or a rejected input type.
        var start = count > required ? Argument(required + 1) : null;
        var end = count > required + 1 ? Argument(required + 2) : null;
        for (var i = required + 3; i <= count; i++) _ = Argument(i);

        if (value is null)
            throw Error(name, "runtime error: invalid memory address or nil pointer dereference");
        if (value is not IList list || value is Array { Rank: not 1 })
        {
            var source = required < tokens.Count ? tokens[required] : pipelineSource!;
            var kind = value switch
            {
                int => "int",
                long when SprigFloat.IsLiteral(source) || context.IntegerLiterals.TryGetValue(value, out _)
                    || context.WideIntCasts.TryGetValue(value, out _) => "int",
                IDictionary => "map",
                _ => TypeFunctions.KindOf(value)
            };
            throw Error(name, name switch
            {
                "chunk" or "mustChunk" => $"Cannot chunk type {kind}",
                "mustSlice" => $"list should be type of slice or array but {kind}",
                _ => $"Cannot find {name[4..].ToLowerInvariant()} on type {kind}"
            });
        }

        if (chunk) return Chunk(name, list, size);
        if (list.Count == 0)
            return name is "mustInitial" or "mustRest" ? new TemplateData.NilSlice() : null;

        return name switch
        {
            "mustFirst" => list[0],
            "mustLast" => list[^1],
            "mustInitial" => Copy(name, list, 0, list.Count - 1),
            "mustRest" => Copy(name, list, 1, list.Count),
            _ => Copy(name, list, SprigInteger.ToInt64(start), count < 3 ? list.Count : SprigInteger.ToInt64(end))
        };
    }

    // A nil argument is allowed; a pipeline stage such as (nil) is not.
    private static void RejectNilCommand(string source)
    {
        if (source.AsSpan().Trim("() \t\r\n").SequenceEqual("nil"))
            throw new InvalidOperationException("nil is not a command");
    }

    private static Segment Chunk(string name, IList list, long size)
    {
        var length = list.Count;
        var result = new Segment(name);
        // Sprig v3.3.0's negative-size arithmetic can yield no groups, or a
        // singleton for a one-element list. Never allocate from a supplied size.
        if (size < 0 && length > 1 && size <= 1L - length) return result;
        if (size < -1 && length == 1) size = 1;
        if (size <= 0) throw Error(name, "runtime error: makeslice: len out of range");
        if (length > MaxCopiedItems) throw Limit(name);

        for (var start = 0; start < length;)
        {
            var end = start + (int)Math.Min(size, length - start);
            result.Add(Copy(name, list, start, end));
            start = end;
        }
        return result;
    }

    private static Segment Copy(string name, IList list, long start, long end)
    {
        // Bound a reslice to its current view, never a backing array's capacity.
        if (start < 0 || end < start || end > list.Count)
            throw Error(name, "reflect.Value.Slice: slice index out of bounds");
        if (end - start > MaxCopiedItems) throw Limit(name);

        var result = new Segment(name);
        for (var i = (int)start; i < end; i++) result.Add(list[i]);
        return result;
    }

    private static InvalidOperationException Limit(string name) =>
        Error(name, $"exceeds the {MaxCopiedItems} element limit");

    private static InvalidOperationException Error(string name, string message) =>
        new($"error calling {name}: {message}");

    // Preserve the original element objects for index, range and JSON. Only
    // bare text output needs Go notation for nested maps, lists and nils.
    private sealed class Segment(string name) : TemplateData.Slice
    {
        public override string ToString() => new SequenceFunctions.ItemDisplay(name).Display(this, 0);
    }
}
