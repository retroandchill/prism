// @file SourceTypeParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Binding;
using Prism.Diagnostics;
using Prism.Syntax;

namespace Prism.Symbols.Source;

internal sealed class SourceTypeParameterSymbol : TypeParameterSymbol
{
    private SymbolCompletionState _completionState;
    private ImmutableArray<AttributeData> _attributes;
    private readonly TypeParameterSyntax _syntax;
    private readonly TypeConstraintClauseSyntax? _constraintClause;
    private TypeConstraints? _typeConstraints;

    private sealed class TypeConstraints
    {
        public required ImmutableArray<TypeSymbol> Types { get; init; }

        public static readonly TypeConstraints Default = new() { Types = [] };
    }

    public SourceTypeParameterSymbol(
        Compilation declaringCompilation,
        TypeParameterSyntax syntax,
        TypeConstraintClauseSyntax? constraintClause,
        Symbol containingSymbol,
        int ordinal
    )
    {
        DeclaringCompilation = declaringCompilation;
        _syntax = syntax;
        _constraintClause = constraintClause;
        ContainingSymbol = containingSymbol;
        Ordinal = ordinal;
    }

    internal override Compilation DeclaringCompilation { get; }

    public override string Name => _syntax.Name.IdentifierName;

    public override Symbol ContainingSymbol { get; }
    public override FunctionSymbol? ContainingFunction => ContainingSymbol as FunctionSymbol;

    public override int Ordinal { get; }

    public override ImmutableArray<TypeSymbol> ConstraintTypes => GetTypeConstraints().Types;

    private TypeConstraints GetTypeConstraints()
    {
        return LazySymbols.LazyCompute(
            ref _typeConstraints,
            this,
            static (@this, context) => @this.ComputeTypeConstraints(context),
            static (@this, context) =>
            {
                @this.AddDeclarationDiagnostics(context);
                @this._completionState.MarkPartComplete(CompletionPart.GenericConstraints);
            }
        );
    }

    private TypeConstraints ComputeTypeConstraints(BindingContext context)
    {
        if (_constraintClause is null)
            return TypeConstraints.Default;

        var semanticModel = DeclaringCompilation.GetSemanticModel(_constraintClause.SyntaxTree);
        var binder = semanticModel.GetBinder(_constraintClause);
        var builder = ImmutableArray.CreateBuilder<TypeSymbol>(_constraintClause.Constraints.Count);
        foreach (var constraint in _constraintClause.Constraints)
        {
            if (constraint is not TypeConstraintSyntax typeConstraint)
            {
                continue;
            }

            var type = binder.ResolveType(typeConstraint.Type, context);

            var unwrappedType = type.UnwrapTypeAlias();
            if (
                unwrappedType.IsErrorType
                || unwrappedType is not NamedTypeSymbol { Kind: NamedTypeKind.Interface or NamedTypeKind.Concept }
            )
            {
                context.Diagnostics?.Add(Diagnostic.InvalidConstraintType(typeConstraint.Type.Location, type));
                continue;
            }

            builder.Add(type);
        }
        return new TypeConstraints { Types = builder.DrainToImmutable() };
    }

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

    public override TypeSizeKind SizeKind => TypeSizeKind.SizedByConstraint;
    public override bool IsDefaultConstructible => false;
    public override SpecialOperationKind DestructorKind => SpecialOperationKind.NonApplicable;

    private protected override bool IsCompletable => false;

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
                case CompletionPart.GenericConstraints:
                    _ = GetTypeConstraints();
                    break;
                case CompletionPart.None:
                    return;
                default:
                    _completionState.MarkPartComplete(CompletionPart.All & ~CompletionPart.TypeParameterAll);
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
