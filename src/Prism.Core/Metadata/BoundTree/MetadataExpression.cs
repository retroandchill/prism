// @file MetadataExpression.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Metadata.Symbols;
using Prism.Semantic.Constants;

namespace Prism.Metadata.BoundTree;

public closed class MetadataExpression : MetadataNode
{
    private protected MetadataExpression(SyntaxLocation location, TypeDescriptor type)
        : base(location)
    {
        Type = type;
    }

    public TypeDescriptor Type { get; }
}

public sealed class MetadataConstantExpression : MetadataExpression
{
    internal MetadataConstantExpression(SyntaxLocation location, TypeDescriptor type, ConstantValue value)
        : base(location, type)
    {
        Value = value;
    }

    public ConstantValue Value { get; }
}

public sealed class MetadataThisExpression : MetadataExpression
{
    internal MetadataThisExpression(SyntaxLocation location, TypeDescriptor type)
        : base(location, type) { }
}

public sealed class MetadataVariableAccess : MetadataExpression
{
    internal MetadataVariableAccess(
        SyntaxLocation location,
        TypeDescriptor type,
        MetadataExpression? owner,
        VariableDescriptor symbol
    )
        : base(location, type)
    {
        Owner = owner;
        Symbol = symbol;
    }

    public MetadataExpression? Owner { get; }

    public VariableDescriptor Symbol { get; }
}

public sealed class MetadataParameterAccess : MetadataExpression
{
    internal MetadataParameterAccess(SyntaxLocation location, TypeDescriptor type, ParameterDefinition symbol)
        : base(location, type)
    {
        Symbol = symbol;
    }

    public ParameterDefinition Symbol { get; }
}

public sealed class MetadataPropertyAccess : MetadataExpression
{
    internal MetadataPropertyAccess(
        SyntaxLocation location,
        TypeDescriptor type,
        MetadataExpression? owner,
        PropertyDescriptor symbol,
        TypeDescriptor? accessThroughType,
        FunctionDescriptor? selectedGetter,
        FunctionDescriptor? selectedSetter
    )
        : base(location, type)
    {
        Symbol = symbol;
        Owner = owner;
        AccessThroughType = accessThroughType;
        SelectedGetter = selectedGetter;
        SelectedSetter = selectedSetter;
    }

    public MetadataExpression? Owner { get; }

    public PropertyDescriptor Symbol { get; }

    public TypeDescriptor? AccessThroughType { get; }

    public FunctionDescriptor? SelectedGetter { get; }
    public FunctionDescriptor? SelectedSetter { get; }
}

public sealed class MetadataUnaryOperation : MetadataExpression
{
    internal MetadataUnaryOperation(
        SyntaxLocation location,
        TypeDescriptor type,
        MetadataExpression operand,
        UnaryOperation operation
    )
        : base(location, type)
    {
        Operand = operand;
        Operation = operation;
    }

    public MetadataExpression Operand { get; }

    public UnaryOperation Operation { get; }
}

public sealed class MetadataBinaryOperation : MetadataExpression
{
    internal MetadataBinaryOperation(
        SyntaxLocation location,
        TypeDescriptor type,
        MetadataExpression left,
        MetadataExpression right,
        BinaryOperation operation
    )
        : base(location, type)
    {
        Left = left;
        Right = right;
        Operation = operation;
    }

    public MetadataExpression Left { get; }

    public MetadataExpression Right { get; }

    public BinaryOperation Operation { get; }
}

public sealed class MetadataAssignmentOperation : MetadataExpression
{
    internal MetadataAssignmentOperation(
        SyntaxLocation location,
        TypeDescriptor type,
        MetadataExpression left,
        MetadataExpression right,
        AssignmentOperation operation
    )
        : base(location, type)
    {
        Left = left;
        Right = right;
        Operation = operation;
    }

    public MetadataExpression Left { get; }

    public MetadataExpression Right { get; }

    public AssignmentOperation Operation { get; }
}

public sealed class MetadataConditional : MetadataExpression
{
    internal MetadataConditional(
        SyntaxLocation location,
        TypeDescriptor type,
        MetadataExpression condition,
        MetadataExpression whenTrue,
        MetadataExpression whenFalse
    )
        : base(location, type)
    {
        Condition = condition;
        WhenTrue = whenTrue;
        WhenFalse = whenFalse;
    }

    public MetadataExpression Condition { get; }

    public MetadataExpression WhenTrue { get; }

