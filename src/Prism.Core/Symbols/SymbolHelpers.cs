using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Binding;
using Prism.Binding.Semantics;
using Prism.Semantic;
using Prism.Symbols.Source;
using Prism.Symbols.Substituted;
using Prism.Syntax;
using Prism.Utils;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism.Symbols;

internal static class SymbolHelpers
{
    public static int GetArity(this Symbol? symbol)
    {
        return symbol switch
        {
            FunctionSymbol function => function.Arity,
            _ => 0,
        };
    }

    extension(Symbol symbol)
    {
        public bool RequiresInstanceReceiver =>
            symbol switch
            {
                FunctionSymbol function => function.ReceiverType is not null,
                VariableSymbol variable => variable.IsInstance,
                _ => false,
            };

        public bool IsAsRestrictive(Symbol other, BindingContext context)
        {
            var visibility1 = symbol.DeclaredVisibility;

            if (visibility1 == DeclaredVisibility.Public)
                return true;

            for (var s = other; s is not null and not NamespaceSymbol; s = s.ContainingSymbol)
            {
                var visibility2 = s.DeclaredVisibility;

                switch (visibility1)
                {
                    case DeclaredVisibility.Internal:
                        if (
                            visibility2
                                is DeclaredVisibility.Private
                                    or DeclaredVisibility.Internal
                                    or DeclaredVisibility.ProtectedAndInternal
                            && s.ContainingAssembly.RequireNonNull()
                                .HasInternalAccessTo(symbol.ContainingAssembly.RequireNonNull())
                        )
                        {
                            return true;
                        }

                        break;
                    case DeclaredVisibility.ProtectedAndInternal:
                        if (
                            visibility2
                                is DeclaredVisibility.Private
                                    or DeclaredVisibility.Internal
                                    or DeclaredVisibility.ProtectedAndInternal
                            && s.ContainingAssembly.RequireNonNull()
                                .HasInternalAccessTo(symbol.ContainingAssembly.RequireNonNull())
                        )
                        {
                            goto case DeclaredVisibility.Protected;
                        }

                        break;
                    case DeclaredVisibility.Protected:
                    {
                        var parent = symbol.ContainingType;

                        if (parent is null)
                        {
                            break;
                        }

                        switch (visibility2)
                        {
                            case DeclaredVisibility.Private:
                            {
                                for (var p = s.ContainingType; p is not null; p = p.ContainingType)
                                {
                                    if (parent.IsAccessibleViaInheritance(p, context))
                                    {
                                        return true;
                                    }
                                }

                                break;
                            }
                            case DeclaredVisibility.Protected or DeclaredVisibility.ProtectedAndInternal:
                            {
                                var p = s.ContainingType;
                                if (p is not null && parent.IsAccessibleViaInheritance(p, context))
                                {
                                    return true;
                                }

                                break;
                            }
                        }

                        break;
                    }
                    case DeclaredVisibility.ProtectedOrInternal:
                    {
                        var parent = symbol.ContainingType;
                        if (parent is null)
                            break;

                        switch (visibility2)
                        {
                            case DeclaredVisibility.Private:
                                if (
                                    s
                                        .ContainingAssembly.RequireNonNull()
                                        .HasInternalAccessTo(symbol.ContainingAssembly.RequireNonNull())
                                )
                                {
                                    return true;
                                }

                                for (var p = s.ContainingType; p is not null; p = p.ContainingType)
                                {
                                    if (parent.IsAccessibleViaInheritance(p, context))
                                    {
                                        return true;
                                    }
                                }

                                break;

                            case DeclaredVisibility.Internal:
                                if (
                                    s
                                        .ContainingAssembly.RequireNonNull()
                                        .HasInternalAccessTo(symbol.ContainingAssembly.RequireNonNull())
                                )
                                {
                                    return true;
                                }

                                break;

                            case DeclaredVisibility.ProtectedAndInternal:
                                if (
                                    s.ContainingAssembly.RequireNonNull()
                                        .HasInternalAccessTo(symbol.ContainingAssembly.RequireNonNull())
                                    || parent.IsAccessibleViaInheritance(s.ContainingType, context)
                                )
                                {
                                    return true;
                                }

                                break;

                            case DeclaredVisibility.ProtectedOrInternal:
                                if (
                                    s.ContainingAssembly.RequireNonNull()
                                        .HasInternalAccessTo(symbol.ContainingAssembly.RequireNonNull())
                                    && parent.IsAccessibleViaInheritance(s.ContainingType, context)
                                )
                                {
                                    return true;
                                }

                                break;
                        }

                        break;
                    }
                    case DeclaredVisibility.Private:
                        if (visibility2 == DeclaredVisibility.Private)
                        {
                            var parent = s.ContainingType;

                            if (parent is null)
                            {
                                break;
                            }

                            var parentOriginalDefinition = parent.OriginalDefinition;
                            for (var p = s.ContainingType; p is not null; p = p.ContainingType)
                            {
                                if (ReferenceEquals(p.OriginalDefinition, parentOriginalDefinition))
                                {
                                    return true;
                                }
                            }
                        }
                        break;
                    default:
                        throw new InvalidOperationException("Unknown visibility");
                }
            }

            return false;
        }
    }

