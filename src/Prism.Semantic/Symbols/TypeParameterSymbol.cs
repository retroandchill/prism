using System.Diagnostics;
using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Semantic.Layout;
using Prism.Semantic.Symbols.Data;

namespace Prism.Semantic.Symbols;

public sealed class TypeParameterSymbol : TypeSymbol
{
    internal TypeParameterSymbol(ITypeParameterSymbolData data)
        : base(data) { }

    internal new ITypeParameterSymbolData Data => Unsafe.As<ITypeParameterSymbolData>(base.Data);

    public new TypeParameterSymbol OriginalDefinition => Data.OriginalDefinition;

    public override TypeLayout GetLayout(CancellationToken cancellationToken = default)
    {
        throw new InvalidOperationException("Unspecialized generic type parameter has no layout");
    }

    protected override bool EqualsCore(TypeSymbol other, SymbolCompareKind kind)
    {
        throw new NotImplementedException();
    }

    private bool Equals(TypeParameterSymbol? other, SymbolCompareKind kind)
    {
        if (other is null || !ReferenceEquals(OriginalDefinition, other.OriginalDefinition))
            return false;

        // We should just compare the original containing types against each other
        var thisContainingSymbol = ContainingSymbol;
        Debug.Assert(thisContainingSymbol is not null);
        return thisContainingSymbol.Equals(other.ContainingSymbol, kind);
    }

    protected override int GetHashCodeCore(SymbolCompareKind kind)
    {
        return base.GetHashCodeCore(kind);
    }

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        builder.Append(Data.Name);
    }
}
