// @file SourcePropertyAccessorSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Prism.Compiler.Binding;
using Prism.Compiler.Symbols.Synthesized;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;
using Prism.Utils;
using ZLinq;

namespace Prism.Compiler.Symbols.Source;

internal enum AccessorKind : byte
{
    GetValue,
    GetRef,
    GetMut,
    Take,
    Set,
}

internal sealed class SourcePropertyAccessorSymbol : SourceFunctionSymbolBase, IFunctionSymbolData
{
    private readonly PropertySymbol _associatedProperty;
    private readonly AccessorKind _accessorKind;

    public SourcePropertyAccessorSymbol(
        Compilation compilation,
        string name,
        PropertySymbol associatedProperty,
        PropertyDeclarationBaseSyntax syntax
    )
        : base(compilation, associatedProperty.ContainingMemberContainer.RequireNonNull(), syntax)
    {
        Debug.Assert(syntax.ExpressionBody is not null);
        _associatedProperty = associatedProperty;

        _accessorKind = AccessorKind.GetValue;

        Name = name;
    }

    public SourcePropertyAccessorSymbol(
        Compilation compilation,
        string name,
        AccessorKind kind,
        PropertySymbol associatedProperty,
        AccessorDeclarationSyntax syntax
    )
        : base(compilation, associatedProperty.ContainingMemberContainer.RequireNonNull(), syntax)
    {
        _associatedProperty = associatedProperty;
        _accessorKind = kind;

        Name = name;
    }

    public override string Name { get; }

    protected override Location NameLocation =>
        Syntax switch
        {
            AccessorDeclarationSyntax a => a.Keyword.Location,
            PropertyDeclarationSyntax p => p.Identifier.Location,
            IndexerDeclarationSyntax i => i.Keyword.Location,
            _ => throw new InvalidOperationException("Unexpected syntax"),
        };

    public override FunctionKind Kind
    {
        get
        {
            return _accessorKind switch
            {
                AccessorKind.GetValue => FunctionKind.PropertyGet,
                AccessorKind.GetRef => FunctionKind.PropertyGetRef,
                AccessorKind.GetMut => FunctionKind.PropertyGetMut,
                AccessorKind.Take => FunctionKind.PropertyTake,
                AccessorKind.Set => FunctionKind.PropertySet,
                _ => throw new InvalidOperationException("Unexpected accessor kind"),
            };
        }
    }

    public Symbol AssociatedSymbol => _associatedProperty;
    public override bool IsDefaultDefined => Syntax is AccessorDeclarationSyntax { Body: null, ExpressionBody: null };

    protected override TypeSymbol ComputeReturnType(BindingContext context)
    {
        return _accessorKind switch
        {
            AccessorKind.GetValue or AccessorKind.Take => _associatedProperty.Type,
            AccessorKind.GetRef => DeclaringCompilation.CreateReferenceTypeSymbol(_associatedProperty.Type),
            AccessorKind.GetMut => DeclaringCompilation.CreateReferenceTypeSymbol(_associatedProperty.Type, true),
            AccessorKind.Set => DeclaringCompilation.GetSpecialType(SpecialType.Void),
            _ => throw new InvalidOperationException("Unexpected accessor kind"),
        };
    }

    protected override TypeSymbol ComputeReceiverType(TypeSymbol containerType)
    {
        return _accessorKind switch
        {
            AccessorKind.GetValue or AccessorKind.GetRef => DeclaringCompilation.CreateReferenceTypeSymbol(
                containerType
            ),
            AccessorKind.GetMut or AccessorKind.Set => DeclaringCompilation.CreateReferenceTypeSymbol(
                containerType,
                true
            ),
            AccessorKind.Take => containerType,
            _ => throw new InvalidOperationException("Unexpected accessor kind"),
        };
    }

    protected override ImmutableArray<ParameterSymbol> ComputeParameters(BindingContext context)
    {
        var parameterCount = _associatedProperty.Parameters.Length + (_accessorKind == AccessorKind.Set ? 1 : 0);
        var parameters = new ParameterSymbol[parameterCount];

        foreach (var (i, parameter) in _associatedProperty.Parameters.AsValueEnumerable().Index())
        {
            parameters[i] = new SourceAccessorParameterSymbol(parameter, PublicSymbol).PublicSymbol;
        }

        if (_accessorKind == AccessorKind.Set)
        {
            parameters[^1] = new SynthesizedValueParameterSymbol(
                DeclaringCompilation,
                PublicSymbol,
                _associatedProperty,
                parameters.Length - 1
            ).PublicSymbol;
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(parameters);
    }

    protected override void SynthesizeAttribute(ImmutableArray<AttributeData>.Builder builder)
    {
        var hasInlineAttribute = false;
        foreach (var attribute in builder)
        {
            var actualType = (NamedTypeSymbol)attribute.Attribute.UnwrapTypeAlias();
            if (actualType.WellKnownAttribute == WellKnownAttribute.Inline)
            {
                hasInlineAttribute = true;
            }
        }

        if (IsDefaultDefined && !hasInlineAttribute)
        {
            AddInlineAttribute(builder);
        }
    }

    protected override void FunctionChecks(BindingContext context)
    {
        // None so far
    }
}
