// @file FunctionSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.BoundTree;
using Prism.Semantic;
using Prism.Symbols.Generics;
using Prism.Utils;
using ZLinq;

namespace Prism.Symbols;

public abstract class FunctionSymbol : Symbol
{
    public abstract FunctionKind Kind { get; }

    public abstract AbiKind AbiKind { get; }

    public abstract bool IsExtern { get; }

    public virtual Symbol? AssociatedSymbol => null;

    public abstract TypeSymbol ReturnType { get; }

    public abstract ReceiverQualifier ReceiverQualifier { get; }

    public abstract TypeSymbol? ReceiverType { get; }

    public virtual TypeSymbol? LoweredReceiverType => ReceiverType;

    public abstract ImmutableArray<ParameterSymbol> Parameters { get; }

    public bool ReturnsVoid => ReturnType.IsVoid;

    public abstract bool IsDefaultDefined { get; }

    internal ImmutableArray<TypeSymbol> ParameterTypes
    {
        get
        {
            if (!field.IsDefault)
                return field;

            ImmutableInterlocked.InterlockedInitialize(ref field, [.. Parameters.Select(p => p.Type)]);
            return field;
        }
    }

    public virtual bool IsGeneric => false;

    public abstract bool IsConcrete { get; }

    public virtual int Arity => 0;

    public virtual ImmutableArray<GenericParameterSymbol> GenericParameters => [];

    public virtual ImmutableArray<GenericArgument> GenericArguments => [];

    public virtual FunctionSymbol ConstructedFrom => this;

    public FunctionSymbol Construct(params ImmutableArray<GenericArgument> arguments)
    {
        if (!ReferenceEquals(this, ConstructedFrom) || !IsGeneric)
            throw new InvalidOperationException();

        var parameters = GenericParameters;
        ArgumentOutOfRangeException.ThrowIfNotEqual(parameters.Length, arguments.Length, nameof(arguments));

        if (SymbolConstruction.GenericParametersMatchGenericArguments(parameters, arguments))
            return this;

        SymbolConstruction.ThrowIfArgTypesMismatch(parameters, arguments);
        return new ConstructedFunctionSymbol(this, arguments);
    }

    internal virtual bool ShouldEmit(CancellationToken cancellationToken = default)
    {
        return true;
    }

    public new FunctionSymbol OriginalDefinition => GetOriginalDefinition();

    protected override FunctionSymbol GetOriginalDefinition() => this;

    internal FunctionWellKnownAttributeData WellKnownAttributeData =>
        LazyComputation.LazyCompute(ref field, this, WellKnownAttributeDataBuilder.BuildFunctionWellKnownAttributeData);

    internal IntrinsicFunction IntrinsicFunction => WellKnownAttributeData.IntrinsicKind;

    internal bool IsIntrinsic => IntrinsicFunction != IntrinsicFunction.None;

    internal Inlining? InliningMode => WellKnownAttributeData.Inlining;

    internal string? LinkageName => WellKnownAttributeData.LinkageName;

    internal virtual BoundFunctionBody GetBoundBody(CancellationToken cancellationToken = default)
    {
        return new BoundFunctionBody(this, null, []);
    }

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        if (ContainingSymbol is not null and not AssemblySymbol and NamespaceSymbol { IsGlobal: false })
        {
            ContainingSymbol.WriteDisplayString(ref builder);
            builder.Append("::");
        }

        builder.Append(Name);
        builder.Append('(');
        foreach (var (i, param) in Parameters.AsValueEnumerable().Index())
        {
            if (i > 0)
                builder.Append(", ");

            param.WriteDisplayString(ref builder);
        }
        builder.Append(')');
        if (ReturnsVoid)
            return;

        builder.Append(": ");
        ReturnType.WriteDisplayString(ref builder);
    }
}
