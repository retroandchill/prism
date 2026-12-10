// @file SynthesizedFunctionBase.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.BoundTree;
using Prism.BoundTree.Symbols;
using Prism.Compiler.Binding;
using Prism.Compiler.FlowAnalysis;
using Prism.Compiler.Symbols.Source;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols.Synthesized;

internal abstract class SynthesizedFunction : SynthesizedSymbol, IBoundFunctionSymbolData
{
    protected SynthesizedFunction(Compilation declaringCompilation)
        : base(declaringCompilation)
    {
        PublicSymbol = new FunctionSymbol(this);
    }

    public new FunctionSymbol PublicSymbol
    {
        get => Unsafe.As<FunctionSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    public abstract FunctionKind Kind { get; }
    public abstract AbiKind AbiKind { get; }
    public abstract bool IsExtern { get; }
    public abstract bool IsDefaultDefined { get; }
    public virtual bool IsConcrete => true;
    public abstract TypeSymbol ReturnType { get; }
    public abstract ReceiverQualifier ReceiverQualifier { get; }
    public abstract TypeSymbol? ReceiverType { get; }
    public abstract ImmutableArray<ParameterSymbol> Parameters { get; }

    public BoundFunctionBody GetBoundBody(CancellationToken cancellationToken = default)
    {
        var body = GenerateStatementBody(cancellationToken);
        if (body is null)
            return new BoundFunctionBody(PublicSymbol, null, []);

        var analysis = FunctionAnalysisBuilder.Build(PublicSymbol, body, BindingContext.Discarded, cancellationToken);
        return new BoundFunctionBody(PublicSymbol, null, body, analysis, []);
    }

    protected abstract BoundStatement? GenerateStatementBody(CancellationToken cancellationToken);
}
