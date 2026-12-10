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

internal sealed class SynthesizedDefaultConstructor(Compilation compilation, NamedTypeSymbol containingType)
    : SynthesizedFunction(compilation),
        IFunctionSymbolData
{
    public override string Name => CommonNames.Ctor;
    public override Symbol ContainingSymbol => ContainingType;
    public override NamedTypeSymbol ContainingType => containingType;
    public override MemberContainerSymbol ContainingMemberContainer => ContainingType;
    public override bool IsDefaultDefined => true;
    public override TypeSymbol ReturnType => DeclaringCompilation.GetSpecialType(SpecialType.Void);
    public override ReceiverQualifier ReceiverQualifier => ReceiverQualifier.None;

    public override TypeSymbol? ReceiverType => null;

    public TypeSymbol? LoweredReceiverType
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
        return GeneratedMembers.SynthesizeDefaultConstructor(ContainingType, DeclaringCompilation, cancellationToken);
    }

    public override FunctionKind Kind => FunctionKind.Constructor;
    public override AbiKind AbiKind => AbiKind.Internal;
    public override bool IsExtern => false;
}
