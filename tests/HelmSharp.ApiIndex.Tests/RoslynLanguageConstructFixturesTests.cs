namespace HelmSharp.ApiIndex.Tests;

public sealed class RoslynLanguageConstructFixturesTests
{
    [Fact]
    public void NamespacesAndAccessibility_IncludesOnlyPubliclyConsumableTypesAndMembers()
    {
        const string source = """
            public class GlobalPublicType
            {
                public int Value { get; }
            }

            namespace Sample.Alpha
            {
                public class UnsealedService
                {
                    public void PublicMethod() { }
                    protected void ProtectedMethod() { }
                    protected internal void ProtectedInternalMethod() { }
                    internal void InternalMethod() { }
                    private protected void PrivateProtectedMethod() { }
                    private void PrivateMethod() { }
                }

                public sealed class SealedService : UnsealedService
                {
                    public void SealedPublicMethod() { }
                    internal void SealedInternalMethod() { }
                    private void SealedPrivateMethod() { }
                }

                internal class InternalService
                {
                    public void ShouldNotAppear() { }
                }

                file class FileLocalService
                {
                    public void ShouldNotAppear() { }
                }
            }

            namespace Sample.Alpha.Beta
            {
                public struct ValueHolder
                {
                    public int Count { get; init; }
                    internal int HiddenCount { get; init; }
                }
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);

        Assert.Equal(
            ["GlobalPublicType", "Sample.Alpha.SealedService", "Sample.Alpha.UnsealedService", "Sample.Alpha.Beta.ValueHolder"],
            inventory.Types.Select(t => t.FullName).ToArray());

        var globalType = Assert.Single(inventory.Types, t => t.FullName == "GlobalPublicType");
        Assert.Equal(string.Empty, globalType.Namespace);

        var unsealed = Assert.Single(inventory.Types, t => t.FullName == "Sample.Alpha.UnsealedService");
        Assert.Equal(
            ["ProtectedInternalMethod", "ProtectedMethod", "PublicMethod"],
            unsealed.Members.Select(m => m.Name).ToArray());
        Assert.Equal(ApiAccessibility.ProtectedInternal, unsealed.Members.Single(m => m.Name == "ProtectedInternalMethod").Accessibility);
        Assert.Equal(ApiAccessibility.Protected, unsealed.Members.Single(m => m.Name == "ProtectedMethod").Accessibility);
        Assert.Equal(ApiAccessibility.Public, unsealed.Members.Single(m => m.Name == "PublicMethod").Accessibility);

        var sealedType = Assert.Single(inventory.Types, t => t.FullName == "Sample.Alpha.SealedService");
        Assert.Equal(["SealedPublicMethod"], sealedType.Members.Select(m => m.Name).ToArray());

        var structType = Assert.Single(inventory.Types, t => t.FullName == "Sample.Alpha.Beta.ValueHolder");
        Assert.Equal("Sample.Alpha.Beta", structType.Namespace);
        Assert.Equal(ApiTypeKind.Struct, structType.Kind);
        Assert.Equal(["Count"], structType.Members.Select(m => m.Name).ToArray());
    }

    [Fact]
    public void NestedTypes_RespectContainingTypeAccessibilityAndSealedness()
    {
        const string source = """
            namespace Sample.Nesting;

            public class OuterUnsealed
            {
                public class PublicNested
                {
                    public enum DeepEnum { First, Second }
                }

                protected class ProtectedNested
                {
                    public int Code => 1;
                }

                protected internal class ProtectedInternalNested { }
                internal class InternalNested { public int X => 1; }
                private protected class PrivateProtectedNested { public int X => 1; }
                private class PrivateNested { public int X => 1; }
            }

            public sealed class OuterSealed
            {
                public class AllowedNested { }
                internal class ExcludedNested { }
            }

            internal class InternalOuter
            {
                public class PublicInsideInternal
                {
                    public void InvisibleToExternalCallers() { }
                }
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);

        Assert.Equal(
            [
                "Sample.Nesting.OuterSealed",
                "Sample.Nesting.OuterSealed.AllowedNested",
                "Sample.Nesting.OuterUnsealed",
                "Sample.Nesting.OuterUnsealed.ProtectedInternalNested",
                "Sample.Nesting.OuterUnsealed.ProtectedNested",
                "Sample.Nesting.OuterUnsealed.PublicNested",
                "Sample.Nesting.OuterUnsealed.PublicNested.DeepEnum"
            ],
            inventory.Types.Select(t => t.FullName).ToArray());

        var deepEnum = Assert.Single(inventory.Types, t => t.FullName == "Sample.Nesting.OuterUnsealed.PublicNested.DeepEnum");
        Assert.Equal("OuterUnsealed.PublicNested.DeepEnum", deepEnum.Name);
        Assert.Equal(["First", "Second"], deepEnum.Members.Select(m => m.Name).ToArray());
    }

