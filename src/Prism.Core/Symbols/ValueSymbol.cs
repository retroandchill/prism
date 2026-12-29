// @file ValueSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Prism.Symbols;

public closed class ValueSymbol : Symbol
{
    public abstract TypeSymbol Type { get; }

    public abstract bool IsMutable { get; }

    public new ValueSymbol OriginalDefinition => GetOriginalDefinition();

    protected abstract override ValueSymbol GetOriginalDefinition();
}
