using System.Globalization;
using Microsoft.CodeAnalysis;

namespace HelmSharp.ApiIndex;

/// <summary>
/// A Roslyn compilation paired with its target framework moniker.
/// </summary>
public sealed record TargetCompilation(
    string TargetFramework,
    Compilation Compilation);

/// <summary>
/// Builds a deterministic semantic inventory of publicly consumable symbols from one or more
/// Roslyn compilations representing target frameworks of a project.
/// </summary>
public static class RoslynApiInventoryBuilder
{
    public static ApiProjectInventory BuildSingle(
        string projectName,
        string projectPath,
        string targetFramework,
        Compilation compilation,
        string? repositoryRoot = null)
    {
        ArgumentNullException.ThrowIfNull(compilation);
        return Build(
            projectName,
            projectPath,
            [new TargetCompilation(targetFramework, compilation)],
            repositoryRoot);
    }

    public static ApiProjectInventory Build(
        string projectName,
        string projectPath,
        IReadOnlyList<TargetCompilation> compilations,
        string? repositoryRoot = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectName);
        ArgumentNullException.ThrowIfNull(projectPath);
        ArgumentNullException.ThrowIfNull(compilations);

        if (compilations.Count == 0)
        {
            throw new ArgumentException("At least one target compilation is required.", nameof(compilations));
        }

        var orderedCompilations = compilations
            .OrderBy(c => c.TargetFramework, TargetFrameworkComparer.Instance)
            .ToArray();

        var allTfms = orderedCompilations
            .Select(c => c.TargetFramework)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(t => t, TargetFrameworkComparer.Instance)
            .ToArray();

        var mergedTypes = new Dictionary<string, MutableTypeBuilder>(StringComparer.Ordinal);

        foreach (var target in orderedCompilations)
        {
            var extracted = ExtractTypesFromCompilation(target.Compilation, target.TargetFramework, repositoryRoot);
            foreach (var type in extracted)
            {
                if (!mergedTypes.TryGetValue(type.Id, out var builder))
                {
                    builder = new MutableTypeBuilder(type);
                    mergedTypes[type.Id] = builder;
                }
                else
                {
                    builder.Merge(type);
                }
            }
        }

        var normalizedProjectPath = NormalizePath(projectPath, repositoryRoot);

        var finalTypes = mergedTypes.Values
            .Select(b => b.Build())
            .OrderBy(t => t.Namespace, StringComparer.Ordinal)
            .ThenBy(t => t.FullName, StringComparer.Ordinal)
            .ThenBy(t => t.Id, StringComparer.Ordinal)
            .ToArray();

