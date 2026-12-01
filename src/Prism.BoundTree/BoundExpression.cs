using System.Collections.Immutable;
using Cysharp.Text;
using Prism.BoundTree.Symbols.Intermediate;
using Prism.Configuration;
using Prism.Constants;
using Prism.Semantic;
using Prism.Semantic.Conversions;
using Prism.Semantic.Mappers;
using Prism.Semantic.Symbols;
using Prism.Utils;
using Riok.Mapperly.Abstractions;

namespace Prism.BoundTree;

internal closed record BoundExpression : BoundNode, IUnevaluatedExpression
{
    private PublicationOnlyValue<ConstantValue?> _constantValue;

    protected BoundExpression(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol type)
        : base(semanticContext, syntax)
    {
        Type = type;
    }

    public TypeSymbol Type { get; init; }

    ConstantExpression IUnevaluatedExpression.Substitute(AbstractSubstitutionMap map, ISpecializationContext context)
    {
        if (ConstantValue is { } value)
            return value;

        var substituted = BoundSubstitutionRewriter.Rewrite(this, map, context);
        if (ReferenceEquals(this, substituted))
            return this;

        return substituted.ToConstantExpression();
    }

    public ConstantExpression ToConstantExpression()
    {
        if (ConstantValue is { } substitutedValue)
            return substitutedValue;

        return ToConstantExpressionCore();
    }

    protected virtual ConstantExpression ToConstantExpressionCore()
    {
        return this;
    }

    public bool Equals(IUnevaluatedExpression? other, SymbolCompareKind kind)
    {
        return Equals(other);
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        return GetHashCode();
    }

    public void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        // TODO: Implement me
    }

    public virtual bool IsAddressable => false;

    /// <summary>
    /// Indicates if the expression represents a value that can be assigned to.
    /// </summary>
    public virtual bool IsAssignable => false;

    public ConstantValue? ConstantValue
    {
        get { return _constantValue.GetOrInitialize(this, static @this => @this.ComputeConstantValue()); }
    }

    protected virtual ConstantValue? ComputeConstantValue() => null;
}

internal sealed record BoundBadExpression : BoundExpression
{
    public BoundBadExpression(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol type)
        : base(semanticContext, syntax, type)
    {
        HasErrors = true;
    }
}

internal closed record BoundSpeculativeExpression : BoundExpression
{
    protected BoundSpeculativeExpression(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        TypeSymbol type,
        TypeSymbol defaultType
    )
        : base(semanticContext, syntax, type)
    {
        DefaultType = defaultType;
    }

    public TypeSymbol DefaultType { get; }
}

internal sealed record BoundUnfixedIntegerLiteral : BoundSpeculativeExpression
{
    public BoundUnfixedIntegerLiteral(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        RawIntegerLiteralData data,
        TypeSymbol defaultType
    )
        : base(semanticContext, syntax, UnfixedIntegerTypeSymbol.Instance.PublicSymbol, defaultType)
    {
        Data = data;
    }

    public RawIntegerLiteralData Data { get; }

    public bool Negated { get; init; }
}

internal sealed record BoundUnfixedFloatLiteral : BoundSpeculativeExpression
{
    public BoundUnfixedFloatLiteral(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        RawFloatLiteralData data,
        TypeSymbol defaultType
    )
        : base(semanticContext, syntax, UnfixedFloatTypeSymbol.Instance.PublicSymbol, defaultType)
    {
        Data = data;
    }

    public RawFloatLiteralData Data { get; }

    public bool Negated { get; init; }
}

internal sealed record BoundLiteral : BoundExpression
{
    [MapperConstructor]
    public BoundLiteral(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol type, ConstantValue value)
        : base(semanticContext, syntax, type)
    {
        Value = value;
    }

    public ConstantValue Value { get; }

    protected override ConstantValue? ComputeConstantValue() => Value;
}

internal sealed record BoundThisExpression : BoundExpression
{
    public BoundThisExpression(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol type)
        : base(semanticContext, syntax, type) { }
}

internal sealed record BoundTypeSize : BoundExpression
{
    public BoundTypeSize(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol targetType)
        : base(semanticContext, syntax, semanticContext.GetSpecialType(SpecialType.USize))
    {
        TargetType = targetType;
    }

    public TypeSymbol TargetType { get; init; }

    protected override ConstantValue? ComputeConstantValue()
    {
        if (TargetType.IsDynamicallySized)
            return null;

        var layout = TargetType.GetLayout();
        return SemanticContext.PointerWidth switch
        {
            PointerWidth.X32 => new IntegerConstant((uint)layout.Size),
            PointerWidth.X64 => new IntegerConstant(layout.Size),
            _ => throw new InvalidOperationException("Invalid pointer width"),
        };
    }
}

internal sealed record BoundVariableAccess : BoundExpression
{
    private readonly VariableSymbol _symbol;

    public BoundVariableAccess(ISemanticContext semanticContext, IBoundSource syntax, VariableSymbol symbol)
        : base(semanticContext, syntax, symbol.Type)
    {
        _symbol = symbol;
    }

