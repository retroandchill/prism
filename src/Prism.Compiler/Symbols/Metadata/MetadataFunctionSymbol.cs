// @file MetadataFunctionSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Prism.BoundTree;
using Prism.BoundTree.Symbols;
using Prism.Compiler.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;
using ZLinq;
using FunctionDefinition = Prism.Metadata.Symbols.FunctionDefinition;

namespace Prism.Compiler.Symbols.Metadata;

internal sealed class MetadataFunctionSymbol
    : IFunctionSymbolData,
        ILocatableSymbolData,
        IGenericSymbolData<FunctionSymbol>,
        IAttributeHolderSymbolData<FunctionWellKnownAttributeData>,
        IVisibilityGuardedSymbolData,
        IBoundFunctionSymbolData
{
    private ImmutableArray<AttributeData> _attributes;
    private readonly FunctionDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;
    private BoundFunctionBody? _boundBody;

    public MetadataFunctionSymbol(FunctionDefinition definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
        PublicSymbol = new FunctionSymbol(this);
    }

    public FunctionSymbol PublicSymbol { get; }

    public FunctionSymbol Construct(params ImmutableArray<GenericArgument> arguments)
    {
        return SymbolConstruction.Construct(PublicSymbol, arguments);
    }

    Symbol ISymbolData.PublicSymbol => PublicSymbol;

    public string Name => _definition.Name;
    public ImmutableArray<Location> Locations => ContainingAssembly.Locations;

    public Symbol ContainingSymbol => ContainingMemberContainer;

    public MemberContainerSymbol ContainingMemberContainer
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(
                ref field,
                _containingAssembly.GetOrAddMemberContainer(_definition.Parent),
                null
            );
            return field;
        }
    }
    public AssemblySymbol ContainingAssembly => _containingAssembly.PublicSymbol;

    public bool IsDefaultDefined => _definition.IsDefaultDefined;

    public TypeSymbol ReturnType
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, _containingAssembly.GetReferencedType(_definition.ReturnType), null);
            return field;
        }
    }

    public ReceiverQualifier ReceiverQualifier => _definition.ReceiverQualifier;

    public TypeSymbol? ReceiverType
    {
        get
        {
            if (_definition.ReceiverType is not { } receiver)
                return null;

            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, _containingAssembly.GetReferencedType(receiver), null);
            return field;
        }
    }

    public TypeSymbol? LoweredReceiverType
    {
        get
        {
            if (_definition.LoweredReceiverType is not { } receiver)
                return null;

            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, _containingAssembly.GetReferencedType(receiver), null);
            return field;
        }
    }

    public Symbol? AssociatedSymbol
    {
        get
        {
            if (field is not null)
                return field;

            if (_definition.AssociatedSymbol is null)
                return null;

            Interlocked.CompareExchange(
                ref field,
                _containingAssembly.GetOrAddProperty(_definition.AssociatedSymbol),
                null
            );
            return field;
        }
    }

    public ImmutableArray<ParameterSymbol> Parameters
    {
        get
        {
            if (!field.IsDefault)
                return field;

            var parameters = new ParameterSymbol[_definition.Parameters.Length];
            foreach (var (i, param) in _definition.Parameters.AsValueEnumerable().Index())
            {
                parameters[i] = _containingAssembly.GetOrAddParameter(param);
            }

            ImmutableInterlocked.InterlockedInitialize(
                ref field,
                ImmutableCollectionsMarshal.AsImmutableArray(parameters)
            );
            return field;
        }
    }

    public BoundFunctionBody GetBoundBody(CancellationToken cancellationToken = default)
    {
        return LazyComputation.LazyCompute(ref _boundBody, this, static @this =>
            @this._containingAssembly.GetBoundBody(@this.PublicSymbol, @this._definition)
        );
    }

    public bool IsGeneric => !_definition.GenericParameters.IsEmpty;
    public bool IsConcrete => false;
    public int Arity => _definition.GenericParameters.Length;

    public ImmutableArray<GenericParameterSymbol> GenericParameters
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return
                [
                    .. @this._definition.GenericParameters.Select(p =>
                        @this._containingAssembly.GetOrAddGenericParameter(p)
                    ),
                ];
            }); }
    }

    public ImmutableArray<GenericArgument> GenericArguments
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this.GenericParameters.Select(p => (GenericArgument)p)];
            }); }
    }

    public FunctionKind Kind => _definition.Kind;
    public AbiKind AbiKind => WellKnownAttributeData.Abi;
    public bool IsExtern => _definition.IsExtern;

    public ImmutableArray<AttributeData> GetAttributes()
    {
        if (!_attributes.IsDefault)
            return _attributes;

        ImmutableInterlocked.InterlockedInitialize(ref _attributes, _containingAssembly.GetAttributes(_definition));
        return _attributes;
    }

    public FunctionWellKnownAttributeData WellKnownAttributeData =>
        LazyComputation.LazyCompute(
            ref field,
            PublicSymbol,
            WellKnownAttributeDataBuilder.BuildFunctionWellKnownAttributeData
        );

    public DeclaredVisibility DeclaredVisibility => _definition.Visibility;
    public bool IsFileLocal => _definition.IsFileLocal;
}
