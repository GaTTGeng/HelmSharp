using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace HelmSharp.ApiIndex.Tests;

internal static class FixtureCompilationHelper
{
    private static readonly Lazy<IReadOnlyList<MetadataReference>> DefaultReferences = new(CreateDefaultReferences);

    public static CSharpCompilation CreateCompilation(
        string source,
        string assemblyName = "FixtureAssembly",
        string filePath = "Fixture.cs",
        IEnumerable<string>? preprocessorSymbols = null,
        bool allowUnsafe = false)
    {
        return CreateCompilation(
            [(filePath, source)],
            assemblyName,
            preprocessorSymbols,
            allowUnsafe);
    }

    public static CSharpCompilation CreateCompilation(
        IReadOnlyList<(string FilePath, string Source)> files,
        string assemblyName = "FixtureAssembly",
        IEnumerable<string>? preprocessorSymbols = null,
        bool allowUnsafe = false)
    {
        var parseOptions = new CSharpParseOptions(
            languageVersion: LanguageVersion.Latest,
            documentationMode: DocumentationMode.Parse,
            preprocessorSymbols: preprocessorSymbols ?? Array.Empty<string>());

        var trees = files
            .Select(f => CSharpSyntaxTree.ParseText(f.Source, parseOptions, path: f.FilePath))
            .ToArray();

        var compilationOptions = new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            allowUnsafe: allowUnsafe,
            nullableContextOptions: NullableContextOptions.Enable);

        var compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            DefaultReferences.Value,
            compilationOptions);

        var errors = compilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToArray();

        Assert.True(
            errors.Length == 0,
            $"Fixture compilation '{assemblyName}' failed:{Environment.NewLine}{string.Join(Environment.NewLine, errors.Select(e => e.ToString()))}");

        return compilation;
    }

    public static ApiProjectInventory BuildSingle(
        string source,
        string filePath = "src/Fixture/Fixture.cs",
        string targetFramework = "net10.0",
        bool allowUnsafe = false)
    {
        var compilation = CreateCompilation(source, filePath: filePath, allowUnsafe: allowUnsafe);
        return RoslynApiInventoryBuilder.BuildSingle(
            "Fixture",
            "src/Fixture/Fixture.csproj",
            targetFramework,
            compilation);
    }

    public static string FindRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "HelmSharp.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate HelmSharp.sln above test output directory.");
    }

    private static IReadOnlyList<MetadataReference> CreateDefaultReferences()
    {
        var trustedAssemblies = (string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")
            ?? throw new InvalidOperationException("TRUSTED_PLATFORM_ASSEMBLIES is unavailable.");

        return trustedAssemblies
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();
    }
}
