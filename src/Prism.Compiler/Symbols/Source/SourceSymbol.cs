// @file SourceSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Prism.Compiler.Binding;
using Prism.Compiler.Diagnostics;
using Prism.Diagnostics;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;
using Prism.Text;
using ZLinq;

namespace Prism.Compiler.Symbols.Source;

internal abstract class SourceSymbol(Compilation declaringCompilation)
    : ICompiledSymbolData,
        IDeclaredSymbolData,
        ILocatableSymbolData
{
    public Compilation DeclaringCompilation { get; } = declaringCompilation;

    public Symbol PublicSymbol { get; protected init; } = null!;

    public abstract string Name { get; }

    public virtual string MetadataName => Name;

    public abstract Symbol? ContainingSymbol { get; }

    public virtual AssemblySymbol? ContainingAssembly => DeclaringCompilation.Assembly;

    public virtual NamespaceSymbol? ContainingNamespace
    {
        get
        {
            var containing = ContainingSymbol;
            var container = containing as NamespaceSymbol;
            return ReferenceEquals(containing, container) ? container : containing?.ContainingNamespace;
        }
    }

    public virtual NamedTypeSymbol? ContainingType
    {
        get
        {
            var containing = ContainingSymbol;
            var container = containing as NamedTypeSymbol;
            return ReferenceEquals(containing, container) ? container : containing?.ContainingType;
        }
    }

    public virtual MemberContainerSymbol? ContainingMemberContainer
    {
        get
        {
            var containing = ContainingSymbol;
            var container = containing as MemberContainerSymbol;
            return ReferenceEquals(containing, container) ? container : containing?.ContainingMemberContainer;
        }
    }

    public abstract ImmutableArray<Location> Locations { get; }

    public abstract ImmutableArray<SyntaxReference> DeclaringSyntaxReferences { get; }

    public bool IsImplicitlyDeclared => false;

    public virtual bool IsDefinedInSourceTree(ISourceDocument tree, TextSpan? definedWithin)
    {
        // ReSharper disable once ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
        foreach (var reference in DeclaringSyntaxReferences)
        {
            if (IsDefinedInSourceTree(reference, tree, definedWithin))
                return true;
        }

        return false;
    }

    protected static bool IsDefinedInSourceTree(
        SyntaxReference reference,
        ISourceDocument tree,
        TextSpan? definedWithin
    )
    {
        return ReferenceEquals(reference.SyntaxTree, tree)
            && (definedWithin is null || reference.SourceSpan.IntersectsWith(definedWithin.Value));
    }

    protected string ProduceMetadataName(SyntaxTree syntaxTree)
    {
        return this is not IVisibilityGuardedSymbolData { IsFileLocal: true } ? Name : $"{Name}_{syntaxTree.Md5Hash}";
    }

    protected void AddDeclarationDiagnostics(BindingContext diagnostics)
    {
        DeclaringCompilation.DeclarationDiagnostics.AddRange(diagnostics.AccumulatedDiagnostics);
    }

    protected static void ForceCompleteMemberConditionally(
        SourceLocation? location,
        Predicate<Symbol>? predicate,
        Symbol member,
        CancellationToken cancellationToken
    )
    {
        if (
            location is null
            || member.IsDefinedInSourceTree(location.SyntaxTree, location.SourceSpan)
                && predicate?.Invoke(member) != false
        )
        {
            member.ForceComplete(location, predicate, cancellationToken);
        }
    }

    private enum GenericParamType : byte
    {
        Type,
        Constant,
    }

    protected ImmutableArray<GenericParameterSymbol> ComputeGenericParameterSymbols(
        SeparatedSyntaxList<GenericParameterSyntax> parameters,
        SeparatedSyntaxList<ConstraintClauseSyntax> constraints,
        BindingContext context
    )
    {
        var genericParameters = parameters
            .AsValueEnumerable()
            .ToFrozenDictionary(
                x => x.Name.IdentifierName,
                x =>
                    x switch
                    {
                        TypeParameterSyntax => GenericParamType.Type,
                        ConstantParameterSyntax => GenericParamType.Constant,
                    }
            );

        var constraintClauses = new Dictionary<string, TypeConstraintClauseSyntax>(constraints.Count);

        var seenInvalidNames = new HashSet<string>();
        foreach (var constraint in constraints)
        {
            if (constraint is not TypeConstraintClauseSyntax typeConstraint)
                continue;

            var name = typeConstraint.Type.IdentifierName;
            if (!genericParameters.TryGetValue(name, out var paramType))
            {
                if (seenInvalidNames.Add(name))
                {
                    context.ReportDiagnostic(Diagnostic.UnresolvedSymbol(typeConstraint.Type.Location, name));
                }
                continue;
            }

            if (paramType != GenericParamType.Type)
            {
                context.ReportDiagnostic(Diagnostic.ConstraintOnConstantParam(typeConstraint.Type.Location, name));
                continue;
            }

            if (!constraintClauses.TryAdd(typeConstraint.Type.IdentifierName, typeConstraint))
            {
                context.ReportDiagnostic(
                    Diagnostic.MultipleConstraintsForTheSameType(typeConstraint.Type.Location, name)
                );
            }
        }

        var result = new GenericParameterSymbol[parameters.Count];

        var seenNames = new HashSet<string>();
        foreach (var (i, parameter) in parameters.AsValueEnumerable().Index())
        {
            GenericParameterSymbol symbol = parameter switch
            {
                TypeParameterSyntax typeParam => new SourceTypeParameterSymbol(
                    DeclaringCompilation,
                    typeParam,
                    constraintClauses.GetValueOrDefault(typeParam.Name.IdentifierName),
                    PublicSymbol,
                    i
                ).PublicSymbol,
                ConstantParameterSyntax constParam => new SourceConstantParameterSymbol(
                    DeclaringCompilation,
                    constParam,
                    PublicSymbol,
                    i
                ).PublicSymbol,
            };
            result[i] = symbol;

            if (!seenNames.Add(symbol.Name))
            {
                context.ReportDiagnostic(Diagnostic.DuplicateDeclaration(symbol.FirstLocation(), symbol.Name));
            }
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(result);
    }
}
