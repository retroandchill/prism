using System.Diagnostics;
using Prism.Compiler.Symbols;
using Prism.Semantic.Symbols;
using Prism.Utils;

namespace Prism.Compiler.Binding.Semantics;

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
            switch (targetSymbol.DeclaredVisibility)
            {
                case DeclaredVisibility.Public:
                case DeclaredVisibility.Protected:
                case DeclaredVisibility.ProtectedOrInternal:
                    break;
                case DeclaredVisibility.Internal:
                case DeclaredVisibility.ProtectedAndInternal:
                    isInternal = true;
                    break;
                case DeclaredVisibility.Private:
                    return false;

                case DeclaredVisibility.NotApplicable:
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
                            symbol.DeclaredVisibility,
                            within,
                            throughType,
                            out failedThroughTypeCheck,
                            compilation
                        );
                    }

                    failedThroughTypeCheck = false;
                    return IsNonNestedSymbolAccessible(
                        symbol.ContainingAssembly.RequireNonNull(),
                        symbol.DeclaredVisibility,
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
            ? IsNonNestedSymbolAccessible(type.ContainingAssembly.RequireNonNull(), type.DeclaredVisibility, within)
            : IsMemberAccessible(containingType, type.DeclaredVisibility, within, null, out _, compilation);
    }

    private static bool IsNonNestedSymbolAccessible(
        AssemblySymbol assembly,
        DeclaredVisibility declaredVisibility,
        Symbol within
    )
    {
        Debug.Assert(within is NamedTypeSymbol or AssemblySymbol);

        switch (declaredVisibility)
        {
            case DeclaredVisibility.NotApplicable:
            case DeclaredVisibility.Public:
                return true;
            case DeclaredVisibility.Private:
            case DeclaredVisibility.Protected:
            case DeclaredVisibility.ProtectedAndInternal:
                return false;
            case DeclaredVisibility.Internal:
            case DeclaredVisibility.ProtectedOrInternal:
                var withinAssembly = within is NamedTypeSymbol withinType
                    ? withinType.ContainingAssembly.RequireNonNull()
                    : (AssemblySymbol)within;
                return withinAssembly.HasInternalAccessTo(assembly);
            default:
                throw new ArgumentOutOfRangeException(nameof(declaredVisibility), declaredVisibility, null);
        }
    }

    private static bool IsMemberAccessible(
        NamedTypeSymbol containingType,
        DeclaredVisibility declaredVisibility,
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

        if (declaredVisibility == DeclaredVisibility.Public)
        {
            return true;
        }

        return IsNonPublicMemberAccessible(
            containingType,
            declaredVisibility,
            within,
            throughType,
            out failedThroughTypeCheck,
            compilation
        );
    }

    private static bool IsNonPublicMemberAccessible(
        NamedTypeSymbol containingType,
        DeclaredVisibility declaredVisibility,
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

        switch (declaredVisibility)
        {
            case DeclaredVisibility.NotApplicable:
                return true;

            case DeclaredVisibility.Private:
                return withinType is not null && IsPrivateSymbolAccessible(withinType, originalContainingType);

            case DeclaredVisibility.Internal:
                return withinAssembly.HasInternalAccessTo(originalContainingType.ContainingAssembly.RequireNonNull());

            case DeclaredVisibility.ProtectedAndInternal:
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

            case DeclaredVisibility.ProtectedOrInternal:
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

            case DeclaredVisibility.Protected:
                return IsProtectedSymbolAccessible(
                    withinType,
                    throughType,
                    originalContainingType,
                    out failedThroughTypeCheck,
                    compilation
                );
            case DeclaredVisibility.Public:
            default:
                throw new ArgumentOutOfRangeException(nameof(declaredVisibility), declaredVisibility, null);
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
