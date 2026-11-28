// @file SourceConstantParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Prism.Compiler.Binding;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;

namespace Prism.Compiler.Symbols.Source;

internal sealed class SourceConstantParameterSymbol
    : SourceGenericParameterSymbol,
        IConstantParameterSymbolData
{
    public SourceConstantParameterSymbol(
        Compilation declaringCompilation,
        ConstantParameterSyntax syntax,
        Symbol containingSymbol,
        int ordinal
    )
        : base(declaringCompilation, syntax, containingSymbol, ordinal)
    {
        PublicSymbol = new ConstantParameterSymbol(this);
    }

    private new ConstantParameterSyntax Syntax => Unsafe.As<ConstantParameterSyntax>(base.Syntax);

    public new ConstantParameterSymbol PublicSymbol { get; }
    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;

    protected override GenericParameterSymbol GetPublicSymbol() => PublicSymbol;

    public TypeSymbol Type
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref field,
                this,
                static (@this, context) => @this.ComputeType(context),
                static (@this, context) =>
                {
                    @this.AddDeclarationDiagnostics(context);
                    @this.CompletionState.MarkPartComplete(CompletionPart.Type);
                }
            );
        }
    }

    private TypeSymbol ComputeType(BindingContext context)
    {
        var factory = DeclaringCompilation.GetBinderFactory(Syntax.SyntaxTree);
        var binder = factory.GetBinder(Syntax);
        return binder.ResolveType(Syntax.Type.Type, context);
    }

    public bool IsMutable => false;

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
                case CompletionPart.Type:
                    _ = Type;
                    break;
                case CompletionPart.None:
                    return;
                default:
                    CompletionState.MarkPartComplete(
                        CompletionPart.All & ~CompletionPart.ConstantParameterAll
                    );
                    break;
            }

            CompletionState.WaitPartComplete(incompletePart, cancellationToken);
        }
    }
}
