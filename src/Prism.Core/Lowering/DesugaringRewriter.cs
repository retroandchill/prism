// @file DesugaringRewriter.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using Prism.BoundTree;
using Prism.Semantic;
using Prism.Symbols;
using Prism.Symbols.Synthesized;
using Prism.Utils;
using CommonEnumMappers = Prism.Mappers.CommonEnumMappers;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism.Lowering;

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
        return node.Operation switch
        {
            UnaryOperation.Identity
            or UnaryOperation.Negation
            or UnaryOperation.LogicalNot
            or UnaryOperation.BitwiseNot => base.VisitUnaryOperation(node),
            UnaryOperation.PreIncrement => CreatePrefixOperation(node, BinaryOperation.Addition),
            UnaryOperation.PreDecrement => CreatePrefixOperation(node, BinaryOperation.Subtraction),
            UnaryOperation.PostIncrement => CreatePostfixOperation(node, BinaryOperation.Addition),
            UnaryOperation.PostDecrement => CreatePostfixOperation(node, BinaryOperation.Subtraction),
            _ => throw new InvalidOperationException("Bad unary operation"),
        };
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
        var oldDeclaration = new BoundVariableDeclaration(node.SemanticContext, node.Syntax, oldTemp, read);
        builder.Add(oldDeclaration);

        var oldAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, oldTemp);
        var binaryOp = new BoundBinaryOperation(
            node.SemanticContext,
            node.Syntax,
            oldTemp.Type,
            oldAccess,
            constantOne,
            operation
        );
        var newTemp = new SynthesizedLocalVariableSymbol(compilation, node.Operand.Type, containingFunction);
        var newDeclaration = new BoundVariableDeclaration(node.SemanticContext, node.Syntax, newTemp, binaryOp);
        builder.Add(newDeclaration);

        var newAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, newTemp);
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
        var oldDeclaration = new BoundVariableDeclaration(node.SemanticContext, node.Syntax, oldTemp, read);
        builder.Add(oldDeclaration);

        var oldAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, oldTemp);
        var binaryOp = new BoundBinaryOperation(
            node.SemanticContext,
            node.Syntax,
            oldTemp.Type,
            oldAccess,
            constantOne,
            operation
        );
        var newTemp = new SynthesizedLocalVariableSymbol(compilation, node.Operand.Type, containingFunction);
        var newDeclaration = new BoundVariableDeclaration(node.SemanticContext, node.Syntax, newTemp, binaryOp);
        builder.Add(newDeclaration);

        var newAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, newTemp);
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
            var oldDeclaration = new BoundVariableDeclaration(node.SemanticContext, node.Syntax, oldTemp, read);
            builder.Add(oldDeclaration);

            var oldAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, oldTemp);
            var binaryOp = new BoundBinaryOperation(
                node.SemanticContext,
                node.Syntax,
                oldTemp.Type,
                oldAccess,
                node.Right,
                CommonEnumMappers.ToBinaryOperation(node.Operation)
            );
            var newTemp = new SynthesizedLocalVariableSymbol(compilation, node.Left.Type, containingFunction);
            var newDeclaration = new BoundVariableDeclaration(node.SemanticContext, node.Syntax, newTemp, binaryOp);
            builder.Add(newDeclaration);

            var newAccess = new BoundVariableAccess(node.SemanticContext, node.Syntax, newTemp);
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
        return node.Symbol.IntrinsicProperty switch
        {
            IntrinsicProperty.None => VisitDefaultPropertyAccess(node),
            IntrinsicProperty.SliceLength => CreateSliceLength(node),
            _ => throw new InvalidOperationException("Unknown intrinsic kind"),
        };
    }

    private BoundExpression VisitDefaultPropertyAccess(BoundPropertyAccess node)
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

    private BoundExpression CreateSliceLength(BoundPropertyAccess node)
    {
        var owner = node.Owner.RequireNonNull();
        var referenceType = new ReferenceTypeSymbol(owner.Type, false, compilation.PointerWidth);
        var boundAddress = new BoundAddressOf(node.SemanticContext, node.Syntax, owner, referenceType, false);
        return Visit(new BoundSliceLength(node.SemanticContext, node.Syntax, node.Type, boundAddress));
    }

    protected override BoundExpression VisitInvocation(BoundInvocation node)
    {
        return node.Function.IntrinsicFunction switch
        {
            IntrinsicFunction.None => base.VisitInvocation(node),
            IntrinsicFunction.GetSliceData => new BoundSliceData(
                node.SemanticContext,
                node.Syntax,
                node.Type,
                node.Arguments[0]
            ),
            _ => throw new InvalidOperationException("Unknown intrinsic kind"),
        };
    }

    private LoweredAssignmentTarget LowerAssignmentTarget(BoundExpression target)
    {
        return target switch
        {
            BoundVariableAccess { Owner: null } or BoundParameterAccess => new LoweredAssignmentTarget(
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
            BoundPropertyAccess property => LowerPropertyTarget(property),
            _ => LowerAddressableTarget(target),
        };
    }

    private LoweredAssignmentTarget LowerAddressableTarget(BoundExpression expression)
    {
        Debug.Assert(expression.IsAddressable);
        var referenceType = new ReferenceTypeSymbol(expression.Type, true, expression.SemanticContext.PointerWidth);

        var temp = new SynthesizedLocalVariableSymbol(compilation, referenceType, containingFunction);
        var tempAccess = new BoundVariableAccess(expression.SemanticContext, expression.Syntax, temp);

        var address = new BoundAddressOf(
            expression.SemanticContext,
            expression.Syntax,
            expression,
            referenceType,
            true
        );

        var declaration = new BoundVariableDeclaration(expression.SemanticContext, expression.Syntax, temp, address);

        var read = new BoundDereference(
            expression.SemanticContext,
            expression.Syntax,
            tempAccess,
            expression.Type,
            true
        );

        return new LoweredAssignmentTarget([declaration], read, value => new BoundExpressionStatement(
            expression.SemanticContext,
            expression.Syntax,
            new BoundAssignmentOperation(
                expression.SemanticContext,
                expression.Syntax,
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
            return LowerAddressableTarget(property);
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
        var tempAccess = new BoundVariableAccess(property.SemanticContext, property.Syntax, temp);

        var declaration = new BoundVariableDeclaration(property.SemanticContext, property.Syntax, temp, property.Owner);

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

    protected override BoundExpression VisitNewExpression(BoundNewExpression node)
    {
        if (node.Arguments.IsEmpty && node.Constructor.IsDefaultDefined)
        {
            // If we have no initializers, we can just return a default expression
            if (node.Initializers.IsEmpty)
            {
                return Visit(new BoundDefaultExpression(node.SemanticContext, node.Syntax, node.Type));
            }

            if (
                node.Initializers.All(x =>
                    x
                        is BoundAssignmentOperation
                        {
                            Left: BoundVariableAccess
                                or BoundPropertyAccess
                                {
                                    Symbol: { BackingField: not null, SetMethod.IsDefaultDefined: true }
                                }
                        }
                )
            )
            {
                // Special case where we do full aggregate initialization
                var lookup = node
                    .Initializers.Cast<BoundAssignmentOperation>()
                    .ToDictionary(
                        x =>
                            x.Left switch
                            {
                                BoundVariableAccess variableAccess => variableAccess.Symbol,
                                BoundPropertyAccess propertyAccess =>
                                    propertyAccess.Symbol.BackingField.RequireNonNull(),
                                _ => throw new InvalidOperationException("Unexpected initializer left-hand side"),
                            },
                        x => x
                    );

                var builder = ImmutableArray.CreateBuilder<BoundStatement>();
                var temp = new SynthesizedLocalVariableSymbol(compilation, node.Type, containingFunction);
                var declaration = new BoundVariableDeclaration(node.SemanticContext, node.Syntax, temp, null);
                builder.Add(declaration);
                var accessTemp = new BoundVariableAccess(node.SemanticContext, node.Syntax, temp);
                var type = node.Type;

                var initializers = ImmutableArray.CreateBuilder<BoundExpression>();
                foreach (var field in type.GetMembers<VariableSymbol>().Where(v => v.IsInstance))
                {
                    if (lookup.TryGetValue(field, out var value))
                    {
                        initializers.Add(
                            value.Update(
                                new BoundVariableAccess(value.Left.SemanticContext, value.Left.Syntax, field),
                                value.Right,
                                value.Operation
                            )
                        );
                    }
                    else
                    {
                        var boundInitializer = field.GetBoundInitializer();
                        BoundExpression initializer;
                        if (boundInitializer.Initializer is not null)
                        {
                            initializer = boundInitializer.Initializer;
                        }
                        else
                        {
                            initializer = new BoundDefaultExpression(node.SemanticContext, node.Syntax, field.Type);
                        }

                        var access = new BoundVariableAccess(node.SemanticContext, node.Syntax, field);
                        initializers.Add(
                            new BoundAssignmentOperation(
                                node.SemanticContext,
                                node.Syntax,
                                access,
                                initializer,
                                AssignmentOperation.Simple
                            )
                        );
                    }
                }

                var initStatement = new BoundInitStatement(
                    node.SemanticContext,
                    node.Syntax,
                    accessTemp,
                    initializers.DrainToImmutable()
                );
                builder.Add(initStatement);

                return Visit(
                    new BoundSequence(node.SemanticContext, node.Syntax, builder.DrainToImmutable(), accessTemp)
                );
            }
        }

        if (!node.Initializers.IsEmpty)
        {
            var builder = ImmutableArray.CreateBuilder<BoundStatement>();
            var temp = new SynthesizedLocalVariableSymbol(compilation, node.Type, containingFunction);
            var declaration = new BoundVariableDeclaration(
                node.SemanticContext,
                node.Syntax,
                temp,
                new BoundNewExpression(node.SemanticContext, node.Syntax, node.Type, node.Constructor, node.Arguments)
            );
            builder.Add(declaration);
            var accessTemp = new BoundVariableAccess(node.SemanticContext, node.Syntax, temp);

            foreach (var initializer in node.Initializers)
            {
                if (initializer is not BoundAssignmentOperation assignment)
                {
                    builder.Add(
                        new BoundExpressionStatement(initializer.SemanticContext, initializer.Syntax, initializer)
                    );
                    continue;
                }

                switch (assignment.Left)
                {
                    case BoundVariableAccess variable:
                    {
                        var fieldAccess = variable.Update(accessTemp, variable.Symbol);
                        assignment = assignment.Update(fieldAccess, assignment.Right, AssignmentOperation.Simple);
                        break;
                    }
                    case BoundPropertyAccess property:
                    {
                        var propertyAccess = property.Update(
                            accessTemp,
                            property.Symbol,
                            property.AccessThroughType,
                            property.SelectedGetter,
                            property.SelectedSetter
                        );
                        assignment = assignment.Update(propertyAccess, assignment.Right, AssignmentOperation.Simple);
                        break;
                    }
                }

                builder.Add(new BoundExpressionStatement(initializer.SemanticContext, initializer.Syntax, assignment));
            }

            return Visit(new BoundSequence(node.SemanticContext, node.Syntax, builder.DrainToImmutable(), accessTemp));
        }

        return base.VisitNewExpression(node);
    }
}