    [MapperConstructor]
    public BoundVariableAccess(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundExpression? owner,
        VariableSymbol symbol
    )
        : base(semanticContext, syntax, symbol.Type)
    {
        Owner = owner;
        _symbol = symbol;
    }

    public BoundExpression? Owner { get; init; }

    public VariableSymbol Symbol
    {
        get => _symbol;
        init
        {
            _symbol = value;
            Type = value.Type;
        }
    }

    public override bool IsAddressable => true;

    /// <inheritdoc/>
    public override bool IsAssignable => true;

    protected override ConstantValue? ComputeConstantValue() => Symbol.ConstantValue;
}

internal sealed record BoundParameterAccess : BoundExpression
{
    private readonly ParameterSymbol _symbol;

    public BoundParameterAccess(ISemanticContext semanticContext, IBoundSource syntax, ParameterSymbol symbol)
        : base(semanticContext, syntax, symbol.Type)
    {
        _symbol = symbol;
    }

    public ParameterSymbol Symbol
    {
        get => _symbol;
        init
        {
            _symbol = value;
            Type = value.Type;
        }
    }

    public override bool IsAddressable => true;

    public override bool IsAssignable => true;
}

internal sealed record BoundUnaryOperation : BoundExpression
{
    public BoundUnaryOperation(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        TypeSymbol type,
        BoundExpression operand,
        UnaryOperation operation
    )
        : base(semanticContext, syntax, type)
    {
        Operand = operand;
        Operation = operation;
    }

    public BoundExpression Operand { get; init; }

    public UnaryOperation Operation { get; }

    protected override ConstantValue? ComputeConstantValue()
    {
        return Operation switch
        {
            UnaryOperation.Identity => Operand.ConstantValue,
            UnaryOperation.Negation => Operand.ConstantValue?.TryNegate(),
            UnaryOperation.LogicalNot => Operand.ConstantValue?.TryLogicalNot(),
            UnaryOperation.BitwiseNot => Operand.ConstantValue?.TryBitwiseNot(),
            _ => null,
        };
    }
}

internal sealed record BoundBinaryOperation : BoundExpression
{
    public BoundBinaryOperation(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        TypeSymbol type,
        BoundExpression left,
        BoundExpression right,
        BinaryOperation operation
    )
        : base(semanticContext, syntax, type)
    {
        Left = left;
        Right = right;
        Operation = operation;
    }

    public BoundExpression Left { get; init; }
    public BoundExpression Right { get; init; }
    public BinaryOperation Operation { get; }

    protected override ConstantValue? ComputeConstantValue()
    {
        if (Left.ConstantValue is not { } leftConst || Right.ConstantValue is not { } rightConst)
            return null;

        return leftConst.TryBinary(Operation.ToConstantOperation(), in rightConst);
    }
}

internal sealed record BoundAssignmentOperation : BoundExpression
{
    public BoundAssignmentOperation(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundExpression left,
        BoundExpression right,
        AssignmentOperation operation
    )
        : base(semanticContext, syntax, semanticContext.GetSpecialType(SpecialType.Void))
    {
        Left = left;
        Right = right;
        Operation = operation;
    }

    public BoundExpression Left { get; init; }
    public BoundExpression Right { get; init; }
    public AssignmentOperation Operation { get; }
}

internal sealed record BoundSpeculativeConditional : BoundSpeculativeExpression
{
    public BoundSpeculativeConditional(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        TypeSymbol type,
        BoundExpression condition,
        BoundExpression whenTrue,
        BoundExpression whenFalse
    )
        : base(
            semanticContext,
            syntax,
            type,
            whenTrue is BoundSpeculativeExpression speculative ? speculative.DefaultType : whenTrue.Type
        )
    {
        Condition = condition;
        WhenTrue = whenTrue;
        WhenFalse = whenFalse;
    }

    public BoundExpression Condition { get; }
    public BoundExpression WhenTrue { get; }
    public BoundExpression WhenFalse { get; }
}

internal sealed record BoundConditional : BoundExpression
{
    public BoundConditional(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        TypeSymbol type,
        BoundExpression condition,
        BoundExpression whenTrue,
        BoundExpression whenFalse
    )
        : base(semanticContext, syntax, type)
    {
        Condition = condition;
        WhenTrue = whenTrue;
        WhenFalse = whenFalse;
    }

    public BoundExpression Condition { get; init; }
    public BoundExpression WhenTrue { get; init; }
    public BoundExpression WhenFalse { get; init; }
}

internal sealed record BoundInvocation : BoundExpression
{
    private readonly FunctionSymbol _function;

    public BoundInvocation(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        FunctionSymbol function,
        BoundExpression? receiver,
        ImmutableArray<BoundExpression> arguments
    )
        : base(semanticContext, syntax, function.ReturnType)
    {
        _function = function;
        Receiver = receiver;
        Arguments = arguments;
    }

    public FunctionSymbol Function
    {
        get => _function;
        init
        {
            _function = value;
            Type = value.ReturnType;
        }
    }

