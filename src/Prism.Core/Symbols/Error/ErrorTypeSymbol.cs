using System.Collections.Immutable;

namespace Prism.Symbols.Error;

internal sealed class ErrorTypeSymbol : NamedTypeSymbol
{
    internal ErrorTypeSymbol(string name, Symbol? containingSymbol = null, SpecialType specialType = SpecialType.None)
    {
        Name = name;
        ContainingSymbol = containingSymbol;
        SpecialType = specialType;
    }

    private ErrorTypeSymbol()
        : this("<Error>") { }

    public override string Name { get; }

    public override Symbol? ContainingSymbol { get; }

    public override SpecialType SpecialType { get; }

    public override NamedTypeKind Kind => NamedTypeKind.Class;
    public override ImmutableArray<TypeSymbol> Concepts => [];
    public override bool IsConcrete => true;
    public override ImmutableArray<NamedTypeSymbol> NestedTypes => [];
    public override ImmutableArray<TypeAliasSymbol> TypeAliases => [];
    public override ImmutableArray<VariableSymbol> Fields => [];
    public override ImmutableArray<FunctionSymbol> Methods => [];
    public override ImmutableArray<PropertySymbol> Properties => [];

    public static readonly ErrorTypeSymbol Unnamed = new();

    public override bool IsErrorType => true;

    public override TypeSizeKind SizeKind => TypeSizeKind.Indeterminate;
    public override bool IsDefaultConstructible => false;
    public override SpecialOperationKind DestructorKind => SpecialOperationKind.NonApplicable;

    protected override bool EqualsCore(TypeSymbol other, SymbolCompareKind kind)
    {
        return other is ErrorTypeSymbol && other.Name == Name && CompareContainingSymbols();

        bool CompareContainingSymbols()
        {
            if (ContainingSymbol is null)
            {
                return other.ContainingSymbol is null;
            }

            return ContainingSymbol.Equals(other.ContainingSymbol, kind);
        }
    }

    public override int GetHashCode(SymbolCompareKind kind)
    {
        var hashCode = new HashCode();
        hashCode.Add(Name);
        if (ContainingSymbol is not null)
        {
            hashCode.Add(ContainingSymbol.GetHashCode(kind));
        }

        return hashCode.ToHashCode();
    }
}