    public MetadataExpression WhenFalse { get; }
}

public sealed class MetadataInvocation : MetadataExpression
{
    internal MetadataInvocation(
        SyntaxLocation location,
        TypeDescriptor type,
        FunctionDescriptor function,
        MetadataExpression? receiver,
        TypeDescriptor? accessThroughType,
        ImmutableArray<MetadataExpression> arguments
    )
        : base(location, type)
    {
        Function = function;
        Receiver = receiver;
        AccessThroughType = accessThroughType;
        Arguments = arguments;
    }

    public FunctionDescriptor Function { get; }

    public MetadataExpression? Receiver { get; }

    public TypeDescriptor? AccessThroughType { get; }

    public ImmutableArray<MetadataExpression> Arguments { get; }
}

public sealed class MetadataConversion : MetadataExpression
{
    internal MetadataConversion(
        SyntaxLocation location,
        TypeDescriptor type,
        MetadataExpression operand,
        ConversionInfo conversion
    )
        : base(location, type)
    {
        Operand = operand;
        Conversion = conversion;
    }

    public MetadataExpression Operand { get; }

    public ConversionInfo Conversion { get; }
}

public sealed class MetadataAddressOf : MetadataExpression
{
    internal MetadataAddressOf(SyntaxLocation location, TypeDescriptor type, MetadataExpression operand, bool isMutable)
        : base(location, type)
    {
        Operand = operand;
        IsMutable = isMutable;
    }

    public MetadataExpression Operand { get; }

    public bool IsMutable { get; }
}

public sealed class MetadataDereference : MetadataExpression
{
    internal MetadataDereference(
        SyntaxLocation location,
        TypeDescriptor type,
        MetadataExpression operand,
        bool isAssignable
    )
        : base(location, type)
    {
        Operand = operand;
        IsAssignable = isAssignable;
    }

    public MetadataExpression Operand { get; }

    public bool IsAssignable { get; }
}

public sealed class MetadataIndex : MetadataExpression
{
    internal MetadataIndex(
        SyntaxLocation location,
        TypeDescriptor type,
        MetadataExpression operand,
        MetadataExpression index
    )
        : base(location, type)
    {
        Operand = operand;
        Index = index;
    }

    public MetadataExpression Operand { get; }

    public MetadataExpression Index { get; }
}

public sealed class MetadataCollectionExpression : MetadataExpression
{
    internal MetadataCollectionExpression(
        SyntaxLocation location,
        TypeDescriptor type,
        ImmutableArray<MetadataExpression> expressions
    )
        : base(location, type)
    {
        Expressions = expressions;
    }

    public ImmutableArray<MetadataExpression> Expressions { get; }
}

public sealed class MetadataNewExpression : MetadataExpression
{
    internal MetadataNewExpression(
        SyntaxLocation location,
        TypeDescriptor type,
        FunctionDescriptor constructor,
        ImmutableArray<MetadataExpression> arguments,
        ImmutableArray<MetadataExpression> initializers
    )
        : base(location, type)
    {
        Constructor = constructor;
        Arguments = arguments;
        Initializers = initializers;
    }

    public FunctionDescriptor Constructor { get; }

    public ImmutableArray<MetadataExpression> Arguments { get; }

    public ImmutableArray<MetadataExpression> Initializers { get; }
}

public sealed class MetadataDefaultExpression : MetadataExpression
{
    internal MetadataDefaultExpression(SyntaxLocation location, TypeDescriptor type)
        : base(location, type) { }
}

public sealed class MetadataSequence : MetadataExpression
{
    internal MetadataSequence(
        SyntaxLocation location,
        ImmutableArray<MetadataStatement> statements,
        MetadataExpression expression
    )
        : base(location, expression.Type)
    {
        Statements = statements;
        Expression = expression;
    }

    public ImmutableArray<MetadataStatement> Statements { get; }

    public MetadataExpression Expression { get; }
}

public sealed class MetadataSliceData : MetadataExpression
{
    internal MetadataSliceData(SyntaxLocation location, TypeDescriptor type, MetadataExpression operand)
        : base(location, type)
    {
        Operand = operand;
    }

    public MetadataExpression Operand { get; }
}

public sealed class MetadataSliceLength : MetadataExpression
{
    internal MetadataSliceLength(SyntaxLocation location, TypeDescriptor type, MetadataExpression operand)
        : base(location, type)
    {
        Operand = operand;
    }

    public MetadataExpression Operand { get; }
}
