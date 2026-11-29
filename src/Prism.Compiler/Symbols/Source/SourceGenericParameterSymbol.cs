// @file SourceGenericParameter.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Prism.Compiler.Binding;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;

namespace Prism.Compiler.Symbols.Source;

internal abstract class SourceGenericParameterSymbol(
    Compilation declaringCompilation,
    GenericParameterSyntax syntax,
    Symbol containingSymbol,
    int ordinal
)
    : SourceSyntaxSymbol(declaringCompilation, syntax),
        IGenericParameterSymbolData,
        ICompletableSymbolData,
        IAttributeHolderSymbolData
{
    private SymbolCompletionState _completionState;
    private ImmutableArray<AttributeData> _attributes;

    protected ref SymbolCompletionState CompletionState => ref _completionState;

    protected new GenericParameterSyntax Syntax => Unsafe.As<GenericParameterSyntax>(base.Syntax);

    public sealed override string Name => Syntax.Name.IdentifierName;

    public sealed override Symbol ContainingSymbol { get; } = containingSymbol;

    public FunctionSymbol? ContainingFunction => ContainingSymbol as FunctionSymbol;

    protected sealed override Location NameLocation => Syntax.Name.Location;

    public new GenericParameterSymbol PublicSymbol => GetPublicSymbol();

    public int Ordinal { get; } = ordinal;

    protected abstract GenericParameterSymbol GetPublicSymbol();

    public ImmutableArray<AttributeData> GetAttributes()
    {
        return LazySymbols.LazyCompute(
            ref _attributes,
            this,
            static (@this, context) => @this.ComputeAttributes(context),
            static (@this, context) =>
            {
                @this.AddDeclarationDiagnostics(context);
                @this._completionState.MarkPartComplete(CompletionPart.Attributes);
            }
        );
    }

    private ImmutableArray<AttributeData> ComputeAttributes(BindingContext context)
    {
        var semanticModel = DeclaringCompilation.GetSemanticModel(Syntax.SyntaxTree);
        var binder = semanticModel.GetBinder(Syntax);
        return binder.BindAttributes(Syntax.Attributes, context);
    }

    public abstract void ForceComplete(
        SourceLocation? location,
        Predicate<Symbol>? filter,
        CancellationToken cancellationToken
    );

    public bool IsComplete(CompletionPart part)
    {
        return _completionState.IsComplete(part);
    }
}
