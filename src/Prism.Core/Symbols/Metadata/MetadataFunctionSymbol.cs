// @file MetadataFunctionSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Prism.BoundTree;
using Prism.Utils;
using ZLinq;
using FunctionDefinition = Prism.Metadata.Symbols.FunctionDefinition;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataFunctionSymbol : FunctionSymbol
{
    private ImmutableArray<AttributeData> _attributes;
    private readonly FunctionDefinition _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;
    private BoundFunctionBody? _boundBody;

    public MetadataFunctionSymbol(FunctionDefinition definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
    }

    public override string Name => _definition.Name;
    public override ImmutableArray<Location> Locations => ContainingAssembly.Locations;

    public override Symbol ContainingSymbol => ContainingMemberContainer;

    public override MemberContainerSymbol ContainingMemberContainer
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
    public override AssemblySymbol ContainingAssembly => _containingAssembly;

    public override bool IsDefaultDefined => _definition.IsDefaultDefined;

    public override TypeSymbol ReturnType
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, _containingAssembly.GetReferencedType(_definition.ReturnType), null);
            return field;
        }
    }

    public override ReceiverQualifier ReceiverQualifier => _definition.ReceiverQualifier;

    public override TypeSymbol? ReceiverType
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

    public override TypeSymbol? LoweredReceiverType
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

    public override Symbol? AssociatedSymbol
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

    public override ImmutableArray<ParameterSymbol> Parameters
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

    internal override BoundFunctionBody GetBoundBody(CancellationToken cancellationToken = default)
    {
        return LazyComputation.LazyCompute(ref _boundBody, this, static @this =>
            @this._containingAssembly.GetBoundBody(@this, @this._definition)
        );
    }

    public override bool IsGeneric => !_definition.GenericParameters.IsEmpty;
    public override bool IsConcrete => false;
    public override int Arity => _definition.GenericParameters.Length;

    public override ImmutableArray<GenericParameterSymbol> GenericParameters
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

    public override ImmutableArray<GenericArgument> GenericArguments
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this.GenericParameters.Select(p => (GenericArgument)p)];
            }); }
    }

    public override FunctionKind Kind => _definition.Kind;
    public override AbiKind AbiKind => WellKnownAttributeData.Abi;
    public override bool IsExtern => _definition.IsExtern;

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        if (!_attributes.IsDefault)
            return _attributes;

        ImmutableInterlocked.InterlockedInitialize(ref _attributes, _containingAssembly.GetAttributes(_definition));
        return _attributes;
    }

    public override Accessibility DeclaredAccessibility => _definition.Accessibility;
    public override bool IsFileLocal => _definition.IsFileLocal;
}
