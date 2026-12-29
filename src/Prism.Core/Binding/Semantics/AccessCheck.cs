using System.Diagnostics;
using Prism.Symbols;
using Prism.Utils;

namespace Prism.Binding.Semantics;

internal static class AccessCheck
{
    public static bool IsSymbolAccessible(Symbol symbol, AssemblySymbol within)
    {
        return IsSymbolAccessibleCore(symbol, within, null, out _, within.DeclaringCompilation);
    }

    public static bool IsSymbolAccessible(Symbol symbol, NamedTypeSymbol within, TypeSymbol? throughType = null)
    {
        return IsSymbolAccessibleCore(symbol, within, throughType, out _, within.DeclaringCompilation);
    }

    public static bool IsSymbolAccessible(
        Symbol symbol,
        NamedTypeSymbol within,
        TypeSymbol? throughType,
        out bool failedThroughTypeCheck
    )
    {
        return IsSymbolAccessibleCore(
            symbol,
            within,
            throughType,
            out failedThroughTypeCheck,
            within.DeclaringCompilation
        );
    }

    public static bool IsEffectivelyPublicOrInternal(Symbol symbol, out bool isInternal)
    {
        var targetSymbol = symbol;
        if (symbol is TypeParameterSymbol or ConstantParameterSymbol)
        {
            targetSymbol = symbol.ContainingSymbol;
        }

        isInternal = false;

        Debug.Assert(targetSymbol is not null);
        do
        {
            switch (targetSymbol.DeclaredAccessibility)
            {
                case Accessibility.Public:
                case Accessibility.Protected:
                case Accessibility.ProtectedOrInternal:
                    break;
                case Accessibility.Internal:
                case Accessibility.ProtectedAndInternal:
                    isInternal = true;
                    break;
                case Accessibility.Private:
                    return false;

                case Accessibility.NotApplicable:
                default:
                    throw new InvalidOperationException("Unexpected declared visibility");
            }

            targetSymbol = targetSymbol.ContainingSymbol;
        } while (targetSymbol is not null);

        return true;
    }

    private static bool IsSymbolAccessibleCore(
        Symbol symbol,
        Symbol within,
        TypeSymbol? throughType,
        out bool failedThroughTypeCheck,
        Compilation? compilation
    )
    {
        while (true)
        {
            Debug.Assert(within.IsDefinition);
            Debug.Assert(within is NamedTypeSymbol or AssemblySymbol);

            switch (symbol)
            {
                case ArrayTypeSymbol { ElementType: var element }:
                    symbol = element;
                    throughType = null;
                    continue;
                case ReferenceTypeSymbol { ReferencedType: var referenced }:
                    symbol = referenced;
                    throughType = null;
                    continue;
                case NullableTypeSymbol { ElementType: var element }:
                    symbol = element;
                    throughType = null;
                    continue;
                case NamedTypeSymbol namedType:
                    failedThroughTypeCheck = false;
                    return IsNamedTypeAccessible(namedType, within);
                case TypeAliasSymbol { AliasedType: var aliased }:
                    symbol = aliased;
                    throughType = null;
                    continue;
                case FunctionSymbol or VariableSymbol { IsLocal: false }:
                    if (!symbol.RequiresInstanceReceiver)
                    {
                        throughType = null;
                    }

                    if (symbol.ContainingType is not null)
                    {
                        return IsMemberAccessible(
                            symbol.ContainingType,
                            symbol.DeclaredAccessibility,
                            within,
                            throughType,
                            out failedThroughTypeCheck,
                            compilation
                        );
                    }

                    failedThroughTypeCheck = false;
                    return IsNonNestedSymbolAccessible(
                        symbol.ContainingAssembly.RequireNonNull(),
                        symbol.DeclaredAccessibility,
                        within
                    );

                default:
                    failedThroughTypeCheck = false;
                    return true;
            }
        }
    }

    private static bool IsNamedTypeAccessible(NamedTypeSymbol type, Symbol within)
    {
        Debug.Assert(within is NamedTypeSymbol or AssemblySymbol);

        var compilation = within.DeclaringCompilation;

        var containingType = type.ContainingType;
        return containingType is null
            ? IsNonNestedSymbolAccessible(type.ContainingAssembly.RequireNonNull(), type.DeclaredAccessibility, within)
            : IsMemberAccessible(containingType, type.DeclaredAccessibility, within, null, out _, compilation);
    }

    private static bool IsNonNestedSymbolAccessible(
        AssemblySymbol assembly,
        Accessibility declaredAccessibility,
        Symbol within
    )
    {
        Debug.Assert(within is NamedTypeSymbol or AssemblySymbol);

        switch (declaredAccessibility)
        {
            case Accessibility.NotApplicable:
            case Accessibility.Public:
                return true;
            case Accessibility.Private:
            case Accessibility.Protected:
            case Accessibility.ProtectedAndInternal:
                return false;
            case Accessibility.Internal:
            case Accessibility.ProtectedOrInternal:
                var withinAssembly = within is NamedTypeSymbol withinType
                    ? withinType.ContainingAssembly.RequireNonNull()
                    : (AssemblySymbol)within;
                return withinAssembly.HasInternalAccessTo(assembly);
            default:
                throw new ArgumentOutOfRangeException(nameof(declaredAccessibility), declaredAccessibility, null);
        }
    }

