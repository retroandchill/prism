// @file IConditionallyEmittedSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols;

internal interface IConditionallyEmittedSymbolData : ISymbolData
{
    bool ShouldEmit(CancellationToken cancellationToken = default);
}

internal static class ConditionallyEmittedSymbolData
{
    extension(Symbol symbol)
    {
        public bool ShouldEmit(CancellationToken cancellationToken = default)
        {
            return symbol.Data is not IConditionallyEmittedSymbolData data || data.ShouldEmit(cancellationToken);
        }
    }
}
