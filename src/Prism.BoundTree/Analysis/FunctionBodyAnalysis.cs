// @file FunctionBodyAnalysis.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Semantic.Symbols;

namespace Prism.BoundTree.Analysis;

internal sealed class FunctionBodyAnalysis
{
    public ImmutableHashSet<Symbol> AddressTakenSymbols { get; }

    public FunctionBodyAnalysis(ImmutableHashSet<Symbol> addressTakenSymbols)
    {
        AddressTakenSymbols = addressTakenSymbols;
    }

    public bool IsAddressTaken(Symbol symbol)
    {
        return AddressTakenSymbols.Contains(symbol);
    }
}
