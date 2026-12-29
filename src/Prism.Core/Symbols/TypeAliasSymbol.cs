using System.Collections.Immutable;
using Cysharp.Text;
using Prism.Semantic.Layout;

namespace Prism.Symbols;

public abstract class TypeAliasSymbol : TypeSymbol
{
    public abstract TypeSymbol AliasedType { get; }

    public override bool IsOrContainsGenericParameters => AliasedType.IsOrContainsGenericParameters;

    public new TypeAliasSymbol OriginalDefinition => GetOriginalDefinition();

    protected override TypeAliasSymbol GetOriginalDefinition() => this;

    public sealed override TypeSizeKind SizeKind => AliasedType.SizeKind;
    public sealed override bool IsDefaultConstructible => AliasedType.IsDefaultConstructible;
    public sealed override SpecialOperationKind DestructorKind => AliasedType.DestructorKind;

    public sealed override ImmutableArray<Symbol> GetMembers() => AliasedType.GetMembers();

    public sealed override ImmutableArray<Symbol> GetMembers(string name) => AliasedType.GetMembers(name);

    public sealed override ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name) => AliasedType.GetMembers(name);

    public sealed override ImmutableArray<TSymbol> GetMembers<TSymbol>()
    {
        return AliasedType.GetMembers<TSymbol>();
    }

    public sealed override ImmutableArray<TSymbol> GetMembers<TSymbol>(string name)
    {
        return AliasedType.GetMembers<TSymbol>(name);
    }

    public sealed override ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
    {
        return AliasedType.GetMembers<TSymbol>(name);
    }

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        if (ContainingNamespace is { IsGlobal: false } container)
        {
            container.WriteDisplayString(ref builder);
            builder.Append("::");
        }

        builder.Append(Name);
    }

    public override TypeLayout? TryGetLayout(CancellationToken cancellationToken = default)
    {
        return AliasedType.TryGetLayout(cancellationToken);
    }

    protected override bool EqualsCore(TypeSymbol other, SymbolCompareKind kind)
    {
        other = other.UnwrapTypeAlias();
        return AliasedType.Equals(other, kind);
    }

    public override int GetHashCode(SymbolCompareKind kind)
    {
        return AliasedType.GetHashCode(kind);
    }
}
