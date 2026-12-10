// @file FunctionSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Semantic.Symbols.Data;
using ZLinq;

namespace Prism.Semantic.Symbols;

public sealed class FunctionSymbol : Symbol
{
    internal FunctionSymbol(IFunctionSymbolData data)
        : base(data) { }

    internal new IFunctionSymbolData Data => Unsafe.As<IFunctionSymbolData>(base.Data);

    public FunctionKind Kind => Data.Kind;

    public AbiKind AbiKind => Data.AbiKind;

    public bool IsExtern => Data.IsExtern;

    public Symbol? AssociatedSymbol => Data.AssociatedSymbol;

    public TypeSymbol ReturnType => Data.ReturnType;

    public ReceiverQualifier ReceiverQualifier => Data.ReceiverQualifier;

    public TypeSymbol? ReceiverType => Data.ReceiverType;

    public TypeSymbol? LoweredReceiverType => Data.LoweredReceiverType;

    public ImmutableArray<ParameterSymbol> Parameters => Data.Parameters;

    public bool ReturnsVoid => ReturnType.IsVoid;

    public bool IsDefaultDefined => Data.IsDefaultDefined;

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

    public bool IsGeneric => Data is IGenericSymbolData { IsGeneric: true };

    public bool IsConcrete => Data.IsConcrete;

    public int Arity => Data is IGenericSymbolData data ? data.Arity : 0;

    public ImmutableArray<GenericParameterSymbol> GenericParameters =>
        Data is IGenericSymbolData data ? data.GenericParameters : [];

    public ImmutableArray<GenericArgument> GenericArguments =>
        Data is IGenericSymbolData data ? data.GenericArguments : [];

    public FunctionSymbol ConstructedFrom =>
        Data is IGenericSymbolData<FunctionSymbol> { ConstructedFrom: { } constructedFrom } ? constructedFrom : this;

    public FunctionSymbol Construct(params ImmutableArray<GenericArgument> arguments)
    {
        return Data is IGenericSymbolData<FunctionSymbol> data
            ? data.Construct(arguments)
            : throw new InvalidOperationException("Not a generic function");
    }

    public new FunctionSymbol OriginalDefinition => Data.OriginalDefinition;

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
