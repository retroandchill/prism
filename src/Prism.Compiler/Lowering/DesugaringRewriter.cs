// @file DesugaringRewriter.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using Prism.BoundTree;
using Prism.Compiler.Symbols.Synthesized;
using Prism.Constants;
using Prism.Semantic;
using Prism.Semantic.Mappers;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Lowering;

internal sealed class DesugaringRewriter(Compilation compilation, FunctionSymbol containingFunction) : BoundTreeRewriter
{
    private readonly record struct LoweredAssignmentTarget(
        ImmutableArray<BoundStatement> Prelude,
        BoundExpression ReadExpression,
        Func<BoundExpression, BoundStatement> CreateWriteStatement
    );

    public static BoundStatement RewriteBody(
        Compilation compilation,
        FunctionSymbol functionSymbol,
        BoundStatement body
    )
    {
        return new DesugaringRewriter(compilation, functionSymbol).Visit(body);
    }

    protected override BoundExpression VisitUnaryOperation(BoundUnaryOperation node)
    {
        switch (node.Operation)
        {
            case UnaryOperation.Identity:
            case UnaryOperation.Negation:
            case UnaryOperation.LogicalNot:
            case UnaryOperation.BitwiseNot:
                return base.VisitUnaryOperation(node);
            case UnaryOperation.PreIncrement:
                return CreatePrefixOperation(node, BinaryOperation.Addition);
            case UnaryOperation.PreDecrement:
                return CreatePrefixOperation(node, BinaryOperation.Subtraction);
            case UnaryOperation.PostIncrement:
                return CreatePostfixOperation(node, BinaryOperation.Addition);
            case UnaryOperation.PostDecrement:
                return CreatePostfixOperation(node, BinaryOperation.Subtraction);
            default:
                throw new InvalidOperationException("Bad unary operation");
        }
    }

    private BoundExpression CreatePrefixOperation(BoundUnaryOperation node, BinaryOperation operation)
    {
        var integerKind = node.Operand.Type.SpecialType.ToIntegerKind(node.SemanticContext.PointerWidth);
        var constantOne = new BoundLiteral(
            node.SemanticContext,
            node.Syntax,
            node.Operand.Type,
            IntegerConstant.One(integerKind)
        );
        var (prelude, read, writeFactory) = LowerAssignmentTarget(node.Operand);

        var builder = prelude.ToBuilder();

        var oldTemp = new SynthesizedLocalVariableSymbol(compilation, node.Operand.Type, containingFunction);
        var oldDeclaration = new BoundVariableDeclaration(
            node.SemanticContext,
            node.Syntax,
            oldTemp.PublicSymbol,
            read
        );
        builder.Add(oldDeclaration);

        var oldAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, oldTemp.PublicSymbol);
        var binaryOp = new BoundBinaryOperation(
            node.SemanticContext,
            node.Syntax,
            oldTemp.Type,
            oldAccess,
            constantOne,
            operation
        );
        var newTemp = new SynthesizedLocalVariableSymbol(compilation, node.Operand.Type, containingFunction);
        var newDeclaration = new BoundVariableDeclaration(
            node.SemanticContext,
            node.Syntax,
            newTemp.PublicSymbol,
            binaryOp
        );
        builder.Add(newDeclaration);

