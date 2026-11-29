// @file ErrorLabelSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Error;

internal sealed class ErrorLabelSymbol : ILabelSymbolData, IEquatableSymbolData
{
    public ErrorLabelSymbol(string name, FunctionSymbol containingFunction)
    {
        Name = name;
        ContainingFunction = containingFunction;
        PublicSymbol = new LabelSymbol(this);
    }

    public LabelSymbol PublicSymbol { get; }
    Symbol ISymbolData.PublicSymbol => PublicSymbol;
    public string Name { get; }
    public Symbol ContainingSymbol => ContainingFunction;
    public FunctionSymbol ContainingFunction { get; }

    public bool EqualsSymbolData(ISymbolData other, SymbolCompareKind kind)
    {
        throw new NotImplementedException();
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(Name, ContainingFunction.GetHashCode(kind));
    }
}
