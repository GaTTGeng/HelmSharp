namespace HelmSharp.ApiIndex;

/// <summary>
/// Publicly consumable accessibility levels for external callers.
/// </summary>
public enum ApiAccessibility
{
    Public,
    Protected,
    ProtectedInternal
}

/// <summary>
/// Semantic declaration kind for a publicly consumable type.
/// </summary>
public enum ApiTypeKind
{
    Class,
    RecordClass,
    Struct,
    RecordStruct,
    Interface,
    Enum,
    Delegate
}

/// <summary>
/// Semantic kind for a publicly consumable member.
/// </summary>
public enum ApiMemberKind
{
    EnumMember,
    Constant,
    Field,
    Constructor,
    Property,
    Indexer,
    Event,
    Method,
    Operator,
    ConversionOperator
}

/// <summary>
/// Variance modifier on a generic type parameter.
/// </summary>
public enum ApiVariance
{
    None,
    In,
    Out
}

/// <summary>
/// Normalized source file location for a declaration.
/// </summary>
public sealed record ApiSourceLocation(
    string FilePath,
    int Line);

/// <summary>
/// Generic type parameter metadata including variance and constraints.
/// </summary>
public sealed record ApiTypeParameter(
    string Name,
    ApiVariance Variance,
    IReadOnlyList<string> Constraints);

/// <summary>
/// Named XML documentation element such as a parameter or type parameter.
/// </summary>
public sealed record ApiNamedDocumentation(
    string Name,
    string Description);

/// <summary>
/// Exception XML documentation element.
/// </summary>
public sealed record ApiExceptionDocumentation(
    string TypeReference,
    string Description);

/// <summary>
/// Parsed XML documentation comments when explicitly authored on a symbol.
/// </summary>
public sealed record ApiXmlDocumentation(
    string? Summary,
    string? Remarks,
    string? Returns,
    string? Value,
    IReadOnlyList<ApiNamedDocumentation> TypeParameters,
    IReadOnlyList<ApiNamedDocumentation> Parameters,
    IReadOnlyList<ApiExceptionDocumentation> Exceptions);

/// <summary>
/// Declaration signature scoped to a subset of target frameworks when a type declaration differs by TFM.
/// </summary>
public sealed record ApiTargetSignature(
    string Signature,
    string CanonicalSignature,
    IReadOnlyList<string> TargetFrameworks);

/// <summary>
/// Semantic inventory entry for a publicly consumable member.
/// </summary>
public sealed record ApiMemberSymbol(
    string Id,
    string OwnerTypeId,
    string Name,
    ApiMemberKind Kind,
    ApiAccessibility Accessibility,
    string Signature,
    string CanonicalSignature,
    bool IsStatic,
    bool IsAbstract,
    bool IsVirtual,
    bool IsOverride,
    bool IsSealed,
    bool IsExtensionMethod,
    bool IsExplicitInterfaceImplementation,
    string? ExtendedType,
    string? OverriddenMemberId,
    string? EnumValue,
    IReadOnlyList<ApiSourceLocation> SourceLocations,
    IReadOnlyList<string> TargetFrameworks,
    ApiXmlDocumentation? XmlDocumentation);

/// <summary>
/// Semantic inventory entry for a publicly consumable type.
/// </summary>
public sealed record ApiTypeSymbol(
    string Id,
    string Namespace,
    string Name,
    string FullName,
    ApiTypeKind Kind,
    ApiAccessibility Accessibility,
    bool IsStatic,
    bool IsAbstract,
    bool IsSealed,
    bool IsReadOnly,
    bool IsRefLike,
    string Signature,
    string CanonicalSignature,
    string? BaseType,
    IReadOnlyList<string> Interfaces,
    string? EnumUnderlyingType,
    IReadOnlyList<ApiTypeParameter> TypeParameters,
    IReadOnlyList<ApiSourceLocation> SourceLocations,
    IReadOnlyList<string> TargetFrameworks,
    IReadOnlyList<ApiTargetSignature> ConditionalSignatures,
    ApiXmlDocumentation? XmlDocumentation,
    IReadOnlyList<ApiMemberSymbol> Members);

/// <summary>
/// Semantic public-symbol inventory for a single project across all analyzed target frameworks.
/// </summary>
public sealed record ApiProjectInventory(
    string ProjectName,
    string ProjectPath,
    IReadOnlyList<string> TargetFrameworks,
    IReadOnlyList<ApiTypeSymbol> Types);
