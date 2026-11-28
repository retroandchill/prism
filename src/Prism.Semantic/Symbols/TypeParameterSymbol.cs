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

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        builder.Append(Data.Name);
    }
}
