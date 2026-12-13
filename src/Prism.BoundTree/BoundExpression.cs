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

internal enum ReceiverForm
{
    RValue,
    ImmutableReference,
    MutableReference,
}

internal closed record BoundExpression : BoundNode, IUnevaluatedExpression
{
    private PublicationOnlyValue<ConstantValue?> _constantValue;

    protected BoundExpression(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol type)
        : base(semanticContext, syntax)
    {
        Type = type;
    }

    protected BoundExpression(BoundExpression expression)
        : base(expression)
    {
        // We intentionally don't copy the constant value, as we want it to get invalidated by the copy and recompute
        // after the with expression
        Type = expression.Type;
    }

    public TypeSymbol Type
    {
        get;
        init
        {
            field = value;
            if (value.IsOrContainsGenericParameters)
            {
                ContainsGenericParameters = true;
            }
        }
    }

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

    public virtual ReceiverForm ReceiverForm => ReceiverForm.RValue;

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

    public override bool IsTerminal => true;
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

    public TypeSymbol DefaultType
    {
        get;
        private init
        {
            field = value;
            if (value.IsOrContainsGenericParameters)
            {
                ContainsGenericParameters = true;
            }
        }
    }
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

    public override bool IsTerminal => true;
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

    public override bool IsTerminal => true;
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

    public override bool IsTerminal => true;
}

internal sealed record BoundThisExpression : BoundExpression
{
    public BoundThisExpression(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol type)
        : base(semanticContext, syntax, type) { }

    public override bool IsTerminal => true;
}

internal sealed record BoundTypeSize : BoundExpression
{
    public BoundTypeSize(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol targetType)
        : base(semanticContext, syntax, semanticContext.GetSpecialType(SpecialType.USize))
    {
        TargetType = targetType;
    }

    public TypeSymbol TargetType
    {
        get;
        init
        {
            field = value;
            if (value.IsOrContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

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

    public override bool IsTerminal => true;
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

    public override bool IsTerminal => Owner is null;

    public override ReceiverForm ReceiverForm =>
        Symbol.IsMutable ? ReceiverForm.MutableReference : ReceiverForm.ImmutableReference;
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

    public override bool IsTerminal => true;

    public override ReceiverForm ReceiverForm =>
        Symbol.IsMutable ? ReceiverForm.MutableReference : ReceiverForm.ImmutableReference;
}

internal sealed record BoundPropertyAccess : BoundExpression
{
    private readonly PropertySymbol _symbol;

    public BoundPropertyAccess(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        PropertySymbol symbol,
        TypeSymbol? accessThroughType,
        FunctionSymbol? selectedGetter,
        FunctionSymbol? selectedSetter
    )
        : base(semanticContext, syntax, symbol.Type)
    {
        _symbol = symbol;
        AccessThroughType = accessThroughType;
        SelectedGetter = selectedGetter;
        SelectedSetter = selectedSetter;
    }

    [MapperConstructor]
    public BoundPropertyAccess(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundExpression? owner,
        PropertySymbol symbol,
        TypeSymbol? accessThroughType,
        FunctionSymbol? selectedGetter,
        FunctionSymbol? selectedSetter
    )
        : base(semanticContext, syntax, symbol.Type)
    {
        Owner = owner;
        _symbol = symbol;
        AccessThroughType = accessThroughType;
        SelectedGetter = selectedGetter;
        SelectedSetter = selectedSetter;
    }

    public BoundExpression? Owner { get; init; }

    public PropertySymbol Symbol
    {
        get => _symbol;
        init
        {
            _symbol = value;
            Type = value.Type;
        }
    }

    public TypeSymbol? AccessThroughType { get; init; }

    public FunctionSymbol? SelectedGetter { get; init; }
    public FunctionSymbol? SelectedSetter { get; init; }

    public override bool IsAddressable =>
        SelectedGetter?.Kind is FunctionKind.PropertyGetRef or FunctionKind.PropertyGetMut;

    /// <inheritdoc/>
    public override bool IsAssignable =>
        SelectedSetter is not null || SelectedGetter?.Kind is FunctionKind.PropertyGetMut;

    public override ReceiverForm ReceiverForm
    {
        get
        {
            return SelectedGetter?.Kind switch
            {
                FunctionKind.PropertyGetRef => ReceiverForm.ImmutableReference,
                FunctionKind.PropertyGetMut => ReceiverForm.MutableReference,
                _ => ReceiverForm.RValue,
            };
        }
    }

    public override bool IsTerminal => Owner is null;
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

    public BoundExpression Operand
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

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

    public override bool IsTerminal => false;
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

    public BoundExpression Left
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }
    public BoundExpression Right
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }
    public BinaryOperation Operation { get; }

    protected override ConstantValue? ComputeConstantValue()
    {
        if (Left.ConstantValue is not { } leftConst || Right.ConstantValue is not { } rightConst)
            return null;

        return leftConst.TryBinary(Operation.ToConstantOperation(), in rightConst);
    }

    public override bool IsTerminal => false;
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

    public BoundExpression Left
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }
    public BoundExpression Right
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }
    public AssignmentOperation Operation { get; }

    public override bool IsTerminal => false;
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

    public BoundExpression Condition
    {
        get;
        private init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }
    public BoundExpression WhenTrue
    {
        get;
        private init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }
    public BoundExpression WhenFalse
    {
        get;
        private init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

    public override bool IsTerminal => false;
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

    public BoundExpression Condition
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }
    public BoundExpression WhenTrue
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }
    public BoundExpression WhenFalse
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

    public override bool IsTerminal => false;
}

