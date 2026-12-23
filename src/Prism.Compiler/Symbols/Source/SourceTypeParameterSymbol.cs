// @file SourceTypeParameterSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Compiler.Binding;
using Prism.Compiler.Diagnostics;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;

namespace Prism.Compiler.Symbols.Source;

internal sealed class SourceTypeParameterSymbol : SourceGenericParameterSymbol, ITypeParameterSymbolData
{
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
        : base(declaringCompilation, syntax, containingSymbol, ordinal)
    {
        _constraintClause = constraintClause;
        PublicSymbol = new TypeParameterSymbol(this);
    }

    public new TypeParameterSymbol PublicSymbol { get; }

    public ImmutableArray<TypeSymbol> ConstraintTypes => GetTypeConstraints().Types;

    private TypeConstraints GetTypeConstraints()
    {
        return LazySymbols.LazyCompute(
            ref _typeConstraints,
            this,
            static (@this, context) => @this.ComputeTypeConstraints(context),
            static (@this, context) =>
            {
                @this.AddDeclarationDiagnostics(context);
                @this.CompletionState.MarkPartComplete(CompletionPart.GenericConstraints);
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
                context.ReportDiagnostic(Diagnostic.InvalidConstraintType(typeConstraint.Type.Location, type));
                continue;
            }

            builder.Add(type);
        }
        return new TypeConstraints { Types = builder.DrainToImmutable() };
    }

    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;

    public TypeSizeKind SizeKind => TypeSizeKind.SizedByConstraint;
    public bool IsDefaultConstructible => false;
    public SpecialOperationKind DestructorKind => SpecialOperationKind.NonApplicable;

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
                case CompletionPart.GenericConstraints:
                    _ = GetTypeConstraints();
                    break;
                case CompletionPart.None:
                    return;
                default:
                    CompletionState.MarkPartComplete(CompletionPart.All & ~CompletionPart.TypeParameterAll);
                    break;
            }

            CompletionState.WaitPartComplete(incompletePart, cancellationToken);
        }
    }
}
