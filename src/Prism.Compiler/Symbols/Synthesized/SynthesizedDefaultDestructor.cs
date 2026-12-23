// @file SynthesizedDefaultConstructor.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.BoundTree;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Synthesized;

internal sealed class SynthesizedDefaultDestructor(Compilation compilation, NamedTypeSymbol containingType)
    : SynthesizedFunction(compilation),
        IFunctionSymbolData
{
    public override string Name => CommonNames.Dtor;
    public override Symbol ContainingSymbol => ContainingType;
    public override NamedTypeSymbol ContainingType => containingType;
    public override MemberContainerSymbol ContainingMemberContainer => ContainingType;
    public override bool IsDefaultDefined => true;
    public override TypeSymbol ReturnType => DeclaringCompilation.GetSpecialType(SpecialType.Void);
    public override ReceiverQualifier ReceiverQualifier => ReceiverQualifier.Reference;

    public override TypeSymbol ReceiverType
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this.DeclaringCompilation.CreateReferenceTypeSymbol(@this.ContainingType)
            );
        }
    }

    public TypeSymbol LoweredReceiverType
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this.DeclaringCompilation.CreateReferenceTypeSymbol(@this.ContainingType, true)
            );
        }
    }

    public override ImmutableArray<ParameterSymbol> Parameters => [];

    protected override BoundStatement GenerateStatementBody(CancellationToken cancellationToken)
    {
        return GeneratedMembers.SynthesizeDefaultDestructor(ContainingType, DeclaringCompilation);
    }

    public override FunctionKind Kind => FunctionKind.Constructor;
    public override AbiKind AbiKind => AbiKind.Internal;
    public override bool IsExtern => false;
}
