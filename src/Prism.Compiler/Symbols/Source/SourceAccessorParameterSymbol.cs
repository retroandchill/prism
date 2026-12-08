// @file SourceAccessorParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Symbols.Source;

internal sealed class SourceAccessorParameterSymbol(ParameterSymbol underlyingSymbol, FunctionSymbol accessor)
    : WrappedParameterSymbol(underlyingSymbol)
{
    public override bool IsImplicitlyDeclared => true;

    public override Symbol ContainingSymbol => ContainingFunction;
    public override FunctionSymbol ContainingFunction { get; } = accessor;

    protected override ParameterSymbol GetOriginalDefinition() => PublicSymbol;
}