    private static bool IsMemberAccessible(
        NamedTypeSymbol containingType,
        Accessibility declaredAccessibility,
        Symbol within,
        TypeSymbol? throughType,
        out bool failedThroughTypeCheck,
        Compilation? compilation
    )
    {
        Debug.Assert(within is NamedTypeSymbol or AssemblySymbol);

        failedThroughTypeCheck = false;
        if (containingType == within)
        {
            return true;
        }

        if (!IsNamedTypeAccessible(containingType, within))
        {
            return false;
        }

        if (declaredAccessibility == Accessibility.Public)
        {
            return true;
        }

        return IsNonPublicMemberAccessible(
            containingType,
            declaredAccessibility,
            within,
            throughType,
            out failedThroughTypeCheck,
            compilation
        );
    }

    private static bool IsNonPublicMemberAccessible(
        NamedTypeSymbol containingType,
        Accessibility declaredAccessibility,
        Symbol within,
        TypeSymbol? throughType,
        out bool failedThroughTypeCheck,
        Compilation? compilation
    )
    {
        failedThroughTypeCheck = false;

        var originalContainingType = containingType.OriginalDefinition;
        var withinType = within as NamedTypeSymbol;
        var withinAssembly = withinType is not null
            ? withinType.ContainingAssembly.RequireNonNull()
            : (AssemblySymbol)within;

        switch (declaredAccessibility)
        {
            case Accessibility.NotApplicable:
                return true;

            case Accessibility.Private:
                return withinType is not null && IsPrivateSymbolAccessible(withinType, originalContainingType);

            case Accessibility.Internal:
                return withinAssembly.HasInternalAccessTo(originalContainingType.ContainingAssembly.RequireNonNull());

            case Accessibility.ProtectedAndInternal:
                if (!withinAssembly.HasInternalAccessTo(originalContainingType.ContainingAssembly.RequireNonNull()))
                {
                    return false;
                }

                return IsProtectedSymbolAccessible(
                    withinType,
                    throughType,
                    originalContainingType,
                    out failedThroughTypeCheck,
                    compilation
                );

            case Accessibility.ProtectedOrInternal:
                if (!withinAssembly.HasInternalAccessTo(originalContainingType.ContainingAssembly.RequireNonNull()))
                {
                    return true;
                }

                return IsProtectedSymbolAccessible(
                    withinType,
                    throughType,
                    originalContainingType,
                    out failedThroughTypeCheck,
                    compilation
                );

            case Accessibility.Protected:
                return IsProtectedSymbolAccessible(
                    withinType,
                    throughType,
                    originalContainingType,
                    out failedThroughTypeCheck,
                    compilation
                );
            case Accessibility.Public:
            default:
                throw new ArgumentOutOfRangeException(nameof(declaredAccessibility), declaredAccessibility, null);
        }
    }

    private static bool IsProtectedSymbolAccessible(
        NamedTypeSymbol? withinType,
        TypeSymbol? throughType,
        NamedTypeSymbol originalContainingType,
        out bool failedThroughTypeCheck,
        Compilation? compilation
    )
    {
        failedThroughTypeCheck = false;

        if (withinType is null)
        {
            // Protected access must always be within the context of a type, if we're not, then it's not valid
            return false;
        }

        if (IsNestedWithinOriginalContainingType(withinType, originalContainingType))
        {
            return true;
        }

        var current = withinType.OriginalDefinition;
        var originalThroughType = throughType?.OriginalDefinition;

        while (current is not null)
        {
            Debug.Assert(current.IsDefinition);

            if (current.InheritsFromOrImplementsIgnoringConstruction(originalContainingType, compilation))
            {
                if (originalThroughType?.InheritsFromOrImplementsIgnoringConstruction(current, compilation) is true)
                {
                    return true;
                }

                failedThroughTypeCheck = true;
            }

            current = current.ContainingType;
        }

        return false;
    }

    private static bool IsPrivateSymbolAccessible(Symbol within, NamedTypeSymbol originalContainingType)
    {
        Debug.Assert(within is NamedTypeSymbol or AssemblySymbol);
        // Private access must always be within the context of a type, if we're not, then it's not valid
        return within is NamedTypeSymbol withinType
            && IsNestedWithinOriginalContainingType(withinType, originalContainingType);
    }

    private static bool IsNestedWithinOriginalContainingType(
        NamedTypeSymbol withinType,
        NamedTypeSymbol originalContainingType
    )
    {
        Debug.Assert(originalContainingType.IsDefinition);

        var current = withinType.OriginalDefinition;
        while (current is not null)
        {
            Debug.Assert(current.IsDefinition);
            if (current == originalContainingType)
            {
                return true;
            }

            current = current.ContainingType;
        }

        return false;
    }

    private static bool InheritsFromOrImplementsIgnoringConstruction(
        this TypeSymbol type,
        NamedTypeSymbol baseType,
        Compilation? compilation
    )
    {
        // TODO: We don't have inheritance yet
        Debug.Assert(type.IsDefinition);
        Debug.Assert(baseType.IsDefinition);
        return false;
    }

    public static bool HasInternalAccessTo(this AssemblySymbol assembly, AssemblySymbol other)
    {
        // TODO: Eventually friend assemblies will be supported, but for now just do an equality check
        return assembly == other;
    }
}
