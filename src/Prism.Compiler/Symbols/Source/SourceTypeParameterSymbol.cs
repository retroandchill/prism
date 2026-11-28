// @file SourceTypeParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;

namespace Prism.Compiler.Symbols.Source;

internal sealed class SourceTypeParameterSymbol
    : SourceGenericParameterSymbol,
        ITypeParameterSymbolData
{
    public SourceTypeParameterSymbol(
        Compilation declaringCompilation,
        TypeParameterSyntax syntax,
        Symbol containingSymbol,
        int ordinal
    )
        : base(declaringCompilation, syntax, containingSymbol, ordinal)
    {
        PublicSymbol = new TypeParameterSymbol(this);
    }

    private new TypeParameterSyntax Syntax => Unsafe.As<TypeParameterSyntax>(base.Syntax);
    public new TypeParameterSymbol PublicSymbol { get; }

    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;

    public bool IsDynamicallySized => true;
    public bool IsDefaultConstructible => false;

    protected override GenericParameterSymbol GetPublicSymbol() => PublicSymbol;

    public override void ForceComplete(
        SourceLocation? location,
        Predicate<Symbol>? filter,
        CancellationToken cancellationToken
    )
    {
        if (filter?.Invoke(PublicSymbol) == false)
            return;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var incompletePart = CompletionState.NextIncompletePart;
            switch (incompletePart)
            {
                case CompletionPart.Attributes:
                    _ = GetAttributes();
                    break;
                case CompletionPart.None:
                    return;
                default:
                    CompletionState.MarkPartComplete(
                        CompletionPart.All & ~CompletionPart.TypeParameterAll
                    );
                    break;
            }

            CompletionState.WaitPartComplete(incompletePart, cancellationToken);
        }
    }
}
