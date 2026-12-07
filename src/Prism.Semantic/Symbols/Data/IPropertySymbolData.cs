using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace Prism.Semantic.Symbols.Data;

internal interface IPropertySymbolData : IValueSymbolData
{
    new PropertySymbol PublicSymbol { get; }

    bool IsReadOnly { get; }

    [MemberNotNullWhen(true, nameof(SetMethod))]
    bool IsWriteOnly { get; }

    ImmutableArray<FunctionSymbol> GetMethods { get; }

    FunctionSymbol? SetMethod { get; }

    VariableSymbol? BackingField { get; }
}