    [Fact]
    public void Generics_PreservesTypeParametersVarianceAndConstraints()
    {
        const string source = """
            using System;

            namespace Sample.Generics;

            public interface IMapper<in TSource, out TResult>
                where TSource : class?
                where TResult : notnull
            {
                TResult Map(TSource source);
            }

            public sealed class Repository<TKey, TEntity>
                where TKey : unmanaged, IEquatable<TKey>
                where TEntity : class, new()
            {
                public TEntity Create<TContext>(TKey key, TContext context)
                    where TContext : struct
                    => new();
            }

            public delegate TOut Transformer<in TIn, out TOut>(TIn input) where TIn : notnull;
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);

        var mapper = Assert.Single(inventory.Types, t => t.Name.StartsWith("IMapper<", StringComparison.Ordinal));
        Assert.Equal(ApiTypeKind.Interface, mapper.Kind);
        Assert.Equal("public interface IMapper<in TSource, out TResult> where TSource : class? where TResult : notnull", mapper.Signature);
        Assert.Equal(2, mapper.TypeParameters.Count);
        Assert.Equal(ApiVariance.In, mapper.TypeParameters[0].Variance);
        Assert.Equal(["class?"], mapper.TypeParameters[0].Constraints);
        Assert.Equal(ApiVariance.Out, mapper.TypeParameters[1].Variance);
        Assert.Equal(["notnull"], mapper.TypeParameters[1].Constraints);

        var repo = Assert.Single(inventory.Types, t => t.Name.StartsWith("Repository<", StringComparison.Ordinal));
        Assert.Equal(
            "public sealed class Repository<TKey, TEntity> where TKey : unmanaged, IEquatable<TKey> where TEntity : class, new()",
            repo.Signature);

        var createMethod = Assert.Single(repo.Members, m => m.Name == "Create");
        Assert.Equal(
            "public TEntity Create<TContext>(TKey key, TContext context) where TContext : struct",
            createMethod.Signature);

        var del = Assert.Single(inventory.Types, t => t.Kind == ApiTypeKind.Delegate);
        Assert.Equal("public delegate TOut Transformer<in TIn, out TOut>(TIn input) where TIn : notnull", del.Signature);
    }

    [Fact]
    public void Records_IncludesPrimaryConstructorAndPositionalPropertiesAndExcludesSynthesizedBoilerplate()
    {
        const string source = """
            namespace Sample.Records;

            public record ReleaseSummary(string Name, int Revision)
            {
                public override string ToString() => $"{Name}:{Revision}";
                public bool IsFirst => Revision == 1;
            }

            public readonly record struct ChartCoordinate(string Name, string Version);
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);

        var summary = Assert.Single(inventory.Types, t => t.Name == "ReleaseSummary");
        Assert.Equal(ApiTypeKind.RecordClass, summary.Kind);
        Assert.Equal("public record ReleaseSummary", summary.Signature);

        // Primary constructor, positional properties, explicit property, and explicit ToString override are included.
        Assert.Contains(summary.Members, m => m.Kind == ApiMemberKind.Constructor && m.Signature == "public ReleaseSummary(string Name, int Revision)");
        Assert.Contains(summary.Members, m => m.Kind == ApiMemberKind.Property && m.Name == "Name");
        Assert.Contains(summary.Members, m => m.Kind == ApiMemberKind.Property && m.Name == "Revision");
        Assert.Contains(summary.Members, m => m.Kind == ApiMemberKind.Property && m.Name == "IsFirst");
        Assert.Contains(summary.Members, m => m.Kind == ApiMemberKind.Method && m.Name == "ToString" && m.IsOverride);