    public BoundExpression? Receiver { get; init; }

    public ImmutableArray<BoundExpression> Arguments { get; init; }
}

internal sealed record BoundConversion : BoundExpression
{
    public BoundConversion(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        TypeSymbol type,
        BoundExpression operand,
        Conversion conversion
    )
        : base(semanticContext, syntax, type)
    {
        Operand = operand;
        Conversion = conversion;
    }

    public BoundExpression Operand { get; init; }

    public Conversion Conversion { get; }

    protected override ConstantValue? ComputeConstantValue()
    {
        return Operand.ConstantValue?.TryConvert(Type, SemanticContext.PointerWidth);
    }
}

internal sealed record BoundAddressOf : BoundExpression
{
    public BoundAddressOf(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundExpression operand,
        TypeSymbol type,
        bool isMutable
    )
        : base(semanticContext, syntax, type)
    {
        Operand = operand;
        IsMutable = isMutable;
    }

    public BoundExpression Operand { get; }

    public bool IsMutable { get; }
}

internal sealed record BoundDereference : BoundExpression
{
    public BoundDereference(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundExpression operand,
        TypeSymbol type,
        bool isAssignable
    )
        : base(semanticContext, syntax, type)
    {
        Operand = operand;
        IsAssignable = isAssignable;
    }

    public BoundExpression Operand { get; }

    public override bool IsAddressable => true;

    public override bool IsAssignable { get; }
}

internal sealed record BoundIndex : BoundExpression
{
    public BoundIndex(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundExpression operand,
        BoundExpression index,
        TypeSymbol type
    )
        : base(semanticContext, syntax, type)
    {
        Operand = operand;
        Index = index;
    }

    public BoundExpression Operand { get; }
    public BoundExpression Index { get; }
}

internal sealed record BoundCollectionExpression : BoundExpression
{
    public BoundCollectionExpression(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        TypeSymbol type,
        ImmutableArray<BoundExpression> expressions
    )
        : base(semanticContext, syntax, type)
    {
        Expressions = expressions;
    }

    public ImmutableArray<BoundExpression> Expressions { get; }
}

internal sealed record BoundSpeculativeCollectionExpression : BoundSpeculativeExpression
{
    public BoundSpeculativeCollectionExpression(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        ImmutableArray<BoundExpression> expressions,
        TypeSymbol defaultType
    )
        : base(semanticContext, syntax, UndeterminedCollectionTypeSymbol.Instance.PublicSymbol, defaultType)
    {
        Expressions = expressions;
    }

    public ImmutableArray<BoundExpression> Expressions { get; }
}

internal readonly record struct BoundFieldInitializer(VariableSymbol Field, BoundExpression Value);

internal sealed record BoundNewExpression : BoundExpression
{
    public BoundNewExpression(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        TypeSymbol type,
        FunctionSymbol constructor,
        ImmutableArray<BoundExpression> arguments,
        ImmutableArray<BoundFieldInitializer> initializers = default
    )
        : base(semanticContext, syntax, type)
    {
        Constructor = constructor;
        Arguments = arguments;
        Initializers = initializers.NullToEmpty();
    }

    public FunctionSymbol Constructor { get; }
    public ImmutableArray<BoundExpression> Arguments { get; }
    public ImmutableArray<BoundFieldInitializer> Initializers { get; }
}

internal sealed record BoundDefaultExpression : BoundExpression
{
    public BoundDefaultExpression(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol type)
        : base(semanticContext, syntax, type) { }

    protected override ConstantValue? ComputeConstantValue()
    {
        return Type switch
        {
            NullableTypeSymbol => new NullConstant(),
            NamedTypeSymbol { IsEnum: false, SpecialType: { IsNumeric: false, IsCharacter: false } } => null,
            NamedTypeSymbol type => CreateEnumOrNumericConstant(type),
            _ => (ConstantValue?)null,
        };

        ConstantValue CreateEnumOrNumericConstant(NamedTypeSymbol type)
        {
            var specialType = type.IsEnum ? type.EnumUnderlyingType.SpecialType : type.SpecialType;
            return Constants.ConstantValue.Zero(specialType, SemanticContext.PointerWidth);
        }
    }
}

internal sealed record BoundSpeculativeDefaultExpression : BoundSpeculativeExpression
{
    public BoundSpeculativeDefaultExpression(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol type)
        : base(semanticContext, syntax, type, UndeterminedObjectTypeSymbol.Instance.PublicSymbol) { }
}

internal sealed record BoundGenericConstant : BoundExpression
{
    private readonly ConstantParameterSymbol _parameter;

    public BoundGenericConstant(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        ConstantParameterSymbol parameter
    )
        : base(semanticContext, syntax, parameter.Type)
    {
        _parameter = parameter;
    }

    public ConstantParameterSymbol Parameter
    {
        get => _parameter;
        init
        {
            _parameter = value;
            Type = value.Type;
        }
    }

    protected override ConstantExpression ToConstantExpressionCore()
    {
        return _parameter;
    }
}
