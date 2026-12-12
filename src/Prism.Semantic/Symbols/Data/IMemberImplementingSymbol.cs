// @file IImplementingMemberSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Semantic.Symbols.Data;

internal interface IMemberImplementingSymbol : ITypeSymbolData
{
    TSymbol? FindImplementingMember<TSymbol>(TSymbol symbol)
        where TSymbol : Symbol;
}
