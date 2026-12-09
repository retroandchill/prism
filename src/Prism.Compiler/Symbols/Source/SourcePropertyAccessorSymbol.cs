// @file SourcePropertyAccessorSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Prism.BoundTree;
using Prism.Compiler.Binding;
using Prism.Compiler.Semantic;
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

    private readonly union BodySyntax(PropertyDeclarationBaseSyntax, AccessorDeclarationSyntax);

    public SourcePropertyAccessorSymbol(
        Compilation compilation,
        string name,
        PropertySymbol associatedProperty,
        PropertyDeclarationBaseSyntax syntax
    )
        : base(compilation, associatedProperty.ContainingMemberContainer.RequireNonNull(), syntax, false)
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

    private new BodySyntax Syntax
    {
        get
        {
            var syntax = base.Syntax;
            return Unsafe.As<DeclarationSyntax, BodySyntax>(ref syntax);
        }
    }

    public override string Name { get; }

    protected override Location NameLocation =>
        Syntax switch
        {
            AccessorDeclarationSyntax a => a.Keyword.Location,
            PropertyDeclarationSyntax p => p.Identifier.Location,
            IndexerDeclarationSyntax i => i.Keyword.Location,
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

    protected override BoundStatement? GenerateStatementBody(
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        return Syntax switch
        {
            AccessorDeclarationSyntax syntax => GenerateAccessorSyntax(syntax, context, cancellationToken),
            PropertyDeclarationBaseSyntax syntax => GenerateExpressionBodySyntax(syntax, context, cancellationToken),
        };
    }

    private BoundStatement? GenerateAccessorSyntax(
        AccessorDeclarationSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var binderFactory = DeclaringCompilation.GetBinderFactory(syntax.SyntaxTree);

        if (syntax.Body is not null)
        {
            var binder = binderFactory.GetBinder(syntax.Body);
            return binder.BindStatement(syntax.Body, ReturnType, context, cancellationToken);
        }

        if (syntax.ExpressionBody is null)
            return GenerateAutomaticPropertyAccessor(binderFactory, syntax);

        var expressionBinder = binderFactory.GetBinder(syntax.ExpressionBody);
        return expressionBinder.BindExpressionBody(syntax.ExpressionBody, ReturnType, context, cancellationToken);
    }

    private BoundStatement? GenerateAutomaticPropertyAccessor(
        BinderFactory binderFactory,
        AccessorDeclarationSyntax syntax
    )
    {
        if (_associatedProperty.IsIndexer || _associatedProperty.IntrinsicProperty != IntrinsicProperty.None)
            return null;

        var binder = binderFactory.GetBinder(syntax);
        var implicitThis = binder.TryGetImplicitReceiver();
        Debug.Assert(implicitThis is not null);

        // TODO: We need to do the automatic dereference a bit differently
        if (_accessorKind != AccessorKind.Take)
        {
            implicitThis = new BoundDereference(
                DeclaringCompilation,
                syntax,
                implicitThis,
                _associatedProperty.Type,
                true
            );
        }

        var backingField = _associatedProperty.BackingField;
        Debug.Assert(backingField is not null);
        var fieldAccess = new BoundVariableAccess(DeclaringCompilation, syntax, implicitThis, backingField);
        switch (_accessorKind)
        {
            case AccessorKind.Set:
            {
                var valueParamAccess = new BoundParameterAccess(DeclaringCompilation, syntax, Parameters[0]);
                var assignment = new BoundAssignmentOperation(
                    DeclaringCompilation,
                    syntax,
                    fieldAccess,
                    valueParamAccess,
                    AssignmentOperation.Simple
                );
                return new BoundExpressionStatement(DeclaringCompilation, syntax, assignment);
            }
            case AccessorKind.GetRef:
            {
                var reference = new BoundAddressOf(DeclaringCompilation, syntax, fieldAccess, ReturnType, false);
                return new BoundReturnStatement(DeclaringCompilation, syntax, reference);
            }
            case AccessorKind.GetMut:
            {
                var reference = new BoundAddressOf(DeclaringCompilation, syntax, fieldAccess, ReturnType, true);
                return new BoundReturnStatement(DeclaringCompilation, syntax, reference);
            }
            case AccessorKind.GetValue:
            case AccessorKind.Take:
                return new BoundReturnStatement(DeclaringCompilation, syntax, fieldAccess);
            default:
                throw new InvalidOperationException("Not a valid type for this function");
        }
    }

    private BoundStatement GenerateExpressionBodySyntax(
        PropertyDeclarationBaseSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var binderFactory = DeclaringCompilation.GetBinderFactory(syntax.SyntaxTree);
        Debug.Assert(syntax.ExpressionBody is not null);
        var binder = binderFactory.GetBinder(syntax.ExpressionBody);
        return binder.BindExpressionBody(syntax.ExpressionBody, ReturnType, context, cancellationToken);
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
