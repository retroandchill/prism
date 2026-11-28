using System.Collections.Immutable;
using Prism.Semantic.Symbols.Data;

namespace Prism.Semantic.Symbols.Error;

internal sealed class ErrorFunctionSymbol : IFunctionSymbolData
{
    private ErrorFunctionSymbol(
        string name,
        Symbol? containingSymbol = null,
        TypeSymbol? returnType = null
    )
    {
        Name = name;
        ContainingSymbol = containingSymbol;
        ReturnType = returnType ?? ErrorTypeSymbol.Unnamed.PublicSymbol;
        PublicSymbol = new FunctionSymbol(this);
    }

    private ErrorFunctionSymbol()
        : this("") { }

    public FunctionSymbol PublicSymbol { get; }

    public static readonly ErrorFunctionSymbol Unnamed = new();

    public string Name { get; }
    Symbol ISymbolData.PublicSymbol => PublicSymbol;

    public Symbol? ContainingSymbol { get; }
    public bool IsDefaultDefined => false;
    public TypeSymbol ReturnType { get; }
    public TypeSymbol? ReceiverType => null;
    public ImmutableArray<ParameterSymbol> Parameters => [];
    public FunctionSymbol OriginalDefinition { get; }
    public FunctionKind Kind => FunctionKind.Ordinary;
    public AbiKind AbiKind => AbiKind.Internal;
    public bool IsExtern => false;
}