internal sealed record BoundInvocation : BoundExpression
{
    private readonly FunctionSymbol _function;

    public BoundInvocation(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        FunctionSymbol function,
        TypeSymbol? accessThroughType,
        BoundExpression? receiver,
        ImmutableArray<BoundExpression> arguments
    )
        : base(semanticContext, syntax, function.ReturnType)
    {
        _function = function;
        Receiver = receiver;
        AccessThroughType = accessThroughType;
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

    public TypeSymbol? AccessThroughType { get; init; }

    public BoundExpression? Receiver
    {
        get;
        init
        {
            field = value;
            if (value?.ContainsGenericParameters is true)
                ContainsGenericParameters = true;
        }
    }

    public ImmutableArray<BoundExpression> Arguments
    {
        get;
        init
        {
            field = value;
            if (value.Any(e => e.ContainsGenericParameters))
                ContainsGenericParameters = true;
        }
    }

    public override bool IsTerminal => false;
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

    public BoundExpression Operand
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

    public Conversion Conversion { get; }

    protected override ConstantValue? ComputeConstantValue()
    {
        return Operand.ConstantValue?.TryConvert(Type, SemanticContext.PointerWidth);
    }

    public override bool IsTerminal => false;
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

    public BoundExpression Operand
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

    public bool IsMutable { get; }

    public override bool IsTerminal => false;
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

    public BoundExpression Operand
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

    public override bool IsAddressable => true;

    public override bool IsAssignable { get; }

    public override ReceiverForm ReceiverForm =>
        IsAssignable ? ReceiverForm.MutableReference : ReceiverForm.ImmutableReference;

    public override bool IsTerminal => false;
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

    public BoundExpression Operand
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }
    public BoundExpression Index
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

    public override bool IsTerminal => false;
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

    public ImmutableArray<BoundExpression> Expressions
    {
        get;
        init
        {
            field = value;
            if (value.Any(e => e.ContainsGenericParameters))
                ContainsGenericParameters = true;
        }
    }

    public override bool IsTerminal => false;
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

    public ImmutableArray<BoundExpression> Expressions
    {
        get;
        private init
        {
            field = value;
            if (value.Any(e => e.ContainsGenericParameters))
                ContainsGenericParameters = true;
        }
    }

    public override bool IsTerminal => false;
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

    public FunctionSymbol Constructor
    {
        get;
        init
        {
            field = value;
            if (value.IsConcrete)
                ContainsGenericParameters = true;
        }
    }

    public ImmutableArray<BoundExpression> Arguments
    {
        get;
        init
        {
            field = value;
            if (value.Any(e => e.ContainsGenericParameters))
                ContainsGenericParameters = true;
        }
    }

    public ImmutableArray<BoundFieldInitializer> Initializers
    {
        get;
        init
        {
            field = value;
            if (value.Any(e => e.Value.ContainsGenericParameters))
                ContainsGenericParameters = true;
        }
    }

    public override bool IsTerminal => Arguments.IsEmpty;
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

    public override bool IsTerminal => true;
}

internal sealed record BoundSpeculativeDefaultExpression : BoundSpeculativeExpression
{
    public BoundSpeculativeDefaultExpression(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol type)
        : base(semanticContext, syntax, type, UndeterminedObjectTypeSymbol.Instance.PublicSymbol) { }

    public override bool IsTerminal => true;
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
        ContainsGenericParameters = true;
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

    public override bool IsTerminal => true;
}
