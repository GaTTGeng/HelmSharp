using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace HelmSharp.ApiIndex;

/// <summary>
/// Formats Roslyn symbols into canonical, deterministic C# signatures preserving generics,
/// constraints, nullability annotations, modifiers, and publicly consumable accessors.
/// </summary>
internal static class RoslynSymbolFormatter
{
    public static readonly SymbolDisplayFormat ShortTypeFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions:
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers |
            SymbolDisplayMiscellaneousOptions.UseSpecialTypes |
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier |
            SymbolDisplayMiscellaneousOptions.UseErrorTypeSymbolName);

    public static readonly SymbolDisplayFormat QualifiedTypeFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions:
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers |
            SymbolDisplayMiscellaneousOptions.UseSpecialTypes |
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier |
            SymbolDisplayMiscellaneousOptions.UseErrorTypeSymbolName);

    public static string EscapeIdentifier(string identifier)
    {
        return SyntaxFacts.GetKeywordKind(identifier) != SyntaxKind.None
            ? "@" + identifier
            : identifier;
    }

    public static string FormatTypeReference(ITypeSymbol type, SymbolDisplayFormat? format = null)
    {
        return type.ToDisplayString(format ?? ShortTypeFormat);
    }

    public static string FormatQualifiedTypeReference(ITypeSymbol type)
    {
        return type.ToDisplayString(QualifiedTypeFormat);
    }

    public static string FormatAccessibility(ApiAccessibility accessibility) => accessibility switch
    {
        ApiAccessibility.Public => "public",
        ApiAccessibility.Protected => "protected",
        ApiAccessibility.ProtectedInternal => "protected internal",
        _ => throw new ArgumentOutOfRangeException(nameof(accessibility), accessibility, null)
    };

    public static IReadOnlyList<ApiTypeParameter> ExtractTypeParameters(IReadOnlyList<ITypeParameterSymbol> typeParameters)
    {
        if (typeParameters.Count == 0)
        {
            return Array.Empty<ApiTypeParameter>();
        }

        var list = new List<ApiTypeParameter>(typeParameters.Count);
        foreach (var tp in typeParameters)
        {
            var variance = tp.Variance switch
            {
                VarianceKind.In => ApiVariance.In,
                VarianceKind.Out => ApiVariance.Out,
                _ => ApiVariance.None
            };

            list.Add(new ApiTypeParameter(tp.Name, variance, ExtractConstraints(tp)));
        }

        return list;
    }

    public static IReadOnlyList<string> ExtractConstraints(ITypeParameterSymbol tp, SymbolDisplayFormat? typeFormat = null)
    {
        var constraints = new List<string>();

        if (tp.HasUnmanagedTypeConstraint)
        {
            constraints.Add("unmanaged");
        }
        else if (tp.HasValueTypeConstraint)
        {
            constraints.Add("struct");
        }
        else if (tp.HasReferenceTypeConstraint)
        {
            constraints.Add(tp.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated
                ? "class?"
                : "class");
        }
        else if (tp.HasNotNullConstraint)
        {
            constraints.Add("notnull");
        }

        foreach (var constraintType in tp.ConstraintTypes)
        {
            constraints.Add(FormatTypeReference(constraintType, typeFormat));
        }

        if (tp.HasConstructorConstraint)
        {
            constraints.Add("new()");
        }

        if (tp.AllowsRefLikeType)
        {
            constraints.Add("allows ref struct");
        }

        return constraints;
    }

    public static string FormatTypeSignature(
        INamedTypeSymbol type,
        ApiTypeKind kind,
        ApiAccessibility accessibility,
        string? baseTypeName,
        IReadOnlyList<string> interfaceNames,
        string? enumUnderlyingType,
        SymbolDisplayFormat? typeFormat = null)
    {
        if (kind == ApiTypeKind.Delegate)
        {
            return FormatDelegateSignature(type, accessibility, typeFormat);
        }

        var sb = new StringBuilder();
        sb.Append(FormatAccessibility(accessibility));
        sb.Append(' ');

        if (type.IsStatic)
        {
            sb.Append("static ");
        }
        else
        {
            if (type.IsAbstract && kind is ApiTypeKind.Class or ApiTypeKind.RecordClass)
            {
                sb.Append("abstract ");
            }

            if (type.IsSealed && kind is ApiTypeKind.Class or ApiTypeKind.RecordClass)
            {
                sb.Append("sealed ");
            }
        }

        if (type.IsReadOnly && kind is ApiTypeKind.Struct or ApiTypeKind.RecordStruct)
        {
            sb.Append("readonly ");
        }

        if (type.IsRefLikeType)
        {
            sb.Append("ref ");
        }

        sb.Append(kind switch
        {
            ApiTypeKind.Class => "class",
            ApiTypeKind.RecordClass => "record",
            ApiTypeKind.Struct => "struct",
            ApiTypeKind.RecordStruct => "record struct",
            ApiTypeKind.Interface => "interface",
            ApiTypeKind.Enum => "enum",
            _ => "class"
        });

        sb.Append(' ');
        sb.Append(FormatTypeDisplayName(type));

        if (kind == ApiTypeKind.Enum)
        {
            if (!string.IsNullOrEmpty(enumUnderlyingType) && !string.Equals(enumUnderlyingType, "int", StringComparison.Ordinal))
            {
                sb.Append(" : ");
                sb.Append(enumUnderlyingType);
            }

            return sb.ToString();
        }

        var baseList = new List<string>();
        if (!string.IsNullOrEmpty(baseTypeName))
        {
            baseList.Add(baseTypeName);
        }

        baseList.AddRange(interfaceNames);

        if (baseList.Count > 0)
        {
            sb.Append(" : ");
            sb.Append(string.Join(", ", baseList));
        }

        AppendWhereClauses(sb, type.TypeParameters, typeFormat);

        return sb.ToString();
    }

    private static string FormatDelegateSignature(
        INamedTypeSymbol type,
        ApiAccessibility accessibility,
        SymbolDisplayFormat? typeFormat = null)
    {
        var sb = new StringBuilder();
        sb.Append(FormatAccessibility(accessibility));
        sb.Append(" delegate ");

        var invoke = type.DelegateInvokeMethod;
        if (invoke is not null)
        {
            sb.Append(FormatReturnPrefix(invoke));
            sb.Append(FormatTypeReference(invoke.ReturnType, typeFormat));
            sb.Append(' ');
        }

        sb.Append(FormatTypeDisplayName(type));
        sb.Append('(');
        if (invoke is not null)
        {
            sb.Append(FormatParameterList(invoke.Parameters, isExtensionMethod: false, typeFormat));
        }

        sb.Append(')');
        AppendWhereClauses(sb, type.TypeParameters, typeFormat);
        return sb.ToString();
    }

    public static string FormatTypeDisplayName(INamedTypeSymbol type)
    {
        var sb = new StringBuilder();
        sb.Append(EscapeIdentifier(type.Name));
        AppendTypeParameterList(sb, type.TypeParameters);
        return sb.ToString();
    }

    public static string FormatNestedTypeName(INamedTypeSymbol type)
    {
        var parts = new Stack<string>();
        var current = type;
        while (current is not null)
        {
            parts.Push(FormatTypeDisplayName(current));
            current = current.ContainingType;
        }

        return string.Join(".", parts);
    }

    public static string FormatEnumMemberSignature(IFieldSymbol field)
    {
        var name = EscapeIdentifier(field.Name);
        var value = field.HasConstantValue
            ? Convert.ToString(field.ConstantValue, CultureInfo.InvariantCulture)
            : null;
        return value is null ? name : $"{name} = {value}";
    }

    public static string FormatFieldSignature(
        IFieldSymbol field,
        ApiAccessibility accessibility,
        SymbolDisplayFormat? typeFormat = null)
    {
        var sb = new StringBuilder();
        sb.Append(FormatAccessibility(accessibility));
        sb.Append(' ');

        if (field.IsFixedSizeBuffer)
        {
            var elementType = field.Type is IPointerTypeSymbol pointerType
                ? pointerType.PointedAtType
                : field.Type;
            sb.Append("fixed ");
            sb.Append(FormatTypeReference(elementType, typeFormat));
            sb.Append(' ');
            sb.Append(EscapeIdentifier(field.Name));
            sb.Append('[');
            sb.Append(field.FixedSize.ToString(CultureInfo.InvariantCulture));
            sb.Append(']');
            return sb.ToString();
        }

        if (field.IsConst)
        {
            sb.Append("const ");
        }
        else
        {
            if (field.IsStatic)
            {
                sb.Append("static ");
            }

            if (field.IsRequired)
            {
                sb.Append("required ");
            }

            if (field.IsReadOnly)
            {
                sb.Append("readonly ");
            }

            if (field.IsVolatile)
            {
                sb.Append("volatile ");
            }
        }

        switch (field.RefKind)
        {
            case RefKind.Ref:
                sb.Append("ref ");
                break;
            case RefKind.RefReadOnly:
                sb.Append("ref readonly ");
                break;
        }

        sb.Append(FormatTypeReference(field.Type, typeFormat));
        sb.Append(' ');
        sb.Append(EscapeIdentifier(field.Name));

        if (field.IsConst && field.HasConstantValue)
        {
            var value = FormatConstantValue(field.ConstantValue, field.Type, typeFormat);
            if (value is not null)
            {
                sb.Append(" = ");
                sb.Append(value);
            }
        }

        return sb.ToString();
    }

    public static string FormatPropertySignature(
        IPropertySymbol property,
        INamedTypeSymbol owningType,
        ApiAccessibility accessibility,
        Func<IMethodSymbol, INamedTypeSymbol, ApiAccessibility?> resolveAccessorAccessibility,
        SymbolDisplayFormat? typeFormat = null,
        bool includeInterfaceImplementationModifiers = false)
    {
        var sb = new StringBuilder();

        var isExplicit = property.ExplicitInterfaceImplementations.Length > 0;
        if (!isExplicit)
        {
            sb.Append(FormatAccessibility(accessibility));
            sb.Append(' ');
        }

        AppendMemberModifiers(
            sb,
            owningType,
            property.IsStatic,
            property.IsAbstract,
            property.IsVirtual,
            property.IsOverride,
            property.IsSealed,
            isExplicit,
            includeInterfaceImplementationModifiers);

        var emitStructReadOnly = owningType.TypeKind == TypeKind.Struct && !owningType.IsReadOnly && !property.IsStatic;
        var getAcc = property.GetMethod is not null && !isExplicit
            ? resolveAccessorAccessibility(property.GetMethod, owningType)
            : null;
        var setAcc = property.SetMethod is not null && !isExplicit
            ? resolveAccessorAccessibility(property.SetMethod, owningType)
            : null;

        var hasGet = property.GetMethod is not null && (isExplicit || getAcc is not null);
        var hasSet = property.SetMethod is not null && (isExplicit || setAcc is not null);
        var getIsReadOnly = emitStructReadOnly && hasGet && property.GetMethod!.IsReadOnly;
        var setIsReadOnly = emitStructReadOnly && hasSet && property.SetMethod!.IsReadOnly;
        var propertyLevelReadOnly = emitStructReadOnly &&
            (hasGet || hasSet) &&
            (!hasGet || getIsReadOnly) &&
            (!hasSet || setIsReadOnly);

        if (propertyLevelReadOnly)
        {
            sb.Append("readonly ");
        }

        if (property.IsRequired)
        {
            sb.Append("required ");
        }

        if (property.ReturnsByRefReadonly)
        {
            sb.Append("ref readonly ");
        }
        else if (property.ReturnsByRef)
        {
            sb.Append("ref ");
        }

        sb.Append(FormatTypeReference(property.Type, typeFormat));
        sb.Append(' ');

        if (property.IsIndexer)
        {
            if (isExplicit)
            {
                sb.Append(FormatTypeReference(property.ExplicitInterfaceImplementations[0].ContainingType, typeFormat));
                sb.Append('.');
            }

            sb.Append("this[");
            sb.Append(FormatParameterList(property.Parameters, isExtensionMethod: false, typeFormat));
            sb.Append(']');
        }
        else
        {
            if (isExplicit)
            {
                sb.Append(FormatTypeReference(property.ExplicitInterfaceImplementations[0].ContainingType, typeFormat));
                sb.Append('.');
                sb.Append(EscapeIdentifier(property.ExplicitInterfaceImplementations[0].Name));
            }
            else
            {
                sb.Append(EscapeIdentifier(property.Name));
            }
        }

        var accessors = new List<string>();
        if (hasGet)
        {
            var readonlyPrefix = !propertyLevelReadOnly && getIsReadOnly ? "readonly " : string.Empty;
            if (isExplicit)
            {
                accessors.Add($"{readonlyPrefix}get;");
            }
            else
            {
                var accPrefix = getAcc!.Value != accessibility ? $"{FormatAccessibility(getAcc.Value)} " : string.Empty;
                accessors.Add($"{accPrefix}{readonlyPrefix}get;");
            }
        }

        if (hasSet)
        {
            var setterKeyword = property.SetMethod!.IsInitOnly ? "init" : "set";
            var readonlyPrefix = !propertyLevelReadOnly && setIsReadOnly ? "readonly " : string.Empty;
            if (isExplicit)
            {
                accessors.Add($"{readonlyPrefix}{setterKeyword};");
            }
            else
            {
                var accPrefix = setAcc!.Value != accessibility ? $"{FormatAccessibility(setAcc.Value)} " : string.Empty;
                accessors.Add($"{accPrefix}{readonlyPrefix}{setterKeyword};");
            }
        }

        sb.Append(" { ");
        sb.Append(string.Join(" ", accessors));
        sb.Append(" }");

        return sb.ToString();
    }

    public static string FormatEventSignature(
        IEventSymbol evt,
        INamedTypeSymbol owningType,
        ApiAccessibility accessibility,
        SymbolDisplayFormat? typeFormat = null,
        bool includeInterfaceImplementationModifiers = false)
    {
        var sb = new StringBuilder();
        var isExplicit = evt.ExplicitInterfaceImplementations.Length > 0;
        if (!isExplicit)
        {
            sb.Append(FormatAccessibility(accessibility));
            sb.Append(' ');
        }

        AppendMemberModifiers(
            sb,
            owningType,
            evt.IsStatic,
            evt.IsAbstract,
            evt.IsVirtual,
            evt.IsOverride,
            evt.IsSealed,
            isExplicit,
            includeInterfaceImplementationModifiers);

        sb.Append("event ");
        sb.Append(FormatTypeReference(evt.Type, typeFormat));
        sb.Append(' ');

        if (isExplicit)
        {
            sb.Append(FormatTypeReference(evt.ExplicitInterfaceImplementations[0].ContainingType, typeFormat));
            sb.Append('.');
            sb.Append(EscapeIdentifier(evt.ExplicitInterfaceImplementations[0].Name));
        }
        else
        {
            sb.Append(EscapeIdentifier(evt.Name));
        }

        return sb.ToString();
    }

    public static string FormatMethodSignature(
        IMethodSymbol method,
        INamedTypeSymbol owningType,
        ApiAccessibility accessibility,
        SymbolDisplayFormat? typeFormat = null,
        bool includeInterfaceImplementationModifiers = false)
    {
        var sb = new StringBuilder();
        var isExplicit = method.ExplicitInterfaceImplementations.Length > 0;

        if (!isExplicit)
        {
            sb.Append(FormatAccessibility(accessibility));
            sb.Append(' ');
        }

        if (method.MethodKind == MethodKind.Constructor)
        {
            sb.Append(EscapeIdentifier(owningType.Name));
            sb.Append('(');
            sb.Append(FormatParameterList(method.Parameters, isExtensionMethod: false, typeFormat));
            sb.Append(')');
            return sb.ToString();
        }

        AppendMemberModifiers(
            sb,
            owningType,
            method.IsStatic,
            method.IsAbstract,
            method.IsVirtual,
            method.IsOverride,
            method.IsSealed,
            isExplicit,
            includeInterfaceImplementationModifiers);

        if (method.IsReadOnly && owningType.TypeKind == TypeKind.Struct && !owningType.IsReadOnly)
        {
            sb.Append("readonly ");
        }

        if (method.MethodKind == MethodKind.Conversion)
        {
            var convKind = method.Name == "op_Implicit" ? "implicit" : "explicit";
            var checkedPrefix = method.Name == "op_CheckedExplicit" ? "checked " : string.Empty;
            sb.Append(convKind);
            sb.Append(" operator ");
            sb.Append(checkedPrefix);
            sb.Append(FormatTypeReference(method.ReturnType, typeFormat));
            sb.Append('(');
            sb.Append(FormatParameterList(method.Parameters, isExtensionMethod: false, typeFormat));
            sb.Append(')');
            return sb.ToString();
        }

        sb.Append(FormatReturnPrefix(method));
        sb.Append(FormatTypeReference(method.ReturnType, typeFormat));
        sb.Append(' ');

        if (method.MethodKind == MethodKind.UserDefinedOperator)
        {
            sb.Append("operator ");
            sb.Append(FormatOperatorToken(method.Name));
        }
        else if (isExplicit)
        {
            var ifaceMethod = method.ExplicitInterfaceImplementations[0];
            sb.Append(FormatTypeReference(ifaceMethod.ContainingType, typeFormat));
            sb.Append('.');
            sb.Append(EscapeIdentifier(ifaceMethod.Name));
            AppendTypeParameterList(sb, method.TypeParameters);
        }
        else
        {
            sb.Append(EscapeIdentifier(method.Name));
            AppendTypeParameterList(sb, method.TypeParameters);
        }

        sb.Append('(');
        sb.Append(FormatParameterList(method.Parameters, method.IsExtensionMethod, typeFormat));
        sb.Append(')');
        AppendWhereClauses(sb, method.TypeParameters, typeFormat);

        return sb.ToString();
    }

    public static string FormatOperatorDisplayName(IMethodSymbol method)
    {
        if (method.MethodKind == MethodKind.Conversion)
        {
            var convKind = method.Name == "op_Implicit" ? "implicit" : "explicit";
            var checkedPrefix = method.Name == "op_CheckedExplicit" ? "checked " : string.Empty;
            return $"{convKind} operator {checkedPrefix}{FormatTypeReference(method.ReturnType)}";
        }

        return $"operator {FormatOperatorToken(method.Name)}";
    }

    private static void AppendMemberModifiers(
        StringBuilder sb,
        INamedTypeSymbol owningType,
        bool isStatic,
        bool isAbstract,
        bool isVirtual,
        bool isOverride,
        bool isSealed,
        bool isExplicit,
        bool includeInterfaceImplementationModifiers)
    {
        if (isExplicit)
        {
            if (isStatic)
            {
                sb.Append("static ");
            }

            return;
        }

        if (isStatic)
        {
            sb.Append("static ");
            if (owningType.TypeKind == TypeKind.Interface)
            {
                if (isAbstract)
                {
                    sb.Append("abstract ");
                }
                else if (isVirtual)
                {
                    sb.Append("virtual ");
                }
            }

            return;
        }

        if (owningType.TypeKind == TypeKind.Interface)
        {
            if (includeInterfaceImplementationModifiers)
            {
                if (isAbstract)
                {
                    sb.Append("abstract ");
                }
                else if (isVirtual)
                {
                    sb.Append("virtual ");
                }
                else if (isSealed)
                {
                    sb.Append("sealed ");
                }
            }

            return;
        }

        if (isOverride)
        {
            if (isAbstract)
            {
                sb.Append("abstract ");
            }
            else if (isSealed)
            {
                sb.Append("sealed ");
            }

            sb.Append("override ");
        }
        else if (isAbstract)
        {
            sb.Append("abstract ");
        }
        else if (isVirtual)
        {
            sb.Append("virtual ");
        }
    }

    private static string FormatReturnPrefix(IMethodSymbol method)
    {
        if (method.ReturnsByRefReadonly)
        {
            return "ref readonly ";
        }

        if (method.ReturnsByRef)
        {
            return "ref ";
        }

        return string.Empty;
    }

    private static void AppendTypeParameterList(StringBuilder sb, IReadOnlyList<ITypeParameterSymbol> typeParameters)
    {
        if (typeParameters.Count == 0)
        {
            return;
        }

        sb.Append('<');
        for (var i = 0; i < typeParameters.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            var tp = typeParameters[i];
            if (tp.Variance == VarianceKind.In)
            {
                sb.Append("in ");
            }
            else if (tp.Variance == VarianceKind.Out)
            {
                sb.Append("out ");
            }

            sb.Append(EscapeIdentifier(tp.Name));
        }

        sb.Append('>');
    }

    private static void AppendWhereClauses(
        StringBuilder sb,
        IReadOnlyList<ITypeParameterSymbol> typeParameters,
        SymbolDisplayFormat? typeFormat = null)
    {
        foreach (var tp in typeParameters)
        {
            var constraints = ExtractConstraints(tp, typeFormat);
            if (constraints.Count == 0)
            {
                continue;
            }

            sb.Append(" where ");
            sb.Append(EscapeIdentifier(tp.Name));
            sb.Append(" : ");
            sb.Append(string.Join(", ", constraints));
        }
    }

    private static string FormatParameterList(
        IReadOnlyList<IParameterSymbol> parameters,
        bool isExtensionMethod,
        SymbolDisplayFormat? typeFormat = null)
    {
        if (parameters.Count == 0)
        {
            return string.Empty;
        }

        var parts = new List<string>(parameters.Count);
        for (var i = 0; i < parameters.Count; i++)
        {
            var p = parameters[i];
            var sb = new StringBuilder();

            if (isExtensionMethod && i == 0)
            {
                sb.Append("this ");
            }

            if ((p.ScopedKind == ScopedKind.ScopedRef && p.RefKind != RefKind.Out) ||
                p.ScopedKind == ScopedKind.ScopedValue)
            {
                sb.Append("scoped ");
            }

            switch (p.RefKind)
            {
                case RefKind.Ref:
                    sb.Append("ref ");
                    break;
                case RefKind.Out:
                    sb.Append("out ");
                    break;
                case RefKind.In:
                    sb.Append("in ");
                    break;
                case RefKind.RefReadOnlyParameter:
                    sb.Append("ref readonly ");
                    break;
            }

            if (p.IsParams)
            {
                sb.Append("params ");
            }

            sb.Append(FormatTypeReference(p.Type, typeFormat));
            sb.Append(' ');
            sb.Append(EscapeIdentifier(p.Name));

            if (p.HasExplicitDefaultValue)
            {
                sb.Append(" = ");
                sb.Append(FormatConstantValue(p.ExplicitDefaultValue, p.Type, typeFormat) ?? "default");
            }

            parts.Add(sb.ToString());
        }

        return string.Join(", ", parts);
    }

    private static string? FormatConstantValue(
        object? value,
        ITypeSymbol type,
        SymbolDisplayFormat? typeFormat = null)
    {
        if (value is null)
        {
            return (type.IsValueType && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T) ||
                   (type.TypeKind == TypeKind.TypeParameter && !type.IsReferenceType)
                ? "default"
                : "null";
        }

        var effectiveType = type is INamedTypeSymbol
            {
                OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
                TypeArguments.Length: 1
            } nullableType
            ? nullableType.TypeArguments[0]
            : type;

        if (effectiveType.TypeKind == TypeKind.Enum)
        {
            var enumPrefix = FormatTypeReference(effectiveType, typeFormat);
            if (effectiveType is INamedTypeSymbol enumType)
            {
                foreach (var member in enumType.GetMembers().OfType<IFieldSymbol>())
                {
                    if (member.HasConstantValue && Equals(member.ConstantValue, value))
                    {
                        return $"{enumPrefix}.{EscapeIdentifier(member.Name)}";
                    }
                }
            }

            var numericValue = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (numericValue is null)
            {
                return "default";
            }

            return numericValue.StartsWith('-')
                ? $"({enumPrefix})({numericValue})"
                : $"({enumPrefix}){numericValue}";
        }

        var isBoxedTarget =
            effectiveType.SpecialType is SpecialType.System_Object or SpecialType.System_ValueType ||
            effectiveType.TypeKind is TypeKind.Interface or TypeKind.Dynamic;

        return value switch
        {
            bool b => b ? "true" : "false",
            string s => $"\"{EscapeString(s)}\"",
            char c => $"'{EscapeChar(c)}'",
            sbyte sb => isBoxedTarget
                ? $"(sbyte){sb.ToString(CultureInfo.InvariantCulture)}"
                : sb.ToString(CultureInfo.InvariantCulture),
            byte by => isBoxedTarget
                ? $"(byte){by.ToString(CultureInfo.InvariantCulture)}"
                : by.ToString(CultureInfo.InvariantCulture),
            short sh => isBoxedTarget
                ? $"(short){sh.ToString(CultureInfo.InvariantCulture)}"
                : sh.ToString(CultureInfo.InvariantCulture),
            ushort ush => isBoxedTarget
                ? $"(ushort){ush.ToString(CultureInfo.InvariantCulture)}"
                : ush.ToString(CultureInfo.InvariantCulture),
            int i => i.ToString(CultureInfo.InvariantCulture),
            uint ui => ui.ToString(CultureInfo.InvariantCulture) + "U",
            long l => l.ToString(CultureInfo.InvariantCulture) + "L",
            ulong ul => ul.ToString(CultureInfo.InvariantCulture) + "UL",
            float f => float.IsNaN(f) ? "float.NaN"
                : float.IsPositiveInfinity(f) ? "float.PositiveInfinity"
                : float.IsNegativeInfinity(f) ? "float.NegativeInfinity"
                : f.ToString("R", CultureInfo.InvariantCulture) + "f",
            double d => double.IsNaN(d) ? "double.NaN"
                : double.IsPositiveInfinity(d) ? "double.PositiveInfinity"
                : double.IsNegativeInfinity(d) ? "double.NegativeInfinity"
                : FormatDoubleLiteral(d, isBoxedTarget),
            decimal m => m.ToString(CultureInfo.InvariantCulture) + "m",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()
        };
    }

    private static string FormatDoubleLiteral(double value, bool isBoxedTarget)
    {
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        return isBoxedTarget || (!text.Contains('.') && !text.Contains('E') && !text.Contains('e'))
            ? text + "d"
            : text;
    }

    private static string EscapeString(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);
    }

    private static string EscapeChar(char value) => value switch
    {
        '\\' => "\\\\",
        '\'' => "\\'",
        '\r' => "\\r",
        '\n' => "\\n",
        '\t' => "\\t",
        '\0' => "\\0",
        _ => value.ToString()
    };

    private static string FormatOperatorToken(string metadataName) => metadataName switch
    {
        "op_Addition" => "+",
        "op_CheckedAddition" => "checked +",
        "op_Subtraction" => "-",
        "op_CheckedSubtraction" => "checked -",
        "op_Multiply" => "*",
        "op_CheckedMultiply" => "checked *",
        "op_Division" => "/",
        "op_CheckedDivision" => "checked /",
        "op_Modulus" => "%",
        "op_BitwiseAnd" => "&",
        "op_BitwiseOr" => "|",
        "op_ExclusiveOr" => "^",
        "op_LeftShift" => "<<",
        "op_RightShift" => ">>",
        "op_UnsignedRightShift" => ">>>",
        "op_Equality" => "==",
        "op_Inequality" => "!=",
        "op_LessThan" => "<",
        "op_GreaterThan" => ">",
        "op_LessThanOrEqual" => "<=",
        "op_GreaterThanOrEqual" => ">=",
        "op_UnaryPlus" => "+",
        "op_UnaryNegation" => "-",
        "op_CheckedUnaryNegation" => "checked -",
        "op_LogicalNot" => "!",
        "op_OnesComplement" => "~",
        "op_Increment" => "++",
        "op_CheckedIncrement" => "checked ++",
        "op_Decrement" => "--",
        "op_CheckedDecrement" => "checked --",
        "op_True" => "true",
        "op_False" => "false",
        _ => metadataName
    };
}