    extension(SpecialType type)
    {
        public string BuiltInTypeName
        {
            get
            {
                return type switch
                {
                    SpecialType.Void => CommonNames.Void,
                    SpecialType.Bool => CommonNames.Bool,
                    SpecialType.I8 => CommonNames.Int8,
                    SpecialType.I16 => CommonNames.Int16,
                    SpecialType.I32 => CommonNames.Int32,
                    SpecialType.I64 => CommonNames.Int64,
                    SpecialType.I128 => CommonNames.Int128,
                    SpecialType.ISize => CommonNames.ISize,
                    SpecialType.U8 => CommonNames.UInt8,
                    SpecialType.U16 => CommonNames.UInt16,
                    SpecialType.U32 => CommonNames.UInt32,
                    SpecialType.U64 => CommonNames.UInt64,
                    SpecialType.U128 => CommonNames.UInt128,
                    SpecialType.USize => CommonNames.USize,
                    SpecialType.F32 => CommonNames.Float32,
                    SpecialType.F64 => CommonNames.Float64,
                    SpecialType.Char => CommonNames.Char,
                    SpecialType.Char16 => CommonNames.Char16,
                    SpecialType.Rune => CommonNames.Rune,
                    SpecialType.Str => CommonNames.Str,
                    SpecialType.Ordering => CommonNames.Ordering,
                    SpecialType.None => throw new InvalidOperationException("Invalid special type"),
                    _ => throw new InvalidOperationException("Invalid special type"),
                };
            }
        }
    }

    extension(NamedTypeSymbol type)
    {
        public bool IsAccessibleViaInheritance(NamedTypeSymbol subType, BindingContext context)
        {
            // TODO: Inheritance/interfaces/concepts aren't a thing yet, so this is just a stub
            return false;
        }

        public bool ComputeIsDefaultConstructible()
        {
            return type.Kind switch
            {
                NamedTypeKind.Class => type.SpecialType switch
                {
                    SpecialType.None => type
                        .Fields.Where(x => x.IsInstance)
                        .All(x => x.HasInitializer || x.Type.IsDefaultConstructible),
                    { IsNumeric: true } => true,
                    { IsCharacter: true } => true,
                    _ => false,
                },
                NamedTypeKind.Interface => false,
                NamedTypeKind.Concept => false,
                NamedTypeKind.Enum => type.EnumOrdinals.Any(o => o.Value is IntegerConstant { IsZero: true }),
                NamedTypeKind.Variant => throw new NotImplementedException(),
                NamedTypeKind.Attribute => false,
                _ => throw new InvalidOperationException("Unknown named type kind"),
            };
        }

        public TypeSizeKind ComputeSizeKind()
        {
            return type.Kind switch
            {
                NamedTypeKind.Class => type.SpecialType == SpecialType.Str ? TypeSizeKind.Dynamic : TypeSizeKind.Fixed,
                NamedTypeKind.Interface or NamedTypeKind.Concept or NamedTypeKind.Attribute =>
                    TypeSizeKind.Indeterminate,
                NamedTypeKind.Enum or NamedTypeKind.Variant => TypeSizeKind.Fixed,
                _ => throw new InvalidOperationException("Unknown type kind"),
            };
        }

