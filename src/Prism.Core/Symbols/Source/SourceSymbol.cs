// @file SourceSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Prism.Binding;
using Prism.Diagnostics;
using Prism.Syntax;
using Prism.Text;
using ZLinq;

namespace Prism.Symbols.Source;

internal static class SourceSymbol
{
    public static bool IsDefinedInSourceTree(SyntaxReference reference, ISourceDocument tree, TextSpan? definedWithin)
    {
        return ReferenceEquals(reference.SyntaxTree, tree)
            && (definedWithin is null || reference.SourceSpan.IntersectsWith(definedWithin.Value));
    }

    private enum GenericParamType : byte
    {
        Type,
        Constant,
    }

    extension(Symbol target)
    {
        public string ProduceMetadataName(SyntaxTree syntaxTree)
        {
            return !target.IsFileLocal ? target.Name : $"{target.Name}_{syntaxTree.Md5Hash}";
        }

        public ImmutableArray<GenericParameterSymbol> ComputeGenericParameterSymbols(
            SeparatedSyntaxList<GenericParameterSyntax> parameters,
            SeparatedSyntaxList<ConstraintClauseSyntax> constraints,
            BindingContext context
        )
        {
            var declaringCompilation = target.DeclaringCompilation;
            Debug.Assert(declaringCompilation is not null);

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
                        context.Diagnostics?.Add(Diagnostic.UnresolvedSymbol(typeConstraint.Type.Location, name));
                    }
                    continue;
                }

                if (paramType != GenericParamType.Type)
                {
                    context.Diagnostics?.Add(Diagnostic.ConstraintOnConstantParam(typeConstraint.Type.Location, name));
                    continue;
                }

                if (!constraintClauses.TryAdd(typeConstraint.Type.IdentifierName, typeConstraint))
                {
                    context.Diagnostics?.Add(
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
                        declaringCompilation,
                        typeParam,
                        constraintClauses.GetValueOrDefault(typeParam.Name.IdentifierName),
                        target,
                        i
                    ),
                    ConstantParameterSyntax constParam => new SourceConstantParameterSymbol(
                        declaringCompilation,
                        constParam,
                        target,
                        i
                    ),
                };
                result[i] = symbol;

                if (!seenNames.Add(symbol.Name))
                {
                    context.Diagnostics?.Add(Diagnostic.DuplicateDeclaration(symbol.FirstLocation(), symbol.Name));
                }
            }

            return ImmutableCollectionsMarshal.AsImmutableArray(result);
        }
    }
}
