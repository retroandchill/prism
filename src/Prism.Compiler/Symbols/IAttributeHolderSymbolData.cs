// @file IWellKnownAttributeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Compiler.Semantic;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols;

internal interface IAttributeHolderSymbolData<out TAttributeData> : IAttributeHolderSymbolData
    where TAttributeData : WellKnownAttributeData
{
    TAttributeData WellKnownAttributeData { get; }
}