        public SpecialOperationKind ComputeDestructorKind()
        {
            if (!type.IsConcrete)
                return SpecialOperationKind.NonApplicable;

            return type.Kind switch
            {
                NamedTypeKind.Class => type.ComputeClassDestructorKind(),
                NamedTypeKind.Enum => SpecialOperationKind.Trivial,
                NamedTypeKind.Variant => throw new NotImplementedException(),
                NamedTypeKind.Interface or NamedTypeKind.Concept or NamedTypeKind.Attribute =>
                    SpecialOperationKind.NonApplicable,
                _ => throw new ArgumentOutOfRangeException(),
            };
        }

        private SpecialOperationKind ComputeClassDestructorKind()
        {
            if (type.SpecialType != SpecialType.None)
            {
                return SpecialOperationKind.Trivial;
            }

            var dtor = type.GetMembers<FunctionSymbol>(CommonNames.Dtor).Single();

            if (!dtor.IsDefaultDefined)
            {
                return SpecialOperationKind.UserDefined;
            }

            return type.Fields.Where(f => f.IsInstance).Any(field => !field.Type.IsTriviallyDestructible)
                ? SpecialOperationKind.NonTrivialImplicit
                : SpecialOperationKind.Trivial;
        }
    }

    extension(NamedTypeSymbol namedType)
    {
        public NamedTypeSymbol Substitute(NamedTypeSymbol containingType, ISpecializationContext context)
        {
            return new SubstitutedNestedNamedTypeSymbol(containingType, namedType, context);
        }
    }

    extension(TypeAliasSymbol typeAlias)
    {
        public TypeAliasSymbol Substitute(NamedTypeSymbol containingType, ISpecializationContext context)
        {
            return new SubstitutedTypeAliasSymbol(containingType, typeAlias, context);
        }
    }

    extension(FunctionSymbol function)
    {
        public FunctionSymbol Substitute(NamedTypeSymbol containingType, ISpecializationContext context)
        {
            return new SubstitutedFunctionSymbol(containingType, function, context);
        }
    }

    extension(VariableSymbol variable)
    {
        public VariableSymbol Substitute(NamedTypeSymbol containingType, ISpecializationContext context)
        {
            Debug.Assert(variable.Kind is VariableKind.Class or VariableKind.Instance);
            return new SubstitutedFieldSymbol(containingType, variable, context);
        }

        public VariableSymbol Substitute(FunctionSymbol containingFunction, ISpecializationContext context)
        {
            return new SubstitutedLocalVariableSymbol(variable, containingFunction, context);
        }
    }

    extension(ParameterSymbol parameter)
    {
        public ParameterSymbol Substitute(NamedTypeSymbol containingType, ISpecializationContext context)
        {
            return new SubstitutedParameterSymbol(containingType, parameter, context);
        }

        public ParameterSymbol Substitute(PropertySymbol containingProperty, ISpecializationContext context)
        {
            return new SubstitutedParameterSymbol(containingProperty, parameter, context);
        }

        public ParameterSymbol Substitute(FunctionSymbol containingFunction, ISpecializationContext context)
        {
            return new SubstitutedParameterSymbol(containingFunction, parameter, context);
        }
    }

    extension(PropertySymbol property)
    {
        public PropertySymbol Substitute(NamedTypeSymbol containingType, ISpecializationContext context)
        {
            return new SubstitutedPropertySymbol(containingType, property, context);
        }
    }

    extension(EnumOrdinalSymbol ordinal)
    {
        public EnumOrdinalSymbol Substitute(NamedTypeSymbol containingType)
        {
            return new SubstitutedEnumOrdinalSymbol(containingType, ordinal);
        }
    }

    public static void CacheSymbol(this Compilation compilation, SyntaxNode node, Symbol symbol)
    {
        var semanticModel = compilation.GetSemanticModel(node.SyntaxTree);
        semanticModel.State.CacheSymbol(symbol, node);
    }

    public static SyntaxNode GetNamespaceDeclarationSyntax(SyntaxReference reference)
    {
        var node = reference.Syntax;
        while (node is NameSyntax)
        {
            node = node.Parent;
        }

        Debug.Assert(node is CompilationUnitSyntax or NamespaceDeclarationSyntax);
        return node;
    }
}
