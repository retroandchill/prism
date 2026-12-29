// @file ErrorLabelSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Symbols.Error;

internal sealed class ErrorLabelSymbol(string name, FunctionSymbol containingFunction) : LabelSymbol
{
    public override string Name { get; } = name;
    public override FunctionSymbol ContainingFunction { get; } = containingFunction;

    protected override bool EqualsCore(Symbol other, SymbolCompareKind kind)
    {
        return other is ErrorLabelSymbol otherLabel
            && otherLabel.Name == Name
            && otherLabel.ContainingFunction.Equals(ContainingFunction, kind);
    }

    public override int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(Name, ContainingFunction.GetHashCode(kind));
    }
}