        return new ApiProjectInventory(
            projectName,
            normalizedProjectPath,
            allTfms,
            finalTypes);
    }

    private static List<ApiTypeSymbol> ExtractTypesFromCompilation(
        Compilation compilation,
        string targetFramework,
        string? repositoryRoot)
    {
        var results = new List<ApiTypeSymbol>();
        CollectNamespaceTypes(compilation.Assembly.GlobalNamespace, targetFramework, repositoryRoot, results);
        return results;
    }

    private static void CollectNamespaceTypes(
        INamespaceSymbol ns,
        string targetFramework,
        string? repositoryRoot,
        List<ApiTypeSymbol> results)
    {
        foreach (var type in ns.GetTypeMembers())
        {
            CollectTypeRecursive(type, targetFramework, repositoryRoot, results);
        }

        foreach (var childNs in ns.GetNamespaceMembers())
        {
            CollectNamespaceTypes(childNs, targetFramework, repositoryRoot, results);
        }
    }

    private static void CollectTypeRecursive(
        INamedTypeSymbol type,
        string targetFramework,
        string? repositoryRoot,
        List<ApiTypeSymbol> results)
    {
        var accessibility = ResolvePubliclyConsumableTypeAccessibility(type);
        if (accessibility is null)
        {
            return;
        }

        results.Add(BuildTypeSymbol(type, accessibility.Value, targetFramework, repositoryRoot));

        foreach (var nested in type.GetTypeMembers())
        {
            CollectTypeRecursive(nested, targetFramework, repositoryRoot, results);
        }
    }

    private static ApiTypeSymbol BuildTypeSymbol(
        INamedTypeSymbol type,
        ApiAccessibility accessibility,
        string targetFramework,
        string? repositoryRoot)
    {
        var kind = ResolveTypeKind(type);
        var id = GetSymbolId(type);
        var ns = type.ContainingNamespace is { IsGlobalNamespace: false }
            ? type.ContainingNamespace.ToDisplayString()
            : string.Empty;

        var nestedName = RoslynSymbolFormatter.FormatNestedTypeName(type);
        var fullName = string.IsNullOrEmpty(ns) ? nestedName : $"{ns}.{nestedName}";

        var (baseTypeQualified, baseTypeShort) = ResolvePublicBaseType(type, kind);
        var publicInterfaces = type.AllInterfaces
            .Where(IsPubliclyAccessibleType)
            .OrderBy(i => RoslynSymbolFormatter.FormatQualifiedTypeReference(i), StringComparer.Ordinal)
            .ToArray();

        var interfacesQualified = publicInterfaces
            .Select(RoslynSymbolFormatter.FormatQualifiedTypeReference)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var directPublicInterfaces = type.Interfaces
            .Where(IsPubliclyAccessibleType)
            .Where(i => !(type.IsRecord && IsSelfEquatableInterface(i, type)))
            .ToArray();

        var directPublicInterfacesShort = directPublicInterfaces
            .Select(i => RoslynSymbolFormatter.FormatTypeReference(i))
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();

        var directPublicInterfacesQualified = directPublicInterfaces
            .Select(RoslynSymbolFormatter.FormatQualifiedTypeReference)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();

        var enumUnderlyingType = kind == ApiTypeKind.Enum && type.EnumUnderlyingType is not null
            ? RoslynSymbolFormatter.FormatTypeReference(type.EnumUnderlyingType)
            : null;

        var signature = RoslynSymbolFormatter.FormatTypeSignature(
            type,
            kind,
            accessibility,
            baseTypeShort,
            directPublicInterfacesShort,
            enumUnderlyingType,
            RoslynSymbolFormatter.ShortTypeFormat);

        var canonicalSignature = RoslynSymbolFormatter.FormatTypeSignature(
            type,
            kind,
            accessibility,
            baseTypeQualified,
            directPublicInterfacesQualified,
            enumUnderlyingType,
            RoslynSymbolFormatter.QualifiedTypeFormat);

        var members = ExtractMembers(type, id, kind, targetFramework, repositoryRoot);

        return new ApiTypeSymbol(
            Id: id,
            Namespace: ns,
            Name: nestedName,
            FullName: fullName,
            Kind: kind,
            Accessibility: accessibility,
            IsStatic: type.IsStatic,
            IsAbstract: type.IsAbstract && kind is ApiTypeKind.Class or ApiTypeKind.RecordClass,
            IsSealed: type.IsSealed && kind is ApiTypeKind.Class or ApiTypeKind.RecordClass,
            IsReadOnly: type.IsReadOnly && kind is ApiTypeKind.Struct or ApiTypeKind.RecordStruct,
            IsRefLike: type.IsRefLikeType,
            Signature: signature,
            CanonicalSignature: canonicalSignature,
            BaseType: baseTypeQualified,
            Interfaces: interfacesQualified,
            EnumUnderlyingType: enumUnderlyingType,
            TypeParameters: RoslynSymbolFormatter.ExtractTypeParameters(type.TypeParameters),
            SourceLocations: ExtractSourceLocations(type, repositoryRoot),
            TargetFrameworks: [targetFramework],
            ConditionalSignatures: Array.Empty<ApiTargetSignature>(),
            XmlDocumentation: XmlDocumentationParser.Parse(type),
            Members: members);
    }

    private static IReadOnlyList<ApiMemberSymbol> ExtractMembers(
        INamedTypeSymbol type,
        string ownerTypeId,
        ApiTypeKind typeKind,
        string targetFramework,
        string? repositoryRoot)
    {
        if (typeKind == ApiTypeKind.Delegate)
        {
            return Array.Empty<ApiMemberSymbol>();
        }

        var members = new List<ApiMemberSymbol>();
        var overriddenSymbols = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var seenKeys = new HashSet<(string Id, string CanonicalSignature)>();

        CollectMembersFromType(
            sourceType: type,
            owningType: type,
            ownerTypeId: ownerTypeId,
            includeConstructors: true,
            targetFramework: targetFramework,
            repositoryRoot: repositoryRoot,
            members: members,
            overriddenSymbols: overriddenSymbols,
            seenKeys: seenKeys);

        // If a public class derives from an internal base class in the same assembly,
        // surface publicly consumable non-constructor members from that internal base chain
        // so external callers' actual consumable surface is preserved without exposing the internal base type.
        if (typeKind is ApiTypeKind.Class or ApiTypeKind.RecordClass)
        {
            var currentBase = type.BaseType;
            while (currentBase is not null &&
                   currentBase.SpecialType != SpecialType.System_Object &&
                   currentBase.SpecialType != SpecialType.System_ValueType &&
                   SymbolEqualityComparer.Default.Equals(currentBase.ContainingAssembly, type.ContainingAssembly) &&
                   !IsPubliclyAccessibleType(currentBase))
            {
                CollectMembersFromType(
                    sourceType: currentBase,
                    owningType: type,
                    ownerTypeId: ownerTypeId,
                    includeConstructors: false,
                    targetFramework: targetFramework,
                    repositoryRoot: repositoryRoot,
                    members: members,
                    overriddenSymbols: overriddenSymbols,
                    seenKeys: seenKeys);

                currentBase = currentBase.BaseType;
            }
        }

        return members
            .OrderBy(m => m.Kind)
            .ThenBy(m => m.Name, StringComparer.Ordinal)
            .ThenBy(m => m.Signature, StringComparer.Ordinal)
            .ThenBy(m => m.CanonicalSignature, StringComparer.Ordinal)
            .ThenBy(m => m.Id, StringComparer.Ordinal)
            .ToArray();
    }

    private static void CollectMembersFromType(
        INamedTypeSymbol sourceType,
        INamedTypeSymbol owningType,
        string ownerTypeId,
        bool includeConstructors,
        string targetFramework,
        string? repositoryRoot,
        List<ApiMemberSymbol> members,
        HashSet<ISymbol> overriddenSymbols,
        HashSet<(string Id, string CanonicalSignature)> seenKeys)
    {
        foreach (var member in sourceType.GetMembers())
        {
            if (member is INamedTypeSymbol)
            {
                continue;
            }

            if (member.IsImplicitlyDeclared)
            {
                continue;
            }

            if (overriddenSymbols.Contains(member))
            {
                continue;
            }

            ApiMemberSymbol? apiMember = member switch
            {
                IFieldSymbol field => TryBuildFieldMember(field, sourceType, owningType, ownerTypeId, targetFramework, repositoryRoot),
                IPropertySymbol prop => TryBuildPropertyMember(prop, owningType, ownerTypeId, targetFramework, repositoryRoot, overriddenSymbols),
                IEventSymbol evt => TryBuildEventMember(evt, owningType, ownerTypeId, targetFramework, repositoryRoot, overriddenSymbols),
                IMethodSymbol method => TryBuildMethodMember(method, owningType, ownerTypeId, includeConstructors, targetFramework, repositoryRoot, overriddenSymbols),
                _ => null
            };

            if (apiMember is not null && seenKeys.Add((apiMember.Id, apiMember.CanonicalSignature)))
            {
                members.Add(apiMember);
            }
        }
    }

    private static ApiMemberSymbol? TryBuildFieldMember(
        IFieldSymbol field,
        INamedTypeSymbol sourceType,
        INamedTypeSymbol owningType,
        string ownerTypeId,
        string targetFramework,
        string? repositoryRoot)
    {
        if (!field.CanBeReferencedByName)
        {
            return null;
        }

        if (sourceType.TypeKind == TypeKind.Enum)
        {
            if (!field.HasConstantValue)
            {
                return null;
            }

            var enumSig = RoslynSymbolFormatter.FormatEnumMemberSignature(field);
            return new ApiMemberSymbol(
                Id: GetSymbolId(field),
                OwnerTypeId: ownerTypeId,
                Name: field.Name,
                Kind: ApiMemberKind.EnumMember,
                Accessibility: ApiAccessibility.Public,
                Signature: enumSig,
                CanonicalSignature: enumSig,
                IsStatic: true,
                IsAbstract: false,
                IsVirtual: false,
                IsOverride: false,
                IsSealed: false,
                IsExtensionMethod: false,
                IsExplicitInterfaceImplementation: false,
                ExtendedType: null,
                OverriddenMemberId: null,
                EnumValue: Convert.ToString(field.ConstantValue, CultureInfo.InvariantCulture),
                SourceLocations: ExtractSourceLocations(field, repositoryRoot),
                TargetFrameworks: [targetFramework],
                XmlDocumentation: XmlDocumentationParser.Parse(field));
        }

        var accessibility = ResolvePubliclyConsumableMemberAccessibility(field, owningType);
        if (accessibility is null)
        {
            return null;
        }

        return new ApiMemberSymbol(
            Id: GetSymbolId(field),
            OwnerTypeId: ownerTypeId,
            Name: field.Name,
            Kind: field.IsConst ? ApiMemberKind.Constant : ApiMemberKind.Field,
            Accessibility: accessibility.Value,
            Signature: RoslynSymbolFormatter.FormatFieldSignature(field, accessibility.Value, RoslynSymbolFormatter.ShortTypeFormat),
            CanonicalSignature: RoslynSymbolFormatter.FormatFieldSignature(field, accessibility.Value, RoslynSymbolFormatter.QualifiedTypeFormat),
            IsStatic: field.IsStatic || field.IsConst,
            IsAbstract: false,
            IsVirtual: false,
            IsOverride: false,
            IsSealed: false,
            IsExtensionMethod: false,
            IsExplicitInterfaceImplementation: false,
            ExtendedType: null,
            OverriddenMemberId: null,
            EnumValue: null,
            SourceLocations: ExtractSourceLocations(field, repositoryRoot),
            TargetFrameworks: [targetFramework],
            XmlDocumentation: XmlDocumentationParser.Parse(field));
    }

    private static ApiMemberSymbol? TryBuildPropertyMember(
        IPropertySymbol property,
        INamedTypeSymbol owningType,
        string ownerTypeId,
        string targetFramework,
        string? repositoryRoot,
        HashSet<ISymbol> overriddenSymbols)
    {
        var isExplicit = property.ExplicitInterfaceImplementations.Length > 0;
        ApiAccessibility accessibility;

        if (isExplicit)
        {
            if (!property.ExplicitInterfaceImplementations.Any(i => IsPubliclyAccessibleType(i.ContainingType)))
            {
                return null;
            }

            accessibility = ApiAccessibility.Public;
        }
        else
        {
            var resolved = ResolvePubliclyConsumableMemberAccessibility(property, owningType);
            if (resolved is null)
            {
                return null;
            }

            // Ensure at least one accessor is publicly consumable.
            var hasConsumableGetter = property.GetMethod is not null &&
                ResolvePubliclyConsumableMemberAccessibility(property.GetMethod, owningType) is not null;
            var hasConsumableSetter = property.SetMethod is not null &&
                ResolvePubliclyConsumableMemberAccessibility(property.SetMethod, owningType) is not null;

            if (!hasConsumableGetter && !hasConsumableSetter)
            {
                return null;
            }

            accessibility = resolved.Value;
        }

        if (property.OverriddenProperty is not null)
        {
            overriddenSymbols.Add(property.OverriddenProperty);
        }

        var name = property.IsIndexer
            ? "this[]"
            : isExplicit
                ? $"{RoslynSymbolFormatter.FormatTypeReference(property.ExplicitInterfaceImplementations[0].ContainingType)}.{property.ExplicitInterfaceImplementations[0].Name}"
                : property.Name;

        var signature = RoslynSymbolFormatter.FormatPropertySignature(
            property,
            owningType,
            accessibility,
            ResolvePubliclyConsumableMemberAccessibility,
            RoslynSymbolFormatter.ShortTypeFormat);

        var canonicalSignature = RoslynSymbolFormatter.FormatPropertySignature(
            property,
            owningType,
            accessibility,
            ResolvePubliclyConsumableMemberAccessibility,
            RoslynSymbolFormatter.QualifiedTypeFormat,
            includeInterfaceImplementationModifiers: true);

        return new ApiMemberSymbol(
            Id: GetSymbolId(property),
            OwnerTypeId: ownerTypeId,
            Name: name,
            Kind: property.IsIndexer ? ApiMemberKind.Indexer : ApiMemberKind.Property,
            Accessibility: accessibility,
            Signature: signature,
            CanonicalSignature: canonicalSignature,
            IsStatic: property.IsStatic,
            IsAbstract: property.IsAbstract,
            IsVirtual: property.IsVirtual,
            IsOverride: property.IsOverride,
            IsSealed: property.IsSealed,
            IsExtensionMethod: false,
            IsExplicitInterfaceImplementation: isExplicit,
            ExtendedType: null,
            OverriddenMemberId: property.OverriddenProperty is not null ? GetSymbolId(property.OverriddenProperty) : null,
            EnumValue: null,
            SourceLocations: ExtractSourceLocations(property, repositoryRoot),
            TargetFrameworks: [targetFramework],
            XmlDocumentation: XmlDocumentationParser.Parse(property));
    }

    private static ApiMemberSymbol? TryBuildEventMember(
        IEventSymbol evt,
        INamedTypeSymbol owningType,
        string ownerTypeId,
        string targetFramework,
        string? repositoryRoot,
        HashSet<ISymbol> overriddenSymbols)
    {
        var isExplicit = evt.ExplicitInterfaceImplementations.Length > 0;
        ApiAccessibility accessibility;

        if (isExplicit)
        {
            if (!evt.ExplicitInterfaceImplementations.Any(i => IsPubliclyAccessibleType(i.ContainingType)))
            {
                return null;
            }

            accessibility = ApiAccessibility.Public;
        }
        else
        {
            var resolved = ResolvePubliclyConsumableMemberAccessibility(evt, owningType);
            if (resolved is null)
            {
                return null;
            }

            accessibility = resolved.Value;
        }

        if (evt.OverriddenEvent is not null)
        {
            overriddenSymbols.Add(evt.OverriddenEvent);
        }

        var name = isExplicit
            ? $"{RoslynSymbolFormatter.FormatTypeReference(evt.ExplicitInterfaceImplementations[0].ContainingType)}.{evt.ExplicitInterfaceImplementations[0].Name}"
            : evt.Name;

        return new ApiMemberSymbol(
            Id: GetSymbolId(evt),
            OwnerTypeId: ownerTypeId,
            Name: name,
            Kind: ApiMemberKind.Event,
            Accessibility: accessibility,
            Signature: RoslynSymbolFormatter.FormatEventSignature(evt, owningType, accessibility, RoslynSymbolFormatter.ShortTypeFormat),
            CanonicalSignature: RoslynSymbolFormatter.FormatEventSignature(evt, owningType, accessibility, RoslynSymbolFormatter.QualifiedTypeFormat, includeInterfaceImplementationModifiers: true),
            IsStatic: evt.IsStatic,
            IsAbstract: evt.IsAbstract,
            IsVirtual: evt.IsVirtual,
            IsOverride: evt.IsOverride,
            IsSealed: evt.IsSealed,
            IsExtensionMethod: false,
            IsExplicitInterfaceImplementation: isExplicit,
            ExtendedType: null,
            OverriddenMemberId: evt.OverriddenEvent is not null ? GetSymbolId(evt.OverriddenEvent) : null,
            EnumValue: null,
            SourceLocations: ExtractSourceLocations(evt, repositoryRoot),
            TargetFrameworks: [targetFramework],
            XmlDocumentation: XmlDocumentationParser.Parse(evt));
    }

    private static ApiMemberSymbol? TryBuildMethodMember(
        IMethodSymbol method,
        INamedTypeSymbol owningType,
        string ownerTypeId,
        bool includeConstructors,
        string targetFramework,
        string? repositoryRoot,
        HashSet<ISymbol> overriddenSymbols)
    {
        if (method.AssociatedSymbol is not null)
        {
            return null;
        }

        var kind = method.MethodKind switch
        {
            MethodKind.Constructor => includeConstructors ? (ApiMemberKind?)ApiMemberKind.Constructor : null,
            MethodKind.Ordinary => ApiMemberKind.Method,
            MethodKind.UserDefinedOperator => ApiMemberKind.Operator,
            MethodKind.Conversion => ApiMemberKind.ConversionOperator,
            MethodKind.ExplicitInterfaceImplementation => ApiMemberKind.Method,
            _ => null
        };

        if (kind is null)
        {
            return null;
        }

        var isExplicit = method.ExplicitInterfaceImplementations.Length > 0;
        ApiAccessibility accessibility;

        if (isExplicit)
        {
            if (!method.ExplicitInterfaceImplementations.Any(i => IsPubliclyAccessibleType(i.ContainingType)))
            {
                return null;
            }

            accessibility = ApiAccessibility.Public;
        }
        else
        {
            var resolved = ResolvePubliclyConsumableMemberAccessibility(method, owningType);
            if (resolved is null)
            {
                return null;
            }

            accessibility = resolved.Value;
        }

        if (method.OverriddenMethod is not null)
        {
            overriddenSymbols.Add(method.OverriddenMethod);
        }

        var name = method.MethodKind switch
        {
            MethodKind.Constructor => owningType.Name,
            MethodKind.UserDefinedOperator or MethodKind.Conversion => RoslynSymbolFormatter.FormatOperatorDisplayName(method),
            _ when isExplicit => $"{RoslynSymbolFormatter.FormatTypeReference(method.ExplicitInterfaceImplementations[0].ContainingType)}.{method.ExplicitInterfaceImplementations[0].Name}",
            _ => method.Name
        };

        var extendedType = method.IsExtensionMethod && method.Parameters.Length > 0
            ? RoslynSymbolFormatter.FormatTypeReference(method.Parameters[0].Type)
            : null;

        return new ApiMemberSymbol(
            Id: GetSymbolId(method),
            OwnerTypeId: ownerTypeId,
            Name: name,
            Kind: kind.Value,
            Accessibility: accessibility,
            Signature: RoslynSymbolFormatter.FormatMethodSignature(method, owningType, accessibility, RoslynSymbolFormatter.ShortTypeFormat),
            CanonicalSignature: RoslynSymbolFormatter.FormatMethodSignature(method, owningType, accessibility, RoslynSymbolFormatter.QualifiedTypeFormat, includeInterfaceImplementationModifiers: true),
            IsStatic: method.IsStatic,
            IsAbstract: method.IsAbstract,
            IsVirtual: method.IsVirtual,
            IsOverride: method.IsOverride,
            IsSealed: method.IsSealed,
            IsExtensionMethod: method.IsExtensionMethod,
            IsExplicitInterfaceImplementation: isExplicit,
            ExtendedType: extendedType,
            OverriddenMemberId: method.OverriddenMethod is not null ? GetSymbolId(method.OverriddenMethod) : null,
            EnumValue: null,
            SourceLocations: ExtractSourceLocations(method, repositoryRoot),
            TargetFrameworks: [targetFramework],
            XmlDocumentation: XmlDocumentationParser.Parse(method));
    }

    private static ApiAccessibility? ResolvePubliclyConsumableTypeAccessibility(INamedTypeSymbol type)
    {
        if (type.IsFileLocal)
        {
            return null;
        }

        if (type.ContainingType is null)
        {
            return type.DeclaredAccessibility == Accessibility.Public
                ? ApiAccessibility.Public
                : null;
        }

        if (ResolvePubliclyConsumableTypeAccessibility(type.ContainingType) is null)
        {
            return null;
        }

        return ResolveMemberAccessibilityForOwner(type.DeclaredAccessibility, type.ContainingType);
    }

    private static ApiAccessibility? ResolvePubliclyConsumableMemberAccessibility(ISymbol member, INamedTypeSymbol owningType)
    {
        return ResolveMemberAccessibilityForOwner(member.DeclaredAccessibility, owningType);
    }

    private static ApiAccessibility? ResolveMemberAccessibilityForOwner(Accessibility declaredAccessibility, INamedTypeSymbol owningType)
    {
        var canBeSubclassedExternally =
            owningType.TypeKind == TypeKind.Interface ||
            (owningType.TypeKind == TypeKind.Class && !owningType.IsSealed && !owningType.IsStatic);

        return declaredAccessibility switch
        {
            Accessibility.Public => ApiAccessibility.Public,
            Accessibility.Protected when canBeSubclassedExternally => ApiAccessibility.Protected,
            Accessibility.ProtectedOrInternal when canBeSubclassedExternally => ApiAccessibility.ProtectedInternal,
            _ => null
        };
    }

    private static bool IsPubliclyAccessibleType(ITypeSymbol type)
    {
        return IsPubliclyAccessibleType(type, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));
    }

    private static bool IsPubliclyAccessibleType(ITypeSymbol type, HashSet<ITypeSymbol> visited)
    {
        if (!visited.Add(type))
        {
            return true;
        }

        return type switch
        {
            IErrorTypeSymbol => false,
            ITypeParameterSymbol or IDynamicTypeSymbol => true,
            IArrayTypeSymbol arrayType => IsPubliclyAccessibleType(arrayType.ElementType, visited),
            IPointerTypeSymbol pointerType => IsPubliclyAccessibleType(pointerType.PointedAtType, visited),
            IFunctionPointerTypeSymbol functionPointerType =>
                IsPubliclyAccessibleType(functionPointerType.Signature.ReturnType, visited) &&
                functionPointerType.Signature.Parameters.All(p => IsPubliclyAccessibleType(p.Type, visited)),
            INamedTypeSymbol namedType => IsPubliclyAccessibleNamedType(namedType, visited),
            _ => false
        };
    }

    private static bool IsPubliclyAccessibleNamedType(INamedTypeSymbol type, HashSet<ITypeSymbol> visited)
    {
        if (type.IsFileLocal)
        {
            return false;
        }

        var current = type;
        while (current is not null)
        {
            if (current.IsFileLocal)
            {
                return false;
            }

            if (current.ContainingType is null)
            {
                if (current.DeclaredAccessibility != Accessibility.Public)
                {
                    return false;
                }
            }
            else if (ResolveMemberAccessibilityForOwner(current.DeclaredAccessibility, current.ContainingType) is null)
            {
                return false;
            }

            foreach (var typeArgument in current.TypeArguments)
            {
                if (!IsPubliclyAccessibleType(typeArgument, visited))
                {
                    return false;
                }
            }

            current = current.ContainingType;
        }

        return true;
    }

    private static ApiTypeKind ResolveTypeKind(INamedTypeSymbol type)
    {
        return type.TypeKind switch
        {
            TypeKind.Class => type.IsRecord ? ApiTypeKind.RecordClass : ApiTypeKind.Class,
            TypeKind.Struct => type.IsRecord ? ApiTypeKind.RecordStruct : ApiTypeKind.Struct,
            TypeKind.Interface => ApiTypeKind.Interface,
            TypeKind.Enum => ApiTypeKind.Enum,
            TypeKind.Delegate => ApiTypeKind.Delegate,
            _ => ApiTypeKind.Class
        };
    }

    private static (string? Qualified, string? Short) ResolvePublicBaseType(INamedTypeSymbol type, ApiTypeKind kind)
    {
        if (kind is not (ApiTypeKind.Class or ApiTypeKind.RecordClass))
        {
            return (null, null);
        }

        var current = type.BaseType;
        while (current is not null &&
               current.SpecialType != SpecialType.System_Object &&
               current.SpecialType != SpecialType.System_ValueType)
        {
            if (IsPubliclyAccessibleType(current))
            {
                return (
                    RoslynSymbolFormatter.FormatQualifiedTypeReference(current),
                    RoslynSymbolFormatter.FormatTypeReference(current));
            }

            current = current.BaseType;
        }

        return (null, null);
    }

    private static bool IsSelfEquatableInterface(INamedTypeSymbol iface, INamedTypeSymbol type)
    {
        return iface.Name == "IEquatable" &&
               iface.ContainingNamespace?.ToDisplayString() == "System" &&
               iface.TypeArguments.Length == 1 &&
               SymbolEqualityComparer.Default.Equals(iface.TypeArguments[0], type);
    }

    private static IReadOnlyList<ApiSourceLocation> ExtractSourceLocations(ISymbol symbol, string? repositoryRoot)
    {
        var locations = new List<ApiSourceLocation>();
        foreach (var location in symbol.Locations)
        {
            if (!location.IsInSource)
            {
                continue;
            }

            var lineSpan = location.GetLineSpan();
            var path = lineSpan.Path;
            if (string.IsNullOrWhiteSpace(path))
            {
                path = location.SourceTree?.FilePath ?? string.Empty;
            }

            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            var normalizedPath = NormalizePath(path, repositoryRoot);
            var line = lineSpan.StartLinePosition.Line + 1;
            locations.Add(new ApiSourceLocation(normalizedPath, line));
        }

        return locations
            .Distinct()
            .OrderBy(l => l.FilePath, StringComparer.Ordinal)
            .ThenBy(l => l.Line)
            .ToArray();
    }

    private static string NormalizePath(string path, string? repositoryRoot)
    {
        if (!string.IsNullOrWhiteSpace(repositoryRoot) && Path.IsPathRooted(path))
        {
            var fullRoot = Path.GetFullPath(repositoryRoot);
            var fullRootWithSeparator = Path.EndsInDirectorySeparator(fullRoot)
                ? fullRoot
                : fullRoot + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(path);
            if (fullPath.StartsWith(fullRootWithSeparator, StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetRelativePath(fullRoot, fullPath).Replace('\\', '/');
            }
        }

        return path.Replace('\\', '/');
    }

    private static string GetSymbolId(ISymbol symbol)
    {
        return symbol.GetDocumentationCommentId()
               ?? symbol.ToDisplayString(RoslynSymbolFormatter.QualifiedTypeFormat);
    }

    private sealed class MutableTypeBuilder
    {
        private ApiTypeSymbol _latest;
        private readonly HashSet<string> _targetFrameworks = new(StringComparer.Ordinal);
        private readonly HashSet<string> _interfaces = new(StringComparer.Ordinal);
        private readonly HashSet<ApiSourceLocation> _sourceLocations = new();
        private readonly Dictionary<string, (string DisplaySignature, HashSet<string> Tfms)> _signaturesByCanonical = new(StringComparer.Ordinal);
        private readonly Dictionary<(string Id, string CanonicalSignature), MutableMemberBuilder> _members = new();
        private ApiXmlDocumentation? _xmlDocumentation;

        public MutableTypeBuilder(ApiTypeSymbol initial)
        {
            _latest = initial;
            _xmlDocumentation = initial.XmlDocumentation;
            Merge(initial);
        }

        public void Merge(ApiTypeSymbol candidate)
        {
            _latest = candidate;
            if (candidate.XmlDocumentation is not null)
            {
                _xmlDocumentation = candidate.XmlDocumentation;
            }

            foreach (var tfm in candidate.TargetFrameworks)
            {
                _targetFrameworks.Add(tfm);
                if (!_signaturesByCanonical.TryGetValue(candidate.CanonicalSignature, out var entry))
                {
                    entry = (candidate.Signature, new HashSet<string>(StringComparer.Ordinal));
                    _signaturesByCanonical[candidate.CanonicalSignature] = entry;
                }

                entry.Tfms.Add(tfm);
            }

            foreach (var iface in candidate.Interfaces)
            {
                _interfaces.Add(iface);
            }

            foreach (var loc in candidate.SourceLocations)
            {
                _sourceLocations.Add(loc);
            }

            foreach (var member in candidate.Members)
            {
                var key = (member.Id, member.CanonicalSignature);
                if (!_members.TryGetValue(key, out var memberBuilder))
                {
                    memberBuilder = new MutableMemberBuilder(member);
                    _members[key] = memberBuilder;
                }
                else
                {
                    memberBuilder.Merge(member);
                }
            }
        }

        public ApiTypeSymbol Build()
        {
            var orderedTfms = _targetFrameworks
                .OrderBy(t => t, TargetFrameworkComparer.Instance)
                .ToArray();

            var orderedInterfaces = _interfaces
                .OrderBy(i => i, StringComparer.Ordinal)
                .ToArray();

            var orderedLocations = _sourceLocations
                .OrderBy(l => l.FilePath, StringComparer.Ordinal)
                .ThenBy(l => l.Line)
                .ToArray();

            IReadOnlyList<ApiTargetSignature> conditionalSignatures;
            if (_signaturesByCanonical.Count <= 1)
            {
                conditionalSignatures = Array.Empty<ApiTargetSignature>();
            }
            else
            {
                conditionalSignatures = _signaturesByCanonical
                    .Select(kvp => new ApiTargetSignature(
                        kvp.Value.DisplaySignature,
                        kvp.Key,
                        kvp.Value.Tfms.OrderBy(t => t, TargetFrameworkComparer.Instance).ToArray()))
                    .OrderBy(s => s.TargetFrameworks[0], TargetFrameworkComparer.Instance)
                    .ThenBy(s => s.CanonicalSignature, StringComparer.Ordinal)
                    .ToArray();
            }

            var orderedMembers = _members.Values
                .Select(m => m.Build())
                .OrderBy(m => m.Kind)
                .ThenBy(m => m.Name, StringComparer.Ordinal)
                .ThenBy(m => m.Signature, StringComparer.Ordinal)
                .ThenBy(m => m.CanonicalSignature, StringComparer.Ordinal)
                .ThenBy(m => m.Id, StringComparer.Ordinal)
                .ToArray();

            return _latest with
            {
                Interfaces = orderedInterfaces,
                SourceLocations = orderedLocations,
                TargetFrameworks = orderedTfms,
                ConditionalSignatures = conditionalSignatures,
                XmlDocumentation = _xmlDocumentation,
                Members = orderedMembers
            };
        }
    }

    private sealed class MutableMemberBuilder
    {
        private ApiMemberSymbol _latest;
        private readonly HashSet<string> _targetFrameworks = new(StringComparer.Ordinal);
        private readonly HashSet<ApiSourceLocation> _sourceLocations = new();
        private ApiXmlDocumentation? _xmlDocumentation;

        public MutableMemberBuilder(ApiMemberSymbol initial)
        {
            _latest = initial;
            _xmlDocumentation = initial.XmlDocumentation;
            Merge(initial);
        }

        public void Merge(ApiMemberSymbol candidate)
        {
            _latest = candidate;
            if (candidate.XmlDocumentation is not null)
            {
                _xmlDocumentation = candidate.XmlDocumentation;
            }

            foreach (var tfm in candidate.TargetFrameworks)
            {
                _targetFrameworks.Add(tfm);
            }

            foreach (var loc in candidate.SourceLocations)
            {
                _sourceLocations.Add(loc);
            }
        }

        public ApiMemberSymbol Build()
        {
            return _latest with
            {
                TargetFrameworks = _targetFrameworks
                    .OrderBy(t => t, TargetFrameworkComparer.Instance)
                    .ToArray(),
                SourceLocations = _sourceLocations
                    .OrderBy(l => l.FilePath, StringComparer.Ordinal)
                    .ThenBy(l => l.Line)
                    .ToArray(),
                XmlDocumentation = _xmlDocumentation
            };
        }
    }
}

