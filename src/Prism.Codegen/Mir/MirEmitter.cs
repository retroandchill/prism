// @file Emitter.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using ConcurrentCollections;
using Prism.BoundTree;
using Prism.BoundTree.Symbols;
using Prism.Compiler;
using Prism.Compiler.Codegen;
using Prism.Compiler.Semantic;
using Prism.Compiler.Symbols;
using Prism.Constants;
using Prism.Mir;
using Prism.Semantic;
using Prism.Semantic.Mappers;
using Prism.Semantic.Symbols;
using Prism.Utils;

namespace Prism.Codegen.Mir;

internal sealed class MirEmitter : IMirEmitter
{
    private readonly Compilation _compilation;
    private readonly ConstantOperand _nullVoid;
    private readonly ConstantOperand _true;
    private readonly ConstantOperand _false;
    private readonly ImmutableArray<ConstantOperand> _integerOnes;
    private readonly ImmutableArray<ConstantOperand> _floatOnes;

    private FunctionSymbol? _entryPoint;
    private readonly ConcurrentBag<VariableSymbol> _globalVariables = [];
    private readonly ConcurrentDictionary<FunctionSymbol, Function> _functions = [];
    private readonly ConcurrentHashSet<FunctionSymbol> _seenGenericInstantiations = [];
    private readonly ConcurrentQueue<FunctionSymbol> _genericInstantiationQueue = [];

    public MirEmitter(Compilation compilation)
    {
        _compilation = compilation;

        var voidType = _compilation.GetSpecialType(SpecialType.Void);
        _nullVoid = new ConstantOperand(new NullConstant(), voidType);

        var boolType = _compilation.GetSpecialType(SpecialType.Bool);
        _true = new ConstantOperand(true, boolType);
        _false = new ConstantOperand(false, boolType);

        const int integerRange = SpecialType.USize - SpecialType.I8 + 1;
        var integerOnes = new ConstantOperand[integerRange];

        for (var specialType = SpecialType.I8; specialType <= SpecialType.USize; specialType++)
        {
            var kind = specialType.ToIntegerKind(_compilation.Settings.PointerWidth);
            var i = specialType - SpecialType.I8;
            var typeSymbol = _compilation.GetSpecialType(specialType);
            integerOnes[i] = new ConstantOperand(IntegerConstant.One(kind), typeSymbol);
        }

        _integerOnes = ImmutableCollectionsMarshal.AsImmutableArray(integerOnes);

        var f32 = _compilation.GetSpecialType(SpecialType.F32);
        var f64 = _compilation.GetSpecialType(SpecialType.F64);

        _floatOnes =
        [
            new ConstantOperand(new FloatConstant(1.0F), f32),
            new ConstantOperand(new FloatConstant(1.0D), f64),
        ];
    }

    private enum UnaryResultKind : byte
    {
        Prefix,
        Postfix,
    }

    private enum UnaryArithmeticKind : byte
    {
        Increment,
        Decrement,
    }

    private enum LogicalOperation : byte
    {
        And,
        Or,
    }

    public void RegisterGlobalVariable(
        BoundVariableInitializer initializer,
        CancellationToken cancellationToken = default
    )
    {
        if (initializer.HasErrors || initializer.Initializer is null)
        {
            throw new InvalidOperationException("Invalid variable initializer passed to MIR Emission");
        }

        _globalVariables.Add(initializer.Variable);
    }

    public void EmitFunctionBody(BoundFunctionBody boundBody, CancellationToken cancellationToken = default)
    {
        if (boundBody.HasErrors || boundBody.Body is null)
        {
            throw new InvalidOperationException("Invalid function body passed to MIR Emission");
        }

        var builder = new FunctionBuilder(boundBody.Function);
        var context = new EmissionContext(builder);
        EmitStatement(boundBody.Body, context, cancellationToken);

        if (!context.CurrentBlock.IsTerminated && boundBody.Function.ReturnsVoid)
        {
            context.CurrentBlock.SetReturnTerminator();
        }

        _functions.TryAdd(boundBody.Function, builder.Build());
    }

    public void RegisterEntryPoint(FunctionSymbol functionSymbol)
    {
        if (Interlocked.CompareExchange(ref _entryPoint, functionSymbol, null) is not null)
        {
            throw new InvalidOperationException("Entry point already registered");
        }
    }

    public Module BuildModule(CancellationToken cancellationToken = default)
    {
        EmitGenericInstantiations(cancellationToken);

        var variables = _globalVariables.OrderBy(x => x.GetLexicalSortKey()).ToImmutableArray();

        var functions = _functions.OrderBy(x => x.Key.GetLexicalSortKey()).Select(x => x.Value).ToImmutableArray();

        return new Module(variables, functions, _entryPoint);
    }

    private void EmitGenericInstantiations(CancellationToken cancellationToken)
    {
        while (_genericInstantiationQueue.TryDequeue(out var function))
        {
            var body = function.GetBoundBody(cancellationToken);
            if (!body.HasBody)
                continue;

            EmitFunctionBody(body, cancellationToken);
        }
    }

    private void EnqueueGenericInstantiation(FunctionSymbol function)
    {
        Debug.Assert(function.IsConcrete);
        if (!_seenGenericInstantiations.Add(function))
            return;

        _genericInstantiationQueue.Enqueue(function);
    }

