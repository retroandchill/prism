// @file ConstantParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Semantic;
using Prism.Symbols.Data;
using Prism.Utils;

namespace Prism.Symbols;

public sealed class ConstantParameterSymbol : ValueSymbol, IUnevaluatedExpression
{
    internal ConstantParameterSymbol(IConstantParameterSymbolData data)
        : base(data) { }

    internal new IConstantParameterSymbolData Data => Unsafe.As<IConstantParameterSymbolData>(base.Data);

    public FunctionSymbol? ContainingFunction => Data.ContainingFunction;

    public int Ordinal => Data.Ordinal;

    bool IUnevaluatedExpression.ContainsGenericParameters => true;

    public new ConstantParameterSymbol OriginalDefinition => Data.OriginalDefinition;

    protected override bool EqualsCore(Symbol other, SymbolCompareKind kind)
    {
        return Equals(other as ConstantParameterSymbol, kind);
    }

    private bool Equals(ConstantParameterSymbol? other, SymbolCompareKind kind)
    {
        if (other is null || !OriginalDefinition.Equals(other.OriginalDefinition))
            return false;

        // We should confirm that both come from the same original definition and then compare the containing symbols
        return ContainingSymbol.RequireNonNull().Equals(other.ContainingSymbol, kind) && Ordinal == other.Ordinal;
    }

    protected override int GetHashCodeCore(SymbolCompareKind kind)
    {
        return HashCode.Combine(ContainingSymbol.RequireNonNull().GetHashCode(kind), Ordinal);
    }

    ConstantExpression IUnevaluatedExpression.Substitute(AbstractSubstitutionMap map, ISpecializationContext context)
    {
        return map.SubstituteConstantParameter(this);
    }

    public static explicit operator ConstantParameterSymbol(ConstantExpression expression)
    {
        return expression switch
        {
            ConstantParameterSymbol c => c,
            _ => throw new InvalidCastException(),
        };
    }

    public bool Equals(IUnevaluatedExpression? other, SymbolCompareKind kind)
    {
        return other is ConstantParameterSymbol otherConstant && Equals(otherConstant, kind);
    }

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        builder.Append(Name);
    }

    string IUnevaluatedExpression.ToString() => ToString();
}