        // Synthesized record boilerplate is excluded.
        Assert.DoesNotContain(summary.Members, m => m.Name is "<Clone>$" or "EqualityContract" or "PrintMembers" or "Equals" or "GetHashCode" or "Deconstruct");
        Assert.DoesNotContain(summary.Members, m => m.Kind == ApiMemberKind.Operator);

        var coord = Assert.Single(inventory.Types, t => t.Name == "ChartCoordinate");
        Assert.Equal(ApiTypeKind.RecordStruct, coord.Kind);
        Assert.True(coord.IsReadOnly);
        Assert.Equal("public readonly record struct ChartCoordinate", coord.Signature);
        Assert.Contains(coord.Members, m => m.Kind == ApiMemberKind.Constructor && m.Signature == "public ChartCoordinate(string Name, string Version)");
        Assert.Contains(coord.Members, m => m.Name == "Name");
        Assert.Contains(coord.Members, m => m.Name == "Version");
    }

    [Fact]
    public void Enums_CapturesUnderlyingTypeValuesAndExcludesSyntheticValueField()
    {
        const string source = """
            using System;

            namespace Sample.Enums;

            [Flags]
            public enum SyncFlags : byte
            {
                None = 0,
                CreateNamespace = 1,
                Atomic = 2
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);

        var syncFlags = Assert.Single(inventory.Types);
        Assert.Equal(ApiTypeKind.Enum, syncFlags.Kind);
        Assert.Equal("byte", syncFlags.EnumUnderlyingType);
        Assert.Equal("public enum SyncFlags : byte", syncFlags.Signature);

        Assert.Equal(
            ["Atomic = 2", "CreateNamespace = 1", "None = 0"],
            syncFlags.Members.Select(m => m.Signature).ToArray());

        Assert.DoesNotContain(syncFlags.Members, m => m.Name == "value__");
    }

    [Fact]
    public void Interfaces_CapturesInheritanceDefaultAndStaticAbstractMembers()
    {
        const string source = """
            using System;

            namespace Sample.Interfaces;

            public interface IBaseStore
            {
                string Scope { get; }
                event EventHandler? Changed;
            }

            public interface IVersionedStore : IBaseStore
            {
                static abstract string DefaultScope { get; }
                static virtual int MaxRetries => 3;
                string GetLabel() => Scope;
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);

        var derived = Assert.Single(inventory.Types, t => t.Name == "IVersionedStore");
        Assert.Equal(ApiTypeKind.Interface, derived.Kind);
        Assert.Equal("public interface IVersionedStore : IBaseStore", derived.Signature);
        Assert.Equal(["Sample.Interfaces.IBaseStore"], derived.Interfaces);

        Assert.Contains(derived.Members, m => m.Signature == "public static abstract string DefaultScope { get; }");
        Assert.Contains(derived.Members, m => m.Signature == "public static virtual int MaxRetries { get; }");
        Assert.Contains(derived.Members, m => m.Signature == "public string GetLabel()");
    }

    [Fact]
    public void Overloads_PreservesAllConstructorMethodGenericAndIndexerOverloads()
    {
        const string source = """
            namespace Sample.Overloads;

            public sealed class Parser
            {
                public Parser() { }
                public Parser(string source) { }

                public string this[int index] => string.Empty;
                public string this[string key] => key;

                public bool TryParse(string input, out int value) { value = 0; return false; }
                public bool TryParse(string input, ref int value, in int fallback, params string[] tags) => false;
                public T Parse<T>(string input, T? defaultValue = default) => defaultValue!;
                public string Parse(string input, bool trim = true) => input;
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);
        var parser = Assert.Single(inventory.Types);

        var ctors = parser.Members.Where(m => m.Kind == ApiMemberKind.Constructor).Select(m => m.Signature).ToArray();
        Assert.Equal(["public Parser()", "public Parser(string source)"], ctors);

        var indexers = parser.Members.Where(m => m.Kind == ApiMemberKind.Indexer).Select(m => m.Signature).ToArray();
        Assert.Equal(
            ["public string this[int index] { get; }", "public string this[string key] { get; }"],
            indexers);

        var methods = parser.Members.Where(m => m.Kind == ApiMemberKind.Method).Select(m => m.Signature).ToArray();
        Assert.Equal(
            [
                "public T Parse<T>(string input, T? defaultValue = default)",
                "public string Parse(string input, bool trim = true)",
                "public bool TryParse(string input, out int value)",
                "public bool TryParse(string input, ref int value, in int fallback, params string[] tags)"
            ],
            methods);
    }

    [Fact]
    public void Inheritance_TracksBaseTypeOverridesSealedProtectionAndExcludesInternalInterfaces()
    {
        const string source = """
            namespace Sample.Inheritance;

            public interface IPublicContract
            {
                string Tag { get; }
            }

            internal interface IInternalContract
            {
                void InternalOperation();
            }

            public abstract class PublicBase
            {
                public abstract string Describe();
                public virtual int Priority => 0;
                protected virtual void OnInitialized() { }
            }

            public class PublicDerived : PublicBase, IPublicContract, IInternalContract
            {
                public sealed override string Describe() => "derived";
                public override int Priority => 10;
                protected override void OnInitialized() { }
                public string Tag => "public";
                void IInternalContract.InternalOperation() { }
            }

            public sealed class SealedDerived : PublicBase
            {
                public override string Describe() => "sealed";
                protected override void OnInitialized() { }
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);

        Assert.DoesNotContain(inventory.Types, t => t.Name == "IInternalContract");

        var derived = Assert.Single(inventory.Types, t => t.Name == "PublicDerived");
        Assert.Equal("Sample.Inheritance.PublicBase", derived.BaseType);
        Assert.Equal(["Sample.Inheritance.IPublicContract"], derived.Interfaces);
        Assert.Equal("public class PublicDerived : PublicBase, IPublicContract", derived.Signature);

        var describe = Assert.Single(derived.Members, m => m.Name == "Describe");
        Assert.True(describe.IsOverride);
        Assert.True(describe.IsSealed);
        Assert.Equal("M:Sample.Inheritance.PublicBase.Describe", describe.OverriddenMemberId);
        Assert.Equal("public sealed override string Describe()", describe.Signature);

        // Unsealed derived class retains protected override.
        Assert.Contains(derived.Members, m => m.Name == "OnInitialized" && m.Accessibility == ApiAccessibility.Protected);
        // Explicit implementation of internal interface is excluded.
        Assert.DoesNotContain(derived.Members, m => m.Name.Contains("InternalOperation", StringComparison.Ordinal));

        // Sealed derived class excludes protected override because no external type can subclass it.
        var sealedDerived = Assert.Single(inventory.Types, t => t.Name == "SealedDerived");
        Assert.Equal(["Describe"], sealedDerived.Members.Select(m => m.Name).ToArray());
    }

    [Fact]
    public void ExtensionMethods_CapturesExtensionFlagReceiverTypeAndSignature()
    {
        const string source = """
            using System.Collections.Generic;

            namespace Sample.Extensions;

            public static class StringAndSequenceExtensions
            {
                public static bool IsBlank(this string? value) => string.IsNullOrWhiteSpace(value);
                public static IReadOnlyList<T> Materialize<T>(this IEnumerable<T> source) => new List<T>(source);
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);

        var extClass = Assert.Single(inventory.Types);
        Assert.True(extClass.IsStatic);
        Assert.Equal("public static class StringAndSequenceExtensions", extClass.Signature);

        var isBlank = Assert.Single(extClass.Members, m => m.Name == "IsBlank");
        Assert.True(isBlank.IsExtensionMethod);
        Assert.Equal("string?", isBlank.ExtendedType);
        Assert.Equal("public static bool IsBlank(this string? value)", isBlank.Signature);

        var materialize = Assert.Single(extClass.Members, m => m.Name == "Materialize");
        Assert.True(materialize.IsExtensionMethod);
        Assert.Equal("IEnumerable<T>", materialize.ExtendedType);
        Assert.Equal("public static IReadOnlyList<T> Materialize<T>(this IEnumerable<T> source)", materialize.Signature);
    }

    [Fact]
    public void PropertiesEventsAndNullability_PreservesAccessorAccessibilityAndNullableAnnotations()
    {
        const string source = """
            using System;
            using System.Collections.Generic;

            namespace Sample.Members;

            public class ObservableConfig
            {
                public required string Endpoint { get; init; }
                public string? OptionalToken { get; private set; }
                public int RetryLimit { get; protected set; }
                public Dictionary<string, IReadOnlyList<string?>?>? Headers { get; set; }
                public DateTimeOffset? LastUpdatedAt { get; internal set; }

                public event EventHandler<string?>? Updated;
                public event Action<int>? CustomEvent
                {
                    add { }
                    remove { }
                }

                public T? FindOrDefault<T>(string? key) => default;
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);
        var config = Assert.Single(inventory.Types);

        Assert.Equal(
            "public required string Endpoint { get; init; }",
            config.Members.Single(m => m.Name == "Endpoint").Signature);

        // Private setter is omitted from the publicly consumable signature.
        Assert.Equal(
            "public string? OptionalToken { get; }",
            config.Members.Single(m => m.Name == "OptionalToken").Signature);

        // Protected setter on an unsealed class is preserved.
        Assert.Equal(
            "public int RetryLimit { get; protected set; }",
            config.Members.Single(m => m.Name == "RetryLimit").Signature);

        // Internal setter is omitted.
        Assert.Equal(
            "public DateTimeOffset? LastUpdatedAt { get; }",
            config.Members.Single(m => m.Name == "LastUpdatedAt").Signature);

        // Deep nested nullable reference type annotations are preserved.
        Assert.Equal(
            "public Dictionary<string, IReadOnlyList<string?>?>? Headers { get; set; }",
            config.Members.Single(m => m.Name == "Headers").Signature);

        Assert.Equal(
            "public event EventHandler<string?>? Updated",
            config.Members.Single(m => m.Name == "Updated").Signature);

        Assert.Equal(
            "public event Action<int>? CustomEvent",
            config.Members.Single(m => m.Name == "CustomEvent").Signature);

        Assert.Equal(
            "public T? FindOrDefault<T>(string? key)",
            config.Members.Single(m => m.Name == "FindOrDefault").Signature);
    }

    [Fact]
    public void XmlDocumentation_ParsesAuthoredTagsAndLeavesMissingDocsNull()
    {
        const string source = """
            using System;

            namespace Sample.Docs;

            /// <summary>
            /// Documented service for <see cref="Execute{T}(string)"/>.
            /// </summary>
            /// <remarks>Thread-safe after construction.</remarks>
            public sealed class DocumentedService
            {
                /// <summary>Executes <paramref name="command"/>.</summary>
                /// <typeparam name="T">The result type.</typeparam>
                /// <param name="command">The command name.</param>
                /// <returns>A default <typeparamref name="T"/> value.</returns>
                /// <exception cref="ArgumentNullException">Thrown when <paramref name="command"/> is <see langword="null"/>.</exception>
                public T? Execute<T>(string command) => default;

                public void Undocumented() { }
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);
        var service = Assert.Single(inventory.Types);

        Assert.NotNull(service.XmlDocumentation);
        Assert.Equal("Documented service for Sample.Docs.DocumentedService.Execute``1(System.String).", service.XmlDocumentation!.Summary);
        Assert.Equal("Thread-safe after construction.", service.XmlDocumentation.Remarks);

        var execute = service.Members.Single(m => m.Name == "Execute");
        Assert.NotNull(execute.XmlDocumentation);
        Assert.Equal("Executes command.", execute.XmlDocumentation!.Summary);
        Assert.Equal("A default T value.", execute.XmlDocumentation.Returns);
        Assert.Equal([new ApiNamedDocumentation("T", "The result type.")], execute.XmlDocumentation.TypeParameters);
        Assert.Equal([new ApiNamedDocumentation("command", "The command name.")], execute.XmlDocumentation.Parameters);
        Assert.Equal(
            [new ApiExceptionDocumentation("System.ArgumentNullException", "Thrown when command is null.")],
            execute.XmlDocumentation.Exceptions);

        var undocumented = service.Members.Single(m => m.Name == "Undocumented");
        Assert.Null(undocumented.XmlDocumentation);
    }

    [Fact]
    public void KeywordIdentifiers_EscapesReservedKeywordsInDeclarationSignatures()
    {
        const string source = """
            namespace Sample.Keywords;

            public enum @enum
            {
                @default = 0,
                @operator = 1
            }

            public sealed class @class<@params>
            {
                public string? @namespace { get; init; }
                public void @event(string? @namespace = null, @enum @object = @enum.@default) { }
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);

        var enumType = Assert.Single(inventory.Types, t => t.Kind == ApiTypeKind.Enum);
        Assert.Equal("public enum @enum", enumType.Signature);
        Assert.Equal(
            ["@default = 0", "@operator = 1"],
            enumType.Members.Select(m => m.Signature).ToArray());

        var classType = Assert.Single(inventory.Types, t => t.Kind == ApiTypeKind.Class);
        Assert.Equal("public sealed class @class<@params>", classType.Signature);
        Assert.Equal("public string? @namespace { get; init; }", classType.Members.Single(m => m.Kind == ApiMemberKind.Property).Signature);
        Assert.Equal(
            "public void @event(string? @namespace = null, @enum @object = @enum.@default)",
            classType.Members.Single(m => m.Kind == ApiMemberKind.Method).Signature);
        Assert.Equal(
            "public void @event(string? @namespace = null, Sample.Keywords.@enum @object = Sample.Keywords.@enum.@default)",
            classType.Members.Single(m => m.Kind == ApiMemberKind.Method).CanonicalSignature);
    }

    [Fact]
    public void UnnamedEnumDefaultsAndCheckedOperators_FormatsValidCSharpSignatures()
    {
        const string source = """
            using System;

            namespace Sample.OperatorsAndEnums;

            [Flags]
            public enum RunOptions
            {
                None = 0,
                Alpha = 1,
                Beta = 2
            }

            public readonly struct Number
            {
                public int Value { get; }
                public Number(int value) => Value = value;

                public void Run(
                    RunOptions options = RunOptions.Alpha | RunOptions.Beta,
                    RunOptions negative = (RunOptions)(-1),
                    RunOptions? nullableNamed = RunOptions.Alpha,
                    RunOptions? nullableCombined = RunOptions.Alpha | RunOptions.Beta,
                    RunOptions? nullableNull = null) { }

                public static Number operator +(Number left, Number right) => new(left.Value + right.Value);
                public static Number operator checked +(Number left, Number right) => new(checked(left.Value + right.Value));
                public static Number operator -(Number value) => new(-value.Value);
                public static Number operator checked -(Number value) => new(checked(-value.Value));
                public static explicit operator short(Number value) => (short)value.Value;
                public static explicit operator checked short(Number value) => checked((short)value.Value);
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);
        var number = Assert.Single(inventory.Types, t => t.Name == "Number");

        var run = number.Members.Single(m => m.Name == "Run");
        Assert.Equal(
            "public void Run(RunOptions options = (RunOptions)3, RunOptions negative = (RunOptions)(-1), RunOptions? nullableNamed = RunOptions.Alpha, RunOptions? nullableCombined = (RunOptions)3, RunOptions? nullableNull = null)",
            run.Signature);
        Assert.Equal(
            "public void Run(Sample.OperatorsAndEnums.RunOptions options = (Sample.OperatorsAndEnums.RunOptions)3, Sample.OperatorsAndEnums.RunOptions negative = (Sample.OperatorsAndEnums.RunOptions)(-1), Sample.OperatorsAndEnums.RunOptions? nullableNamed = Sample.OperatorsAndEnums.RunOptions.Alpha, Sample.OperatorsAndEnums.RunOptions? nullableCombined = (Sample.OperatorsAndEnums.RunOptions)3, Sample.OperatorsAndEnums.RunOptions? nullableNull = null)",
            run.CanonicalSignature);

        var operators = number.Members.Where(m => m.Kind == ApiMemberKind.Operator).Select(m => m.Signature).ToArray();
        Assert.Contains("public static Number operator +(Number left, Number right)", operators);
        Assert.Contains("public static Number operator checked +(Number left, Number right)", operators);
        Assert.Contains("public static Number operator -(Number value)", operators);
        Assert.Contains("public static Number operator checked -(Number value)", operators);

        var conversions = number.Members.Where(m => m.Kind == ApiMemberKind.ConversionOperator).Select(m => m.Signature).ToArray();
        Assert.Contains("public static explicit operator short(Number value)", conversions);
        Assert.Contains("public static explicit operator checked short(Number value)", conversions);
    }

    [Fact]
    public void ExplicitStaticInterfaceImplAndNonFiniteFloatingPointConstants_FormatsValidCSharpSignatures()
    {
        const string source = """
            namespace Sample.EdgeCases;

            public interface IFactory
            {
                static abstract int Create();
                static abstract string Tag { get; }
            }

            public sealed class WidgetFactory : IFactory
            {
                public const double MaxBound = double.PositiveInfinity;
                public const float UnsetRatio = float.NaN;

                static int IFactory.Create() => 0;
                static string IFactory.Tag => "widget";

                public void Configure(
                    double upper = double.PositiveInfinity,
                    double lower = double.NegativeInfinity,
                    double fallback = double.NaN,
                    float singleUpper = float.PositiveInfinity,
                    float singleLower = float.NegativeInfinity,
                    float singleFallback = float.NaN) { }
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);
        var factory = Assert.Single(inventory.Types, t => t.Name == "WidgetFactory");

        Assert.Equal("public const double MaxBound = double.PositiveInfinity", factory.Members.Single(m => m.Name == "MaxBound").Signature);
        Assert.Equal("public const float UnsetRatio = float.NaN", factory.Members.Single(m => m.Name == "UnsetRatio").Signature);

        var create = factory.Members.Single(m => m.Name == "IFactory.Create");
        Assert.True(create.IsStatic);
        Assert.True(create.IsExplicitInterfaceImplementation);
        Assert.Equal("static int IFactory.Create()", create.Signature);
        Assert.Equal("static int Sample.EdgeCases.IFactory.Create()", create.CanonicalSignature);

        var tag = factory.Members.Single(m => m.Name == "IFactory.Tag");
        Assert.True(tag.IsStatic);
        Assert.Equal("static string IFactory.Tag { get; }", tag.Signature);

        var configure = factory.Members.Single(m => m.Name == "Configure");
        Assert.Equal(
            "public void Configure(double upper = double.PositiveInfinity, double lower = double.NegativeInfinity, double fallback = double.NaN, float singleUpper = float.PositiveInfinity, float singleLower = float.NegativeInfinity, float singleFallback = float.NaN)",
            configure.Signature);
    }

    [Fact]
    public void RefStructFields_PreservesRefAndRefReadOnlyModifiers()
    {
        const string source = """
            namespace Sample.RefFields;

            public ref struct SpanWindow
            {
                public ref int MutableRef;
                public readonly ref int ReadonlyRef;
                public ref readonly int RefReadonly;
                public readonly ref readonly int ReadonlyRefReadonly;
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);
        var window = Assert.Single(inventory.Types, t => t.Name == "SpanWindow");
        Assert.True(window.IsRefLike);
        Assert.Equal("public ref struct SpanWindow", window.Signature);

        Assert.Equal("public ref int MutableRef", window.Members.Single(m => m.Name == "MutableRef").Signature);
        Assert.Equal("public readonly ref int ReadonlyRef", window.Members.Single(m => m.Name == "ReadonlyRef").Signature);
        Assert.Equal("public ref readonly int RefReadonly", window.Members.Single(m => m.Name == "RefReadonly").Signature);
        Assert.Equal("public readonly ref readonly int ReadonlyRefReadonly", window.Members.Single(m => m.Name == "ReadonlyRefReadonly").Signature);
    }

    [Fact]
    public void FixedBuffersAndStructReadOnlyAccessors_PreservesBufferLengthAndReadOnlyModifiers()
    {
        const string source = """
            namespace Sample.StructFeatures;

            public unsafe struct PacketBuffer
            {
                private int _length;
                public fixed byte Bytes[16];

                public readonly int Length => _length;
                public readonly int this[int index] => index;
                public int MutableLength => _length;
                public int MixedAccessors
                {
                    readonly get => _length;
                    set => _length = value;
                }
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source, allowUnsafe: true);
        var packet = Assert.Single(inventory.Types, t => t.Name == "PacketBuffer");

        var bufferField = packet.Members.Single(m => m.Name == "Bytes");
        Assert.Equal("public fixed byte Bytes[16]", bufferField.Signature);
        Assert.Equal("public fixed byte Bytes[16]", bufferField.CanonicalSignature);

        Assert.Equal("public readonly int Length { get; }", packet.Members.Single(m => m.Name == "Length").Signature);
        Assert.Equal("public readonly int this[int index] { get; }", packet.Members.Single(m => m.Kind == ApiMemberKind.Indexer).Signature);
        Assert.Equal("public int MutableLength { get; }", packet.Members.Single(m => m.Name == "MutableLength").Signature);
        Assert.Equal("public int MixedAccessors { readonly get; set; }", packet.Members.Single(m => m.Name == "MixedAccessors").Signature);
    }

    [Fact]
    public void ConstructedInterfacesWithNonPublicTypeArguments_AreExcludedAlongWithExplicitImplementations()
    {
        const string source = """
            using System;
            using System.Collections.Generic;

            namespace Sample.GenericContracts;

            internal sealed class InternalState { }

            public interface IContract<T>
            {
                T GetValue();
                int Count { get; }
                event EventHandler? Changed;
            }

            public static class Outer<T>
            {
                public interface INestedContract
                {
                    void Touch();
                }
            }

            public sealed class Service :
                IContract<string>,
                IContract<InternalState>,
                IContract<Service.PrivateState>,
                IContract<InternalState[]>,
                IContract<(int, InternalState)>,
                IContract<List<InternalState>>,
                Outer<InternalState>.INestedContract
            {
                private sealed class PrivateState { }

                string IContract<string>.GetValue() => string.Empty;
                int IContract<string>.Count => 0;
                event EventHandler? IContract<string>.Changed { add { } remove { } }

                InternalState IContract<InternalState>.GetValue() => new();
                int IContract<InternalState>.Count => 0;
                event EventHandler? IContract<InternalState>.Changed { add { } remove { } }

                PrivateState IContract<PrivateState>.GetValue() => new();
                int IContract<PrivateState>.Count => 0;
                event EventHandler? IContract<PrivateState>.Changed { add { } remove { } }

                InternalState[] IContract<InternalState[]>.GetValue() => Array.Empty<InternalState>();
                int IContract<InternalState[]>.Count => 0;
                event EventHandler? IContract<InternalState[]>.Changed { add { } remove { } }

                (int, InternalState) IContract<(int, InternalState)>.GetValue() => (0, new());
                int IContract<(int, InternalState)>.Count => 0;
                event EventHandler? IContract<(int, InternalState)>.Changed { add { } remove { } }

                List<InternalState> IContract<List<InternalState>>.GetValue() => new();
                int IContract<List<InternalState>>.Count => 0;
                event EventHandler? IContract<List<InternalState>>.Changed { add { } remove { } }

                void Outer<InternalState>.INestedContract.Touch() { }
            }

            public sealed class GenericService<T> : IContract<T>
            {
                T IContract<T>.GetValue() => default!;
                int IContract<T>.Count => 0;
                event EventHandler? IContract<T>.Changed { add { } remove { } }
            }
            """;

        var inventory = FixtureCompilationHelper.BuildSingle(source);

        var service = Assert.Single(inventory.Types, t => t.Name == "Service");
        Assert.Equal("public sealed class Service : IContract<string>", service.Signature);
        Assert.Equal("public sealed class Service : Sample.GenericContracts.IContract<string>", service.CanonicalSignature);
        Assert.Equal(["Sample.GenericContracts.IContract<string>"], service.Interfaces);

        Assert.Equal(3, service.Members.Count);
        Assert.Contains(service.Members, m => m.Signature == "string IContract<string>.GetValue()");
        Assert.Contains(service.Members, m => m.Signature == "int IContract<string>.Count { get; }");
        Assert.Contains(service.Members, m => m.Signature == "event EventHandler? IContract<string>.Changed");
        Assert.DoesNotContain(service.Members, m => m.Signature.Contains("InternalState", StringComparison.Ordinal));
        Assert.DoesNotContain(service.Members, m => m.Signature.Contains("PrivateState", StringComparison.Ordinal));
        Assert.DoesNotContain(service.Members, m => m.Signature.Contains("INestedContract", StringComparison.Ordinal));

        var genericService = Assert.Single(inventory.Types, t => t.Name == "GenericService<T>");
        Assert.Equal("public sealed class GenericService<T> : IContract<T>", genericService.Signature);
        Assert.Equal(["Sample.GenericContracts.IContract<T>"], genericService.Interfaces);
        Assert.Equal(3, genericService.Members.Count);
    }
}