/// <summary>
/// Deterministic natural comparer for .NET target framework monikers (e.g., net8.0 &lt; net9.0 &lt; net10.0).
/// </summary>
public sealed class TargetFrameworkComparer : IComparer<string>
{
    public static TargetFrameworkComparer Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        var parsedX = TryParseNetTfm(x, out var verX, out var suffixX);
        var parsedY = TryParseNetTfm(y, out var verY, out var suffixY);

        if (parsedX && parsedY)
        {
            var verCmp = verX.CompareTo(verY);
            if (verCmp != 0)
            {
                return verCmp;
            }

            return StringComparer.Ordinal.Compare(suffixX, suffixY);
        }

        return StringComparer.Ordinal.Compare(x, y);
    }

    private static bool TryParseNetTfm(string tfm, out Version version, out string suffix)
    {
        version = new Version(0, 0);
        suffix = string.Empty;

        if (!tfm.StartsWith("net", StringComparison.OrdinalIgnoreCase) || tfm.Length <= 3 || !char.IsDigit(tfm[3]))
        {
            return false;
        }

        var rest = tfm[3..];
        var dashIdx = rest.IndexOf('-');
        var versionPart = dashIdx >= 0 ? rest[..dashIdx] : rest;
        suffix = dashIdx >= 0 ? rest[dashIdx..] : string.Empty;

        return Version.TryParse(versionPart, out version!);
    }
}
