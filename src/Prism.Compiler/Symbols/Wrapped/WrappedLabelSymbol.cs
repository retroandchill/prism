using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedLabelSymbol : WrappedSymbol, ILabelSymbolData
{
    protected WrappedLabelSymbol(LabelSymbol underlyingSymbol)
        : base(underlyingSymbol)
    {
        PublicSymbol = new LabelSymbol(this);
    }

    protected new LabelSymbol UnderlyingSymbol => Unsafe.As<LabelSymbol>(base.UnderlyingSymbol);

    public new LabelSymbol PublicSymbol
    {
        get => Unsafe.As<LabelSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    public abstract FunctionSymbol ContainingFunction { get; }
}
