using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Semantic.Layout;
using Prism.Semantic.Symbols.Data;

namespace Prism.Semantic.Symbols;

public sealed class TypeAliasSymbol : TypeSymbol
{
    internal TypeAliasSymbol(ITypeAliasSymbolData data)
        : base(data) { }

    internal new ITypeAliasSymbolData Data => Unsafe.As<ITypeAliasSymbolData>(base.Data);

    public TypeSymbol AliasedType => Data.AliasedType;

    public override bool IsOrContainsGenericParameters => AliasedType.IsOrContainsGenericParameters;

    public new TypeAliasSymbol OriginalDefinition => Data.OriginalDefinition;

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

    protected override int GetHashCodeCore(SymbolCompareKind kind)
    {
        return AliasedType.GetHashCode(kind);
    }
}