        var newAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, newTemp.PublicSymbol);
        builder.Add(writeFactory(newAccess));

        return Visit(new BoundSequence(node.SemanticContext, node.Syntax, builder.DrainToImmutable(), newAccess));
    }

    private BoundExpression CreatePostfixOperation(BoundUnaryOperation node, BinaryOperation operation)
    {
        var integerKind = node.Operand.Type.SpecialType.ToIntegerKind(node.SemanticContext.PointerWidth);
        var constantOne = new BoundLiteral(
            node.SemanticContext,
            node.Syntax,
            node.Operand.Type,
            IntegerConstant.One(integerKind)
        );
        var (prelude, read, writeFactory) = LowerAssignmentTarget(node.Operand);

        var builder = prelude.ToBuilder();

        var oldTemp = new SynthesizedLocalVariableSymbol(compilation, node.Operand.Type, containingFunction);
        var oldDeclaration = new BoundVariableDeclaration(
            node.SemanticContext,
            node.Syntax,
            oldTemp.PublicSymbol,
            read
        );
        builder.Add(oldDeclaration);

        var oldAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, oldTemp.PublicSymbol);
        var binaryOp = new BoundBinaryOperation(
            node.SemanticContext,
            node.Syntax,
            oldTemp.Type,
            oldAccess,
            constantOne,
            operation
        );
        var newTemp = new SynthesizedLocalVariableSymbol(compilation, node.Operand.Type, containingFunction);
        var newDeclaration = new BoundVariableDeclaration(
            node.SemanticContext,
            node.Syntax,
            newTemp.PublicSymbol,
            binaryOp
        );
        builder.Add(newDeclaration);

        var newAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, newTemp.PublicSymbol);
        builder.Add(writeFactory(newAccess));

        return Visit(new BoundSequence(node.SemanticContext, node.Syntax, builder.DrainToImmutable(), oldAccess));
    }

    protected override BoundExpression VisitAssignmentOperation(BoundAssignmentOperation node)
    {
        if (node.Operation != AssignmentOperation.Simple)
        {
            var (prelude, read, writeFactory) = LowerAssignmentTarget(node.Left);

            var builder = prelude.ToBuilder();

            var oldTemp = new SynthesizedLocalVariableSymbol(compilation, node.Left.Type, containingFunction);
            var oldDeclaration = new BoundVariableDeclaration(
                node.SemanticContext,
                node.Syntax,
                oldTemp.PublicSymbol,
                read
            );
            builder.Add(oldDeclaration);

            var oldAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, oldTemp.PublicSymbol);
            var binaryOp = new BoundBinaryOperation(
                node.SemanticContext,
                node.Syntax,
                oldTemp.Type,
                oldAccess,
                node.Right,
                node.Operation.ToBinaryOperation()
            );
            var newTemp = new SynthesizedLocalVariableSymbol(compilation, node.Left.Type, containingFunction);
            var newDeclaration = new BoundVariableDeclaration(
                node.SemanticContext,
                node.Syntax,
                newTemp.PublicSymbol,
                binaryOp
            );
            builder.Add(newDeclaration);

            var newAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, newTemp.PublicSymbol);
            builder.Add(writeFactory(newAccess));

            return Visit(new BoundSequence(node.SemanticContext, node.Syntax, builder.DrainToImmutable(), oldAccess));
        }

        if (node.Left is BoundPropertyAccess { SelectedSetter: { } setter } left)
        {
            return new BoundInvocation(
                node.SemanticContext,
                node.Syntax,
                setter,
                left.AccessThroughType,
                left.Owner,
                [node.Right]
            );
        }

        return base.VisitAssignmentOperation(node);
    }

    protected override BoundExpression VisitPropertyAccess(BoundPropertyAccess node)
    {
        Debug.Assert(node.SelectedGetter is not null);

        var call = new BoundInvocation(
            node.SemanticContext,
            node.Syntax,
            node.SelectedGetter,
            node.AccessThroughType,
            node.Owner,
            []
        );
        BoundExpression result = node.SelectedGetter.Kind switch
        {
            FunctionKind.PropertyGetMut => new BoundDereference(
                node.SemanticContext,
                node.Syntax,
                call,
                node.Type,
                true
            ),
            FunctionKind.PropertyGetRef => new BoundDereference(
                node.SemanticContext,
                node.Syntax,
                call,
                node.Type,
                false
            ),
            _ => call,
        };
        return Visit(result);
    }

    private LoweredAssignmentTarget LowerAssignmentTarget(BoundExpression target)
    {
        return target switch
        {
            BoundVariableAccess or BoundParameterAccess => new LoweredAssignmentTarget(
                [],
                target,
                value => new BoundExpressionStatement(
                    target.SemanticContext,
                    target.Syntax,
                    new BoundAssignmentOperation(
                        target.SemanticContext,
                        target.Syntax,
                        target,
                        value,
                        AssignmentOperation.Simple
                    )
                )
            ),
            BoundDereference dereference => LowerDereferenceTarget(dereference),
            BoundPropertyAccess property => LowerPropertyTarget(property),
            _ => throw new InvalidOperationException("Unsupported assignment target"),
        };
    }

    private LoweredAssignmentTarget LowerDereferenceTarget(BoundDereference dereference)
    {
        var referenceType = new ReferenceTypeSymbol(dereference.Type, true, dereference.SemanticContext.PointerWidth);

        var temp = new SynthesizedLocalVariableSymbol(compilation, referenceType, containingFunction);
        var tempAccess = new BoundVariableAccess(dereference.SemanticContext, dereference.Syntax, temp.PublicSymbol);

        var address = new BoundAddressOf(
            dereference.SemanticContext,
            dereference.Syntax,
            dereference,
            referenceType,
            true
        );

        var declaration = new BoundVariableDeclaration(
            dereference.SemanticContext,
            dereference.Syntax,
            temp.PublicSymbol,
            address
        );

        var read = new BoundDereference(
            dereference.SemanticContext,
            dereference.Syntax,
            tempAccess,
            dereference.Type,
            true
        );

        return new LoweredAssignmentTarget([declaration], read, value => new BoundExpressionStatement(
            dereference.SemanticContext,
            dereference.Syntax,
            new BoundAssignmentOperation(
                dereference.SemanticContext,
                dereference.Syntax,
                read,
                value,
                AssignmentOperation.Simple
            )
        ));
    }

    private static bool IsSafeToReuse(BoundExpression expression)
    {
        return expression switch
        {
            BoundVariableAccess => true,
            BoundParameterAccess => true,
            BoundThisExpression => true,
            _ => false,
        };
    }

    private LoweredAssignmentTarget LowerPropertyTarget(BoundPropertyAccess property)
    {
        if (property.SelectedSetter is null && property.SelectedGetter is { Kind: FunctionKind.PropertyGetMut })
        {
            var dereference = new BoundDereference(
                property.SemanticContext,
                property.Syntax,
                property,
                property.Type,
                true
            );
            return LowerDereferenceTarget(dereference);
        }

        if (property.Owner is null || IsSafeToReuse(property.Owner))
        {
            return new LoweredAssignmentTarget([], property, value => new BoundExpressionStatement(
                property.SemanticContext,
                property.Syntax,
                new BoundAssignmentOperation(
                    property.SemanticContext,
                    property.Syntax,
                    property,
                    value,
                    AssignmentOperation.Simple
                )
            ));
        }

        var temp = new SynthesizedLocalVariableSymbol(compilation, property.Owner.Type, containingFunction);
        var tempAccess = new BoundVariableAccess(property.SemanticContext, property.Syntax, temp.PublicSymbol);

        var declaration = new BoundVariableDeclaration(
            property.SemanticContext,
            property.Syntax,
            temp.PublicSymbol,
            property.Owner
        );

        var cachedProperty = property.Update(
            tempAccess,
            property.Symbol,
            property.AccessThroughType,
            property.SelectedGetter,
            property.SelectedSetter
        );

        return new LoweredAssignmentTarget([declaration], cachedProperty, value => new BoundExpressionStatement(
            property.SemanticContext,
            property.Syntax,
            new BoundAssignmentOperation(
                property.SemanticContext,
                property.Syntax,
                cachedProperty,
                value,
                AssignmentOperation.Simple
            )
        ));
    }
}
