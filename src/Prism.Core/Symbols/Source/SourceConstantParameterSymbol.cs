// @file SourceConstantParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Binding;
using Prism.Syntax;
using Prism.Utils;

namespace Prism.Symbols.Source;

internal sealed class SourceConstantParameterSymbol(
    Compilation declaringCompilation,
    ConstantParameterSyntax syntax,
    Symbol containingSymbol,
    int ordinal
) : ConstantParameterSymbol
{
    private SymbolCompletionState _completionState;
    private ImmutableArray<AttributeData> _attributes;
    private readonly ConstantParameterSyntax _syntax = syntax;

    public override string Name => _syntax.Name.IdentifierName;

    internal override Compilation DeclaringCompilation { get; } = declaringCompilation;

    public override Symbol ContainingSymbol { get; } = containingSymbol;

    public override FunctionSymbol? ContainingFunction => ContainingSymbol as FunctionSymbol;

    public override ImmutableArray<Location> Locations
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => [@this._syntax.Name.Location]); }
    }

    public override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences
    {
        get { return LazyComputation.LazyCompute(ref field, _syntax, static s => [new SyntaxReference(s)]); }
    }

    public override int Ordinal { get; } = ordinal;

    public override TypeSymbol Type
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
                    @this._completionState.MarkPartComplete(CompletionPart.Type);
                }
            );
        }
    }

    private TypeSymbol ComputeType(BindingContext context)
    {
        var factory = DeclaringCompilation.GetBinderFactory(_syntax.SyntaxTree);
        var binder = factory.GetBinder(_syntax);
        return binder.ResolveType(_syntax.Type.Type, context);
    }

    public override bool IsMutable => false;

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
        var semanticModel = DeclaringCompilation.GetSemanticModel(_syntax.SyntaxTree);
        var binder = semanticModel.GetBinder(_syntax);
        return binder.BindAttributes(_syntax.Attributes, context);
    }

    private protected override bool IsCompletable => true;

    internal override void ForceComplete(
        SourceLocation? location,
        Predicate<Symbol>? filter,
        CancellationToken cancellationToken
    )
    {
        if (filter?.Invoke(this) == false)
            return;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var incompletePart = _completionState.NextIncompletePart;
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
                    _completionState.MarkPartComplete(CompletionPart.All & ~CompletionPart.ConstantParameterAll);
                    break;
            }

            _completionState.WaitPartComplete(incompletePart, cancellationToken);
        }
    }

    internal override bool IsComplete(CompletionPart part)
    {
        return _completionState.IsComplete(part);
    }
}
