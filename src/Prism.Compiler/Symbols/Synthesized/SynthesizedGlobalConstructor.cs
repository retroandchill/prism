// @file SynthesizedGlobalConstructor.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using Prism.BoundTree;
using Prism.BoundTree.Symbols;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using Prism.Utils;
using ZLinq;

namespace Prism.Compiler.Symbols.Synthesized;

internal sealed class SynthesizedGlobalConstructor(Compilation compilation, NamespaceSymbol containingNamespace)
    : SynthesizedFunction(compilation),
        IConditionallyEmittedSymbolData
{
    private ThreeState _shouldEmit = ThreeState.Unknown;

    public override string Name => CommonNames.GlobalCtor;
    public override Symbol ContainingSymbol => ContainingNamespace;
    public override NamespaceSymbol ContainingNamespace { get; } = containingNamespace;

    public override TypeSymbol? ContainingType => null;

    public override FunctionKind Kind => FunctionKind.GlobalConstructor;

    public override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences => [];
    public override bool IsDefaultDefined => false;

    public override TypeSymbol ReturnType
    {
        get
        {
            Debug.Assert(DeclaringCompilation is not null);
            return DeclaringCompilation.GetSpecialType(SpecialType.Void);
        }
    }

    public override TypeSymbol? ReceiverType => null;

    public override ImmutableArray<ParameterSymbol> Parameters => [];
    public override AbiKind AbiKind => AbiKind.Internal;
    public override bool IsExtern => false;

    public bool ShouldEmit(CancellationToken cancellationToken = default)
    {
        if (_shouldEmit.HasValue)
            return _shouldEmit.Value;

        var shouldEmit = ComputeShouldEmit(cancellationToken);
        _shouldEmit = shouldEmit.ToThreeState();
        return shouldEmit;
    }

    private bool ComputeShouldEmit(CancellationToken cancellationToken)
    {
        return DeclaringCompilation
            .GetGlobalVariables()
            .AsValueEnumerable()
            .Select(v => v.GetBoundInitializer(cancellationToken))
            .Any(variable => variable.ConstantValue is null);
    }
}
