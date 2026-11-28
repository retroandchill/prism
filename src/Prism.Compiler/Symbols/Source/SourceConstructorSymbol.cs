// @file SourceConstructorSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Prism.Compiler.Binding;
using Prism.Semantic.Symbols;
using Prism.Syntax;

namespace Prism.Compiler.Symbols.Source;

internal sealed class SourceConstructorSymbol(
    Compilation compilation,
    NamedTypeSymbol containingSymbol,
    ConstructorDeclarationSyntax syntax
) : SourceFunctionSymbolBase(compilation, containingSymbol, syntax)
{
    public new ConstructorDeclarationSyntax Syntax =>
        Unsafe.As<ConstructorDeclarationSyntax>(base.Syntax);

    public override string Name => CommonNames.Ctor;

    public override FunctionKind Kind => FunctionKind.Constructor;

    public override string MetadataName
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, ProduceMetadataName(Syntax.SyntaxTree), null);
            return field;
        }
    }

    public override TypeSymbol ContainingType { get; } = containingSymbol;

    protected override Location NameLocation => Syntax.Keyword.Location;

    public override bool IsDefaultDefined => Syntax.DefaultKeyword is not null;

    protected override TypeSymbol ComputeReturnType(BindingContext context)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);
        return compilation.GetSpecialType(SpecialType.Void);
    }

    protected override TypeSymbol ComputeReceiverType(TypeSymbol containerType)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);
        return compilation.CreateReferenceTypeSymbol(ContainingType, true);
    }

    protected override ImmutableArray<ParameterSymbol> ComputeParameters(BindingContext context)
    {
        var source = Syntax.Parameters.Parameters;
        return CreateParametersFromSource(source, context);
    }

    protected override void FunctionChecks(BindingContext context)
    {
        // No checks needed currently
    }
}