    private void EmitStatement(BoundStatement statement, EmissionContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        switch (statement)
        {
            case BoundBlock boundBlock:
                EmitBlock(boundBlock, context, cancellationToken);
                break;
            case BoundVariableDeclaration boundVariableDeclaration:
                EmitLocal(boundVariableDeclaration, context, cancellationToken);
                break;
            case BoundExpressionStatement boundExpressionStatement:
                EmitExpressionStatement(boundExpressionStatement, context, cancellationToken);
                break;
            case BoundReturnStatement boundReturnStatement:
                EmitReturn(boundReturnStatement, context, cancellationToken);
                break;
            case BoundIfStatement boundIfStatement:
                EmitIfStatement(boundIfStatement, context, cancellationToken);
                break;
            case BoundWhileStatement boundWhileStatement:
                EmitWhileStatement(boundWhileStatement, context, cancellationToken);
                break;
            case BoundLoopStatement boundLoopStatement:
                EmitLoopStatement(boundLoopStatement, context, cancellationToken);
                break;
            case BoundForStatement boundForStatement:
                EmitForLoop(boundForStatement, context, cancellationToken);
                break;
            case BoundBreakStatement boundBreakStatement:
                EmitBreakStatement(boundBreakStatement, context);
                break;
            case BoundContinueStatement boundContinueStatement:
                EmitContinueStatement(boundContinueStatement, context);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(statement));
        }
    }

    private void EmitBlock(BoundBlock block, EmissionContext context, CancellationToken cancellationToken)
    {
        context.EnterScope();
        foreach (var statement in block.Statements)
        {
            EmitStatement(statement, context, cancellationToken);
        }

        context.ExitScope();
    }

    private void EmitLocal(
        BoundVariableDeclaration declaration,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var (_, place) = context.BindLocal(declaration.Variable);
        if (declaration.Initializer is null)
            return;

        var lifetime = context.CreateExpressionLifetime();
        EmitExpression(place, declaration.Initializer, lifetime, context, cancellationToken);
        lifetime.EmitCleanup();
    }

    private void EmitExpressionStatement(
        BoundExpressionStatement statement,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var lifetime = context.CreateExpressionLifetime();
        _ = EmitExpression(statement.Expression, lifetime, context, cancellationToken);
        lifetime.EmitCleanup();
    }

    private void EmitReturn(
        BoundReturnStatement statement,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        if (statement.Expression is not null)
        {
            Debug.Assert(context.ReturnPlace is not null);
            var lifetime = context.CreateExpressionLifetime();
            EmitExpression(context.ReturnPlace, statement.Expression, lifetime, context, cancellationToken);
            lifetime.EmitCleanup();
        }

        context.EmitEarlyReturnExit();
        context.CurrentBlock.SetReturnTerminator();
    }

    private void EmitIfStatement(
        BoundIfStatement statement,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var thenBlock = context.AddBlock("then.cond");
        var elseBlock = context.AddDetachedBlock("else.cond");
        var mergeBlock = context.AddDetachedBlock("cond.merge");

        var (conditionLifetime, condition) = EmitConditionCheck(statement.Condition, context, cancellationToken);
        context.CurrentBlock.SetBranchTerminator(condition, thenBlock, elseBlock);

        var thenFallsThrough = false;
        context.CurrentBlock = thenBlock;
        conditionLifetime.EmitCleanup();
        EmitStatement(statement.ThenStatement, context, cancellationToken);
        if (!context.CurrentBlock.IsTerminated)
        {
            context.CurrentBlock.SetGotoTerminator(mergeBlock);
            thenFallsThrough = true;
        }

        var elseFallsThrough = false;
        context.AddBlock(elseBlock);
        context.CurrentBlock = elseBlock;
        conditionLifetime.EmitCleanup();
        if (statement.ElseStatement is not null)
        {
            EmitStatement(statement.ElseStatement, context, cancellationToken);
        }

        if (!context.CurrentBlock.IsTerminated)
        {
            context.CurrentBlock.SetGotoTerminator(mergeBlock);
            elseFallsThrough = true;
        }

        if (!thenFallsThrough && !elseFallsThrough && statement.ElseStatement is not null)
            return;

        context.AddBlock(mergeBlock);
        context.CurrentBlock = mergeBlock;
    }

    private (ExpressionLifetime, Operand) EmitConditionCheck(
        BoundExpression condition,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        Debug.Assert(condition.Type.SpecialType == SpecialType.Bool);
        var conditionLifetime = context.CreateExpressionLifetime();
        var (_, place) = context.CreateTemporary(condition.Type, conditionLifetime);
        var lifetime = context.CreateExpressionLifetime();
        EmitExpression(place, condition, lifetime, context, cancellationToken);
        return (conditionLifetime, new MoveOperand(place));
    }

    private void EmitWhileStatement(
        BoundWhileStatement statement,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var loopHead = context.AddBlock("loop.head");
        var loopBody = context.AddDetachedBlock("loop.body");
        var loopCondFalse = context.AddDetachedBlock("loop.cond.false");
        var loopTail = context.AddDetachedBlock("loop.tail");
        context.BindLoop(statement.Label, loopTail, loopHead);

        context.CurrentBlock.SetGotoTerminator(loopHead);
        context.CurrentBlock = loopHead;
        var (conditionLifetime, condition) = EmitConditionCheck(statement.Condition, context, cancellationToken);
        context.CurrentBlock.SetBranchTerminator(condition, loopBody, loopCondFalse);

        context.AddBlock(loopBody);
        context.CurrentBlock = loopBody;
        conditionLifetime.EmitCleanup();
        EmitStatement(statement.Body, context, cancellationToken);
        if (!context.CurrentBlock.IsTerminated)
        {
            context.CurrentBlock.SetGotoTerminator(loopHead);
        }

        context.AddBlock(loopCondFalse);
        context.CurrentBlock = loopCondFalse;
        conditionLifetime.EmitCleanup();
        context.CurrentBlock.SetGotoTerminator(loopTail);

        context.AddBlock(loopTail);
        context.CurrentBlock = loopTail;
    }

    private void EmitLoopStatement(
        BoundLoopStatement statement,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var loopHead = context.AddBlock("loop.head");
        var loopTail = context.AddDetachedBlock("loop.tail");
        context.BindLoop(statement.Label, loopTail, loopHead);

        context.CurrentBlock.SetGotoTerminator(loopHead);
        context.CurrentBlock = loopHead;
        EmitStatement(statement.Body, context, cancellationToken);
        if (!context.CurrentBlock.IsTerminated)
        {
            context.CurrentBlock.SetGotoTerminator(loopHead);
        }

        context.AddBlock(loopTail);
        context.CurrentBlock = loopTail;
    }

    private void EmitForLoop(BoundForStatement loop, EmissionContext context, CancellationToken cancellationToken)
    {
        var loopHead = context.AddBlock("loop.head");
        var loopBody = loop.Condition is not null ? context.AddDetachedBlock("loop.body") : null;
        var loopCondFalse = loop.Condition is not null ? context.AddDetachedBlock("loop.cond.false") : null;
        var loopIncrement = loop.Incrementors.Length > 0 ? context.AddDetachedBlock("loop.increment") : null;
        var loopTail = context.AddDetachedBlock("loop.tail");
        context.BindLoop(loop.Label, loopTail, loopIncrement ?? loopHead);

        context.EnterScope();
        if (loop.Variable is not null)
        {
            EmitLocal(loop.Variable, context, cancellationToken);
        }

        foreach (var initializer in loop.Initializers)
        {
            var lifetime = context.CreateExpressionLifetime();
            EmitExpression(initializer, lifetime, context, cancellationToken);
            lifetime.EmitCleanup();
        }

        context.CurrentBlock.SetGotoTerminator(loopHead);
        context.CurrentBlock = loopHead;
        if (loopBody is not null)
        {
            Debug.Assert(loopCondFalse is not null);
            Debug.Assert(loop.Condition is not null);
            var (conditionLifetime, condition) = EmitConditionCheck(loop.Condition, context, cancellationToken);
            context.CurrentBlock.SetBranchTerminator(condition, loopBody, loopCondFalse);

            // We do it this way so the displayed order is body, then cond.false, but we want to emit the cleanup here first
            context.AddBlock(loopBody);

            context.AddBlock(loopCondFalse);
            context.CurrentBlock = loopCondFalse;
            conditionLifetime.EmitCleanup();
            context.CurrentBlock.SetGotoTerminator(loopTail);

            context.CurrentBlock = loopBody;
        }

        EmitStatement(loop.Body, context, cancellationToken);

        if (!context.CurrentBlock.IsTerminated)
        {
            if (loopIncrement is not null)
            {
                context.CurrentBlock.SetGotoTerminator(loopIncrement);

                context.AddBlock(loopIncrement);
                context.CurrentBlock = loopIncrement;
                foreach (var incrementor in loop.Incrementors)
                {
                    var lifetime = context.CreateExpressionLifetime();
                    EmitExpression(incrementor, lifetime, context, cancellationToken);
                    lifetime.EmitCleanup();
                }
            }

            context.CurrentBlock.SetGotoTerminator(loopHead);
        }

        context.AddBlock(loopTail);
        context.CurrentBlock = loopTail;
        context.ExitScope();
    }

    private static void EmitBreakStatement(BoundBreakStatement statement, EmissionContext context)
    {
        var (breakTarget, _, targetScope) = context.GetLoopTargets(statement.Label);
        context.EmitExitTo(targetScope);
        context.CurrentBlock.SetGotoTerminator(breakTarget);
    }

    private static void EmitContinueStatement(BoundContinueStatement statement, EmissionContext context)
    {
        var (_, continueTarget, targetScope) = context.GetLoopTargets(statement.Label);
        context.EmitExitTo(targetScope);
        context.CurrentBlock.SetGotoTerminator(continueTarget);
    }

    private Operand EmitExpression(
        BoundExpression expression,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (expression.ConstantValue is { } constantValue)
            {
                return new ConstantOperand(constantValue, expression.Type);
            }

            if (expression is BoundUnaryOperation { Operation: UnaryOperation.Identity, Operand: var operand })
            {
                expression = operand;
                continue;
            }

            return expression switch
            {
                BoundVariableAccess access => EmitAccess(access, lifetime, context, cancellationToken),
                BoundParameterAccess access => EmitAccess(access, context),
                BoundThisExpression => EmitThis(context),
                BoundAssignmentOperation assignment => EmitAssignment(assignment, lifetime, context, cancellationToken),
                BoundDereference dereference => EmitDereference(dereference, lifetime, context, cancellationToken),
                BoundIndex index => EmitIndex(index, lifetime, context, cancellationToken),
                BoundConversion { Conversion.IsUnwrapping: true } conversion => EmitNullUnwrap(
                    conversion,
                    lifetime,
                    context,
                    cancellationToken
                ),
                _ => EmitExpressionIntoNewTemporary(expression, lifetime, context, cancellationToken),
            };
        }
    }

    private Operand EmitExpressionAsReceiver(
        TypeSymbol receiverType,
        ReceiverQualifier receiverQualifier,
        BoundExpression expression,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        Debug.Assert(receiverQualifier != ReceiverQualifier.None);
        if (receiverQualifier == ReceiverQualifier.Value)
        {
            return EmitExpression(expression, lifetime, context, cancellationToken);
        }

        // We should have auto-dereferenced the receiver
        var place = EmitPlace(expression, lifetime, context, cancellationToken);
        var (_, dest) = context.CreateTemporary(receiverType, lifetime);
        context.CurrentBlock.AddAssignment(
            dest,
            new ReferenceRValue(place, receiverQualifier == ReceiverQualifier.MutableReference)
        );
        return new CopyOperand(dest);
    }

    private MoveOperand EmitExpressionIntoNewTemporary(
        BoundExpression expression,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        Place place;
        if (!expression.Type.IsVoid)
        {
            (_, place) = context.CreateTemporary(expression.Type, lifetime);
        }
        else
        {
            place = default;
        }

        EmitExpression(place, expression, lifetime, context, cancellationToken);
        return new MoveOperand(place);
    }

    private void EmitExpression(
        Place destination,
        BoundExpression expression,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (expression.ConstantValue is { } constantValue)
        {
            context.CurrentBlock.AddAssignment(
                destination,
                new UseRValue(new ConstantOperand(constantValue, expression.Type))
            );
            return;
        }

        switch (expression)
        {
            case BoundVariableAccess access:
                context.CurrentBlock.AddAssignment(
                    destination,
                    new UseRValue(EmitAccess(access, lifetime, context, cancellationToken))
                );
                break;
            case BoundParameterAccess access:
                context.CurrentBlock.AddAssignment(destination, new UseRValue(EmitAccess(access, context)));
                break;
            case BoundPropertyAccess access:
                EmitAccess(destination, access, lifetime, context, cancellationToken);
                break;
            case BoundThisExpression:
                context.CurrentBlock.AddAssignment(destination, new UseRValue(EmitThis(context)));
                break;
            case BoundUnaryOperation unary:
                EmitOperation(destination, unary, lifetime, context, cancellationToken);
                break;
            case BoundBinaryOperation binary:
                EmitOperation(destination, binary, lifetime, context, cancellationToken);
                break;
            case BoundConditional conditional:
                EmitConditional(destination, conditional, lifetime, context, cancellationToken);
                break;
            case BoundInvocation invocation:
                EmitCall(destination, invocation, lifetime, context, cancellationToken);
                break;
            case BoundConversion conversion:
                EmitConversion(destination, conversion, lifetime, context, cancellationToken);
                break;
            case BoundAddressOf addressOf:
                EmitAddressOf(destination, addressOf, lifetime, context, cancellationToken);
                break;
            case BoundDereference dereference:
                context.CurrentBlock.AddAssignment(
                    destination,
                    new UseRValue(EmitDereference(dereference, lifetime, context, cancellationToken))
                );
                break;
            case BoundIndex index:
                context.CurrentBlock.AddAssignment(
                    destination,
                    new UseRValue(EmitIndex(index, lifetime, context, cancellationToken))
                );
                break;
            case BoundCollectionExpression collection:
                EmitCollectionExpression(destination, collection, lifetime, context, cancellationToken);
                break;
            case BoundNewExpression newExpression:
                EmitNewExpression(destination, newExpression, lifetime, context, cancellationToken);
                break;
            case BoundDefaultExpression defaultExpression:
                EmitDefaultExpression(destination, defaultExpression, context);
                break;
            case BoundBadExpression or BoundSpeculativeExpression:
                throw new InvalidOperationException("Should only emit LLVM IR if the compilation is valid");
            case BoundLiteral or BoundTypeSize:
                throw new InvalidOperationException("The constant folding should have grabbed this already");
            case BoundAssignmentOperation:
                throw new InvalidOperationException("Assignments do not return values");
            default:
                throw new ArgumentOutOfRangeException(nameof(expression));
        }
    }

    private CopyOperand EmitAccess(
        BoundVariableAccess access,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        return new CopyOperand(EmitPlace(access, lifetime, context, cancellationToken));
    }

    private static CopyOperand EmitAccess(BoundParameterAccess access, EmissionContext context)
    {
        return new CopyOperand(EmitPlace(access, context));
    }

    private void EmitAccess(
        Place destination,
        BoundPropertyAccess access,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var intrinsicProperty = access.Symbol.IntrinsicProperty;
        switch (intrinsicProperty)
        {
            case IntrinsicProperty.None:
                EmitDefaultPropertyAccess(destination, access, lifetime, context, cancellationToken);
                break;
            case IntrinsicProperty.SliceLength:
            {
                var getter = access.SelectedGetter.RequireNonNull();
                var receiver = EmitExpressionAsReceiver(
                    getter.ReceiverType.RequireNonNull(),
                    getter.ReceiverQualifier,
                    access.Owner.RequireNonNull(),
                    lifetime,
                    context,
                    cancellationToken
                );
                context.CurrentBlock.AddAssignment(destination, new LengthRValue(receiver));
                break;
            }
            default:
                throw new InvalidOperationException($"Unsupported intrinsic property: {intrinsicProperty}");
        }
    }

    private void EmitDefaultPropertyAccess(
        Place destination,
        BoundPropertyAccess access,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        Debug.Assert(access.SelectedGetter is not null);
        if (access.SelectedGetter.Kind is FunctionKind.PropertyGetRef or FunctionKind.PropertyGetMut)
        {
            var place = EmitPlace(access, lifetime, context, cancellationToken);
            context.CurrentBlock.AddAssignment(destination, new UseRValue(new CopyOperand(place)));
        }
        else
        {
            var receiver = access.Owner is not null
                ? EmitExpressionAsReceiver(
                    access.SelectedGetter.ReceiverType.RequireNonNull(),
                    access.SelectedGetter.ReceiverQualifier,
                    access.Owner,
                    lifetime,
                    context,
                    cancellationToken
                )
                : null;
            CreateCallInstruction(destination, access.SelectedGetter, receiver, [], context);
        }
    }

    private static CopyOperand EmitThis(EmissionContext context)
    {
        return new CopyOperand(EmitThisPlace(context));
    }

    private void EmitOperation(
        Place destination,
        BoundUnaryOperation operation,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        switch (operation.Operation)
        {
            case UnaryOperation.Identity:
                EmitExpression(destination, operation.Operand, lifetime, context, cancellationToken);
                break;
            case UnaryOperation.Negation:
                EmitSimpleUnary(
                    destination,
                    UnaryOperator.Negation,
                    operation.Operand,
                    lifetime,
                    context,
                    cancellationToken
                );
                break;
            case UnaryOperation.LogicalNot:
                EmitSimpleUnary(
                    destination,
                    UnaryOperator.LogicalNot,
                    operation.Operand,
                    lifetime,
                    context,
                    cancellationToken
                );
                break;
            case UnaryOperation.BitwiseNot:
                EmitSimpleUnary(
                    destination,
                    UnaryOperator.BitwiseNot,
                    operation.Operand,
                    lifetime,
                    context,
                    cancellationToken
                );
                break;
            case UnaryOperation.PreIncrement:
                EmitUnaryIncrementDecrement(
                    destination,
                    operation.Operand,
                    UnaryResultKind.Prefix,
                    UnaryArithmeticKind.Increment,
                    lifetime,
                    context,
                    cancellationToken
                );
                break;
            case UnaryOperation.PreDecrement:
                EmitUnaryIncrementDecrement(
                    destination,
                    operation.Operand,
                    UnaryResultKind.Prefix,
                    UnaryArithmeticKind.Decrement,
                    lifetime,
                    context,
                    cancellationToken
                );
                break;
            case UnaryOperation.PostIncrement:
                EmitUnaryIncrementDecrement(
                    destination,
                    operation.Operand,
                    UnaryResultKind.Postfix,
                    UnaryArithmeticKind.Increment,
                    lifetime,
                    context,
                    cancellationToken
                );
                break;
            case UnaryOperation.PostDecrement:
                EmitUnaryIncrementDecrement(
                    destination,
                    operation.Operand,
                    UnaryResultKind.Postfix,
                    UnaryArithmeticKind.Decrement,
                    lifetime,
                    context,
                    cancellationToken
                );
                break;
            default:
                throw new InvalidOperationException("Unknown unary operation");
        }
    }

    private void EmitSimpleUnary(
        Place destination,
        UnaryOperator operation,
        BoundExpression inner,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        context.CurrentBlock.AddAssignment(
            destination,
            new UnaryRValue(operation, EmitExpression(inner, lifetime, context, cancellationToken))
        );
    }

    private void EmitUnaryIncrementDecrement(
        Place place,
        BoundExpression inner,
        UnaryResultKind resultKind,
        UnaryArithmeticKind arithmeticKind,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var expressionPlace = EmitPlace(inner, lifetime, context, cancellationToken);
        var binaryOperand = arithmeticKind switch
        {
            UnaryArithmeticKind.Increment => BinaryOperator.Addition,
            UnaryArithmeticKind.Decrement => BinaryOperator.Subtraction,
            _ => throw new ArgumentOutOfRangeException(nameof(arithmeticKind), arithmeticKind, null),
        };

        var copyOperand = new CopyOperand(expressionPlace);
        if (resultKind == UnaryResultKind.Postfix)
        {
            context.CurrentBlock.AddAssignment(place, new UseRValue(copyOperand));
        }

        Debug.Assert(inner.Type.SpecialType.IsNumeric);
        context.CurrentBlock.AddAssignment(
            expressionPlace,
            new BinaryRValue(binaryOperand, copyOperand, GetUnitConstant(inner.Type.SpecialType))
        );

        if (resultKind == UnaryResultKind.Prefix)
        {
            context.CurrentBlock.AddAssignment(place, new UseRValue(copyOperand));
        }
    }

    private void EmitOperation(
        Place destination,
        BoundBinaryOperation operation,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var left = EmitExpression(operation.Left, lifetime, context, cancellationToken);
        Debug.Assert(operation.Left.Type == operation.Right.Type);
        EmitBinaryOperation(
            destination,
            operation.Operation,
            operation.Left.Type,
            left,
            operation.Right,
            lifetime,
            context,
            cancellationToken
        );
    }

    private void EmitBinaryOperation(
        Place destination,
        BinaryOperation operation,
        TypeSymbol inputType,
        Operand left,
        BoundExpression right,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        switch (operation)
        {
            case BinaryOperation.LogicalAnd:
                EmitLogicalOperation(
                    destination,
                    LogicalOperation.And,
                    left,
                    right,
                    lifetime,
                    context,
                    cancellationToken
                );
                break;
            case BinaryOperation.LogicalOr:
                EmitLogicalOperation(
                    destination,
                    LogicalOperation.Or,
                    left,
                    right,
                    lifetime,
                    context,
                    cancellationToken
                );
                break;
            default:
                EmitSimpleBinaryOperation(
                    destination,
                    operation,
                    inputType,
                    left,
                    right,
                    lifetime,
                    context,
                    cancellationToken
                );
                break;
        }
    }

    private void EmitLogicalOperation(
        Place destination,
        LogicalOperation operation,
        Operand left,
        BoundExpression right,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var evalNext = context.AddBlock("eval.right");
        var evalSkip = context.AddDetachedBlock("eval.skip");
        var evalMerge = context.AddDetachedBlock("eval.merge");

        switch (operation)
        {
            case LogicalOperation.And:
                context.CurrentBlock.SetBranchTerminator(left, evalNext, evalSkip);
                break;
            case LogicalOperation.Or:
                context.CurrentBlock.SetBranchTerminator(left, evalSkip, evalNext);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation), operation, null);
        }

        context.CurrentBlock = evalNext;
        EmitExpression(destination, right, lifetime, context, cancellationToken);
        context.CurrentBlock.SetGotoTerminator(evalMerge);

        context.CurrentBlock = evalSkip;
        context.AddBlock(evalSkip);
        var skipResult = operation switch
        {
            LogicalOperation.And => _false,
            LogicalOperation.Or => _true,
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, null),
        };
        context.CurrentBlock.AddAssignment(destination, new UseRValue(skipResult));
        context.CurrentBlock.SetGotoTerminator(evalMerge);

        context.CurrentBlock = evalMerge;
        context.AddBlock(evalMerge);
    }

    private void EmitSimpleBinaryOperation(
        Place destination,
        BinaryOperation operation,
        TypeSymbol inputType,
        Operand left,
        BoundExpression right,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var rightValue = EmitExpression(right, lifetime, context, cancellationToken);
        EmitBinaryStatement(destination, operation, inputType, left, rightValue, context);
    }

    private static void EmitBinaryStatement(
        Place destination,
        BinaryOperation operation,
        TypeSymbol inputType,
        Operand left,
        Operand right,
        EmissionContext context
    )
    {
        if (operation is BinaryOperation.Equality or BinaryOperation.NotEquals && inputType is NullableTypeSymbol)
        {
            var shouldBeNull = operation == BinaryOperation.Equality;
            if (left is ConstantOperand { IsNull: true })
            {
                context.CurrentBlock.AddAssignment(
                    destination,
                    shouldBeNull ? new IsNullRValue(right) : new IsNotNullRValue(right)
                );
                return;
            }

            if (right is ConstantOperand { IsNull: true })
            {
                context.CurrentBlock.AddAssignment(
                    destination,
                    shouldBeNull ? new IsNullRValue(left) : new IsNotNullRValue(left)
                );
                return;
            }
        }

        context.CurrentBlock.AddAssignment(destination, new BinaryRValue(operation.ToBinaryOperator(), left, right));
    }

    private ConstantOperand EmitAssignment(
        BoundAssignmentOperation operation,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        if (operation.Left is BoundPropertyAccess { SelectedSetter: { } setter, Owner: var receiver })
        {
            var owner = receiver is not null
                ? EmitExpressionAsReceiver(
                    setter.ReceiverType.RequireNonNull(),
                    setter.ReceiverQualifier,
                    receiver,
                    lifetime,
                    context,
                    cancellationToken
                )
                : null;
            var operand = EmitExpression(operation.Right, lifetime, context, cancellationToken);
            CreateCallInstruction(null, setter, owner, [operand], context);

            // This is just a placeholder value as assignments do not return a value
            return _nullVoid;
        }

        var place = EmitPlace(operation.Left, lifetime, context, cancellationToken);
        if (operation.Operation == AssignmentOperation.Simple)
        {
            EmitExpression(place, operation.Right, lifetime, context, cancellationToken);
        }
        else
        {
            var binaryOperation = operation.Operation.ToBinaryOperation();
            EmitBinaryOperation(
                place,
                binaryOperation,
                operation.Left.Type,
                new CopyOperand(place),
                operation.Right,
                lifetime,
                context,
                cancellationToken
            );
        }

        // This is just a placeholder value as assignments do not return a value
        return _nullVoid;
    }

    private void EmitConditional(
        Place destination,
        BoundConditional operation,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var condition = EmitExpression(operation.Condition, lifetime, context, cancellationToken);

        if (
            operation.WhenTrue.ConstantValue is { } trueConstant
            && operation.WhenFalse.ConstantValue is { } falseConstant
        )
        {
            context.CurrentBlock.AddAssignment(
                destination,
                new SelectRValue(
                    condition,
                    new ConstantOperand(trueConstant, operation.WhenTrue.Type),
                    new ConstantOperand(falseConstant, operation.WhenFalse.Type)
                )
            );
            return;
        }

        var thenBlock = context.AddBlock("cond.then");
        var elseBlock = context.AddDetachedBlock("cond.else");
        var mergeBlock = context.AddDetachedBlock("cond.merge");

        context.CurrentBlock.SetBranchTerminator(condition, thenBlock, elseBlock);

        context.CurrentBlock = thenBlock;
        var value = EmitExpression(operation.WhenTrue, lifetime, context, cancellationToken);
        context.CurrentBlock.AddAssignment(destination, new UseRValue(value));
        context.CurrentBlock.SetGotoTerminator(mergeBlock);

        context.CurrentBlock = elseBlock;
        context.AddBlock(elseBlock);
        value = EmitExpression(operation.WhenFalse, lifetime, context, cancellationToken);
        context.CurrentBlock.AddAssignment(destination, new UseRValue(value));
        context.CurrentBlock.SetGotoTerminator(mergeBlock);

        context.CurrentBlock = mergeBlock;
        context.AddBlock(mergeBlock);
    }

    private void EmitCall(
        Place destination,
        BoundInvocation call,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var intrinsicFunction = call.Function.IntrinsicFunction;
        switch (intrinsicFunction)
        {
            case IntrinsicFunction.None:
            {
                EmitDefaultCall(destination, call, lifetime, context, cancellationToken);
                break;
            }
            case IntrinsicFunction.GetSliceData:
                var receiver = EmitExpression(call.Arguments[0], lifetime, context, cancellationToken);
                context.CurrentBlock.AddAssignment(destination, new DataRValue(receiver));
                break;
            default:
                throw new InvalidOperationException($"Unsupported intrinsic function: {intrinsicFunction}");
        }
    }

    private void EmitDefaultCall(
        Place destination,
        BoundInvocation call,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var returnPlace = !call.Function.ReturnsVoid ? destination : (Place?)null;
        var receiver = call.Receiver is not null
            ? EmitExpressionAsReceiver(
                call.Function.ReceiverType.RequireNonNull(),
                call.Function.ReceiverQualifier,
                call.Receiver,
                lifetime,
                context,
                cancellationToken
            )
            : null;
        var arguments = EmitExpressionList(call.Arguments, lifetime, context, cancellationToken);
        CreateCallInstruction(returnPlace, call.Function, receiver, arguments, context);

        if (call.Function.IsGeneric)
        {
            EnqueueGenericInstantiation(call.Function);
        }
    }

    private static void CreateCallInstruction(
        Place? destination,
        FunctionSymbol function,
        Operand? receiver,
        ImmutableArray<Operand> arguments,
        EmissionContext context
    )
    {
        // TODO: Right now we don't have exception handling, but when we do we need to add unwinding
        var block = context.AddBlock("after.call");
        context.CurrentBlock.SetCallTerminator(function, receiver, arguments, destination, block);
        context.CurrentBlock = block;
    }

    private ImmutableArray<Operand> EmitExpressionList(
        ImmutableArray<BoundExpression> arguments,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        return [.. arguments.Select(a => EmitExpression(a, lifetime, context, cancellationToken))];
    }

    private void EmitConversion(
        Place destination,
        BoundConversion conversion,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var operand = EmitExpression(conversion.Operand, lifetime, context, cancellationToken);
        context.CurrentBlock.AddAssignment(
            destination,
            new ConversionRValue(operand, conversion.Conversion, conversion.Type)
        );
    }

    private CopyOperand EmitNullUnwrap(
        BoundConversion conversion,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        Debug.Assert(conversion.Conversion.IsUnwrapping);
        var place = EmitPlace(conversion, lifetime, context, cancellationToken);
        return new CopyOperand(place);
    }

    private void EmitAddressOf(
        Place destination,
        BoundAddressOf addressOf,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var place = EmitPlace(addressOf.Operand, lifetime, context, cancellationToken);
        context.CurrentBlock.AddAssignment(destination, new ReferenceRValue(place, addressOf.IsMutable));
    }

    private CopyOperand EmitDereference(
        BoundDereference dereference,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        return new CopyOperand(EmitPlace(dereference, lifetime, context, cancellationToken));
    }

    private CopyOperand EmitIndex(
        BoundIndex index,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        return new CopyOperand(EmitPlace(index, lifetime, context, cancellationToken));
    }

    private void EmitCollectionExpression(
        Place destination,
        BoundCollectionExpression collectionExpression,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var elements = EmitExpressionList(collectionExpression.Expressions, lifetime, context, cancellationToken);
        context.CurrentBlock.AddAssignment(destination, new ArrayRValue(elements));
    }

    private void EmitNewExpression(
        Place destination,
        BoundNewExpression newExpression,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        if (
            newExpression.Arguments.IsEmpty
            && newExpression.Constructor.IsDefaultDefined
            && !newExpression.Initializers.IsEmpty
        )
        {
            // Special case where we do full aggregate initialization
            var lookup = newExpression.Initializers.ToDictionary(x => x.Field, x => x.Value);

            var type = (NamedTypeSymbol)newExpression.Type;
            foreach (var field in type.Fields.Where(v => v.IsInstance))
            {
                var fieldPlace = destination.AddProjection(new FieldProjection(field));

                if (lookup.TryGetValue(field, out var value))
                {
                    EmitExpression(fieldPlace, value, lifetime, context, cancellationToken);
                }
                else
                {
                    EmitVariableDefaultInline(fieldPlace, field, lifetime, context, cancellationToken);
                }
            }
        }
        else
        {
            var referenceType = _compilation.CreateReferenceTypeSymbol(newExpression.Type, true);
            var (_, address) = context.CreateTemporary(referenceType, lifetime);
            context.CurrentBlock.AddAssignment(address, new ReferenceRValue(destination, true));
            var arguments = EmitExpressionList(newExpression.Arguments, lifetime, context, cancellationToken);

            CreateCallInstruction(null, newExpression.Constructor, new MoveOperand(address), arguments, context);

            foreach (var (field, value) in newExpression.Initializers)
            {
                var fieldPlace = destination.AddProjection(new FieldProjection(field));
                EmitExpression(fieldPlace, value, lifetime, context, cancellationToken);
            }
        }
    }

    private void EmitVariableDefaultInline(
        Place destination,
        VariableSymbol variable,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var initializer = variable.GetBoundInitializer(cancellationToken);
        if (initializer.Initializer is not null)
        {
            EmitExpression(destination, initializer.Initializer, lifetime, context, cancellationToken);
        }
        else
        {
            EmitDefaultValueToPlace(destination, variable.Type, context);
        }
    }

    private void EmitDefaultValueToPlace(Place destination, TypeSymbol type, EmissionContext context)
    {
        Debug.Assert(type.IsDefaultConstructible);
        switch (type)
        {
            case NamedTypeSymbol namedType:
                EmitDefaultValueToPlace(destination, namedType, context);
                break;
            case ArrayTypeSymbol arrayType:
                EmitDefaultValueToPlace(destination, arrayType, context);
                break;
            case NullableTypeSymbol nullableType:
                EmitDefaultValueToPlace(destination, nullableType, context);
                break;
            case ReferenceTypeSymbol:
                throw new InvalidOperationException("Reference types cannot be default constructed");
        }
    }

    private void EmitDefaultValueToPlace(Place destination, NamedTypeSymbol type, EmissionContext context)
    {
        if (type.IsEnum || type.SpecialType.IsNumeric || type.SpecialType.IsCharacter)
        {
            var specialType = type.IsEnum ? type.EnumUnderlyingType.SpecialType : type.SpecialType;
            context.CurrentBlock.AddAssignment(
                destination,
                new UseRValue(
                    new ConstantOperand(ConstantValue.Zero(specialType, _compilation.Settings.PointerWidth), type)
                )
            );
            return;
        }

        var defaultCtor = type.GetMembers(CommonNames.Ctor).OfType<FunctionSymbol>().Single(f => f.Parameters.IsEmpty);

        var afterCall = context.AddBlock("after.call");
        context.CurrentBlock.SetCallTerminator(defaultCtor, new CopyOperand(destination), [], null, afterCall);
        context.CurrentBlock = afterCall;
    }

    private void EmitDefaultValueToPlace(Place destination, ArrayTypeSymbol type, EmissionContext context)
    {
        var size = type.Size is ulong s ? s : throw new InvalidOperationException("Array must have a definite size");

        var usizeType = _compilation.GetSpecialType(SpecialType.USize);
        var integerKind = SpecialType.USize.ToIntegerKind(_compilation.Settings.PointerWidth);
        for (var i = 0UL; i < size; i++)
        {
            var index = new ConstantOperand(IntegerConstant.Create(integerKind, 0), usizeType);
            var indexDestination = destination.AddProjection(new IndexProjection(index, type.ElementType));
            EmitDefaultValueToPlace(indexDestination, type.ElementType, context);
        }
    }

    private static void EmitDefaultValueToPlace(Place destination, NullableTypeSymbol type, EmissionContext context)
    {
        context.CurrentBlock.AddAssignment(destination, new UseRValue(new ConstantOperand(new NullConstant(), type)));
    }

    private void EmitDefaultExpression(Place destination, BoundDefaultExpression expression, EmissionContext context)
    {
        EmitDefaultValueToPlace(destination, expression.Type, context);
    }

    private Place EmitPlace(
        BoundExpression expression,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var builder = new PlaceBuilder();
        EmitPlace(ref builder, expression, lifetime, context, cancellationToken);
        return builder.Build();
    }

    private void EmitPlace(
        ref PlaceBuilder builder,
        BoundExpression expression,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        switch (expression)
        {
            case BoundVariableAccess access:
                EmitPlace(ref builder, access, lifetime, context, cancellationToken);
                break;
            case BoundParameterAccess access:
                EmitPlace(ref builder, access, context);
                break;
            case BoundPropertyAccess access:
                EmitPlace(ref builder, access, lifetime, context, cancellationToken);
                break;
            case BoundDereference dereference:
                EmitPlace(ref builder, dereference, lifetime, context, cancellationToken);
                break;
            case BoundIndex index:
                EmitPlace(ref builder, index, lifetime, context, cancellationToken);
                break;
            case BoundThisExpression:
                EmitThisPlace(ref builder, context);
                break;
            case BoundConversion { Conversion.IsUnwrapping: true } conversion:
                EmitNullUnwrapPlace(ref builder, conversion, lifetime, context, cancellationToken);
                break;
            default:
            {
                MaterializeTemporary(ref builder, expression, lifetime, context, cancellationToken);
                break;
            }
        }
    }

    private void MaterializeTemporary(
        ref PlaceBuilder builder,
        BoundExpression expression,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var (_, place) = context.CreateTemporary(expression.Type, lifetime);
        EmitExpression(place, expression, lifetime, context, cancellationToken);
        builder.Base = place;
    }

    private Place EmitPlace(
        BoundVariableAccess access,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var builder = new PlaceBuilder();
        EmitPlace(ref builder, access, lifetime, context, cancellationToken);
        return builder.Build();
    }

    private void EmitPlace(
        ref PlaceBuilder builder,
        BoundVariableAccess access,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        if (access.Owner is not null)
        {
            EmitPlace(ref builder, access.Owner, lifetime, context, cancellationToken);
            builder.AddProjection(new FieldProjection(access.Symbol));
        }
        else if (context.TryGetLocal(access.Symbol) is var (_, place))
        {
            builder.Base = place;
        }
        else
        {
            builder.Base = new GlobalPlace(access.Symbol);
        }
    }

    private static Place EmitPlace(BoundParameterAccess access, EmissionContext context)
    {
        return context.GetLocal(access.Symbol).Place;
    }

    private static void EmitPlace(ref PlaceBuilder builder, BoundParameterAccess access, EmissionContext context)
    {
        builder.Base = context.GetLocal(access.Symbol).Place;
    }

    private Place EmitPlace(
        BoundPropertyAccess access,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var getter = access.SelectedGetter;
        Debug.Assert(getter is not null);
        if (getter.Kind is FunctionKind.PropertyGetRef or FunctionKind.PropertyGetMut)
        {
            var (_, address) = context.CreateTemporary(getter.ReturnType, lifetime);
            var receiver = access.Owner is not null
                ? EmitExpressionAsReceiver(
                    getter.ReceiverType.RequireNonNull(),
                    getter.ReceiverQualifier,
                    access.Owner,
                    lifetime,
                    context,
                    cancellationToken
                )
                : null;
            CreateCallInstruction(address, getter, receiver, [], context);
            return new Place(address, [new DereferenceProjection(access.Symbol.Type)]);
        }
        else
        {
            var builder = new PlaceBuilder();
            MaterializeTemporary(ref builder, access, lifetime, context, cancellationToken);
            return builder.Build();
        }
    }

    private void EmitPlace(
        ref PlaceBuilder builder,
        BoundPropertyAccess access,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        var getter = access.SelectedGetter;
        Debug.Assert(getter is not null);
        if (getter.Kind is FunctionKind.PropertyGetRef or FunctionKind.PropertyGetMut)
        {
            var (_, address) = context.CreateTemporary(getter.ReturnType, lifetime);
            var receiver = access.Owner is not null
                ? EmitExpressionAsReceiver(
                    getter.ReceiverType.RequireNonNull(),
                    getter.ReceiverQualifier,
                    access.Owner,
                    lifetime,
                    context,
                    cancellationToken
                )
                : null;
            CreateCallInstruction(address, getter, receiver, [], context);
            builder.Base = address;
            builder.AddProjection(new DereferenceProjection(getter.ReturnType));
        }
        else
        {
            MaterializeTemporary(ref builder, access, lifetime, context, cancellationToken);
        }
    }

    private void EmitPlace(
        ref PlaceBuilder builder,
        BoundDereference dereference,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        EmitPlace(ref builder, dereference.Operand, lifetime, context, cancellationToken);
        builder.AddProjection(new DereferenceProjection(dereference.Type));
    }

    private void EmitPlace(
        ref PlaceBuilder builder,
        BoundIndex indexer,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        EmitPlace(ref builder, indexer.Operand, lifetime, context, cancellationToken);
        var index = EmitExpression(indexer.Index, lifetime, context, cancellationToken);
        builder.AddProjection(new IndexProjection(index, indexer.Type));
    }

    private static Place EmitThisPlace(EmissionContext context)
    {
        Debug.Assert(context.ReceiverPlace is not null);
        return context.ReceiverPlace;
    }

    private static void EmitThisPlace(ref PlaceBuilder builder, EmissionContext context)
    {
        Debug.Assert(context.ReceiverPlace is not null);
        builder.Base = context.ReceiverPlace;
    }

    private void EmitNullUnwrapPlace(
        ref PlaceBuilder builder,
        BoundConversion conversion,
        ExpressionLifetime lifetime,
        EmissionContext context,
        CancellationToken cancellationToken
    )
    {
        Debug.Assert(conversion.Conversion.IsUnwrapping);
        EmitPlace(ref builder, conversion.Operand, lifetime, context, cancellationToken);
        builder.AddProjection(new PayloadProjection(conversion.Type));
    }

    private ConstantOperand GetUnitConstant(SpecialType type)
    {
        return type switch
        {
            { IsInteger: true } => _integerOnes[type - SpecialType.I8],
            { IsFloatingPoint: true } => _floatOnes[type - SpecialType.F32],
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };
    }
}
