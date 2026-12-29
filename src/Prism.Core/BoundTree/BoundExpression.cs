using System.Collections.Immutable;
using System.Text;
using Cysharp.Text;
using Prism.Configuration;
using Prism.Semantic;
using Prism.Semantic.Constants;
using Prism.Semantic.Conversions;
using Prism.Symbols;
using Prism.Symbols.Intermediate;
using Prism.Utils;
using Riok.Mapperly.Abstractions;
using CommonEnumMappers = Prism.Mappers.CommonEnumMappers;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism.BoundTree;

internal enum ReceiverForm
{
    RValue,
    ImmutableReference,
    MutableReference,
}

internal closed partial class BoundExpression : BoundNode, IUnevaluatedExpression
{
    private PublicationOnlyValue<ConstantValue?> _constantValue;

    protected BoundExpression(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol type)
        : base(semanticContext, syntax)
    {
        Type = type;
        if (type.IsOrContainsGenericParameters)
        {
            ContainsGenericParameters = true;
        }
    }

    public TypeSymbol Type { get; }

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

    public override string ToString()
    {
        var builder = new Utf16ValueStringBuilder();
        try
        {
            WriteDisplayString(ref builder);
            return builder.ToString();
        }
        finally
        {
            builder.Dispose();
        }
    }

    public void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        // TODO: Create the actual implementation for this.
        builder.Append("BoundExpression");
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

internal sealed partial class BoundBadExpression : BoundExpression
{
    public BoundBadExpression(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol type)
        : base(semanticContext, syntax, type)
    {
        HasErrors = true;
    }

    public override bool IsTerminal => true;
}

internal closed partial class BoundSpeculativeExpression : BoundExpression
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
        if (defaultType.IsOrContainsGenericParameters)
        {
            ContainsGenericParameters = true;
        }
    }

    public TypeSymbol DefaultType { get; }
}

internal sealed partial class BoundUnfixedIntegerLiteral(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    RawIntegerLiteralData data,
    TypeSymbol defaultType
) : BoundSpeculativeExpression(semanticContext, syntax, UnfixedIntegerTypeSymbol.Instance, defaultType)
{
    public RawIntegerLiteralData Data { get; } = data;

    public bool Negated { get; init; }

    public override bool IsTerminal => true;
}

internal sealed partial class BoundUnfixedFloatLiteral(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    RawFloatLiteralData data,
    TypeSymbol defaultType
) : BoundSpeculativeExpression(semanticContext, syntax, UnfixedFloatTypeSymbol.Instance, defaultType)
{
    public RawFloatLiteralData Data { get; } = data;

    public bool Negated { get; init; }

    public override bool IsTerminal => true;
}

[method: MapperConstructor]
internal sealed partial class BoundLiteral(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    TypeSymbol type,
    ConstantValue value
) : BoundExpression(semanticContext, syntax, type)
{
    public ConstantValue Value { get; } = value;

    protected override ConstantValue? ComputeConstantValue() => Value;

    public override bool IsTerminal => true;
}

internal sealed partial class BoundThisExpression(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    TypeSymbol type
) : BoundExpression(semanticContext, syntax, type)
{
    public override bool IsTerminal => true;
}

internal sealed partial class BoundTypeSize : BoundExpression
{
    public BoundTypeSize(ISemanticContext semanticContext, IBoundSource syntax, TypeSymbol targetType)
        : base(semanticContext, syntax, semanticContext.GetSpecialType(SpecialType.USize))
    {
        TargetType = targetType;
        if (targetType.IsOrContainsGenericParameters)
            ContainsGenericParameters = true;
    }

    public TypeSymbol TargetType { get; }

    protected override ConstantValue? ComputeConstantValue()
    {
        var layout = TargetType.TryGetLayout();
        if (layout is null)
            return null;

        return SemanticContext.PointerWidth switch
        {
            PointerWidth.X32 => new IntegerConstant((uint)layout.Size),
            PointerWidth.X64 => new IntegerConstant(layout.Size),
            _ => throw new InvalidOperationException("Invalid pointer width"),
        };
    }

    public override bool IsTerminal => true;
}

internal sealed partial class BoundVariableAccess : BoundExpression
{
    public BoundVariableAccess(ISemanticContext semanticContext, IBoundSource syntax, VariableSymbol symbol)
        : base(semanticContext, syntax, symbol.Type)
    {
        Symbol = symbol;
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
        Symbol = symbol;
        if (owner?.ContainsGenericParameters is true)
            ContainsGenericParameters = true;
    }

    public BoundExpression? Owner { get; init; }

    public VariableSymbol Symbol { get; }

    public override bool IsAddressable => true;

    /// <inheritdoc/>
    public override bool IsAssignable => true;

    protected override ConstantValue? ComputeConstantValue() => Symbol.ConstantValue;

    public override bool IsTerminal => Owner is null;

    public override ReceiverForm ReceiverForm =>
        Symbol.IsMutable ? ReceiverForm.MutableReference : ReceiverForm.ImmutableReference;
}

internal sealed partial class BoundParameterAccess(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    ParameterSymbol symbol
) : BoundExpression(semanticContext, syntax, symbol.Type)
{
    public ParameterSymbol Symbol { get; } = symbol;

    public override bool IsAddressable => true;

    public override bool IsAssignable => true;

    public override bool IsTerminal => true;

    public override ReceiverForm ReceiverForm =>
        Symbol.IsMutable ? ReceiverForm.MutableReference : ReceiverForm.ImmutableReference;
}

internal sealed partial class BoundPropertyAccess : BoundExpression
{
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
        Symbol = symbol;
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
        Symbol = symbol;
        AccessThroughType = accessThroughType;
        SelectedGetter = selectedGetter;
        SelectedSetter = selectedSetter;

        if (owner?.ContainsGenericParameters is true || accessThroughType?.IsOrContainsGenericParameters is true)
            ContainsGenericParameters = true;
    }

    public BoundExpression? Owner { get; init; }

    public PropertySymbol Symbol { get; }

    public TypeSymbol? AccessThroughType { get; }

    public FunctionSymbol? SelectedGetter { get; }
    public FunctionSymbol? SelectedSetter { get; }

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

internal sealed partial class BoundUnaryOperation : BoundExpression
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

        if (operand.ContainsGenericParameters)
            ContainsGenericParameters = true;
    }

    public BoundExpression Operand { get; }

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

internal sealed partial class BoundBinaryOperation : BoundExpression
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

        if (left.ContainsGenericParameters || right.ContainsGenericParameters)
            ContainsGenericParameters = true;
    }

    public BoundExpression Left { get; }
    public BoundExpression Right { get; }
    public BinaryOperation Operation { get; }

    protected override ConstantValue? ComputeConstantValue()
    {
        if (Left.ConstantValue is not { } leftConst || Right.ConstantValue is not { } rightConst)
            return null;

        return leftConst.TryBinary(CommonEnumMappers.ToConstantOperation(Operation), in rightConst);
    }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundAssignmentOperation : BoundExpression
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
        if (left.ContainsGenericParameters || right.ContainsGenericParameters)
            ContainsGenericParameters = true;
    }

    public BoundExpression Left { get; }
    public BoundExpression Right { get; }
    public AssignmentOperation Operation { get; }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundSpeculativeConditional : BoundSpeculativeExpression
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
        if (
            condition.ContainsGenericParameters
            || whenTrue.ContainsGenericParameters
            || whenFalse.ContainsGenericParameters
        )
            ContainsGenericParameters = true;
    }

    public BoundExpression Condition { get; }
    public BoundExpression WhenTrue { get; }
    public BoundExpression WhenFalse { get; }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundConditional : BoundExpression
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

        if (
            condition.ContainsGenericParameters
            || whenTrue.ContainsGenericParameters
            || whenFalse.ContainsGenericParameters
        )
            ContainsGenericParameters = true;
    }

    public BoundExpression Condition { get; }
    public BoundExpression WhenTrue { get; }
    public BoundExpression WhenFalse { get; }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundInvocation : BoundExpression
{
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
        Function = function;
        Receiver = receiver;
        AccessThroughType = accessThroughType;
        Arguments = arguments;

        if (
            accessThroughType?.IsOrContainsGenericParameters is true
            || Receiver?.ContainsGenericParameters is true
            || Arguments.Any(a => a.ContainsGenericParameters)
        )
            ContainsGenericParameters = true;
    }

    public FunctionSymbol Function { get; }

    public TypeSymbol? AccessThroughType { get; init; }

    public BoundExpression? Receiver { get; }

    public ImmutableArray<BoundExpression> Arguments { get; }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundConversion : BoundExpression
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

        if (operand.ContainsGenericParameters)
            ContainsGenericParameters = true;
    }

    public BoundExpression Operand { get; }

    public Conversion Conversion { get; }

    protected override ConstantValue? ComputeConstantValue()
    {
        return Operand.ConstantValue?.TryConvert(Type, SemanticContext.PointerWidth);
    }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundAddressOf : BoundExpression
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

        if (operand.ContainsGenericParameters)
            ContainsGenericParameters = true;
    }

    public BoundExpression Operand { get; }

    public bool IsMutable { get; }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundDereference : BoundExpression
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

        if (operand.ContainsGenericParameters)
            ContainsGenericParameters = true;
    }

    public BoundExpression Operand { get; }

    public override bool IsAddressable => true;

    public override bool IsAssignable { get; }

    public override ReceiverForm ReceiverForm =>
        IsAssignable ? ReceiverForm.MutableReference : ReceiverForm.ImmutableReference;

    public override bool IsTerminal => false;
}

internal sealed partial class BoundIndex : BoundExpression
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

        if (operand.ContainsGenericParameters || index.ContainsGenericParameters)
            ContainsGenericParameters = true;
    }

    public BoundExpression Operand { get; }
    public BoundExpression Index { get; }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundCollectionExpression : BoundExpression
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

        if (expressions.Any(e => e.ContainsGenericParameters))
            ContainsGenericParameters = true;
    }

    public ImmutableArray<BoundExpression> Expressions { get; }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundSpeculativeCollectionExpression : BoundSpeculativeExpression
{
    public BoundSpeculativeCollectionExpression(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        ImmutableArray<BoundExpression> expressions,
        TypeSymbol defaultType
    )
        : base(semanticContext, syntax, UndeterminedCollectionTypeSymbol.Instance, defaultType)
    {
        Expressions = expressions;

        if (expressions.Any(e => e.ContainsGenericParameters))
            ContainsGenericParameters = true;
    }

    public ImmutableArray<BoundExpression> Expressions { get; }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundNewExpression : BoundExpression
{
    public BoundNewExpression(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        TypeSymbol type,
        FunctionSymbol constructor,
        ImmutableArray<BoundExpression> arguments,
        ImmutableArray<BoundExpression> initializers = default
    )
        : base(semanticContext, syntax, type)
    {
        Constructor = constructor;
        Arguments = arguments;
        Initializers = initializers.NullToEmpty();

        if (
            !constructor.IsConcrete
            || arguments.Any(e => e.ContainsGenericParameters)
            || Initializers.Any(e => e.ContainsGenericParameters)
        )
            ContainsGenericParameters = true;
    }

    public FunctionSymbol Constructor { get; }

    public ImmutableArray<BoundExpression> Arguments { get; }

    public ImmutableArray<BoundExpression> Initializers { get; }

    public override bool IsTerminal => Arguments.IsEmpty;
}

internal sealed partial class BoundDefaultExpression(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    TypeSymbol type
) : BoundExpression(semanticContext, syntax, type)
{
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
            return Semantic.Constants.ConstantValue.Zero(specialType, SemanticContext.PointerWidth);
        }
    }

    public override bool IsTerminal => true;
}

internal sealed partial class BoundSpeculativeDefaultExpression(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    TypeSymbol type
) : BoundSpeculativeExpression(semanticContext, syntax, type, UndeterminedObjectTypeSymbol.Instance)
{
    public override bool IsTerminal => true;
}

internal sealed partial class BoundGenericConstant : BoundExpression
{
    public BoundGenericConstant(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        ConstantParameterSymbol parameter
    )
        : base(semanticContext, syntax, parameter.Type)
    {
        Parameter = parameter;
        ContainsGenericParameters = true;
    }

    public ConstantParameterSymbol Parameter { get; }

    protected override ConstantExpression ToConstantExpressionCore()
    {
        return Parameter;
    }

    public override bool IsTerminal => true;
}

internal sealed partial class BoundSequence : BoundExpression
{
    public BoundSequence(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        ImmutableArray<BoundStatement> statements,
        BoundExpression expression
    )
        : base(semanticContext, syntax, expression.Type)
    {
        Statements = statements;
        Expression = expression;

        foreach (var statement in statements)
        {
            ContainsGenericParameters |= statement.ContainsGenericParameters;
        }

        ContainsGenericParameters |= expression.ContainsGenericParameters;
    }

    public ImmutableArray<BoundStatement> Statements { get; }

    public BoundExpression Expression { get; }
    public override bool IsTerminal => false;
}

internal sealed partial class BoundSliceData(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    TypeSymbol type,
    BoundExpression operand
) : BoundExpression(semanticContext, syntax, type)
{
    public BoundExpression Operand { get; } = operand;

    public override bool IsTerminal => false;
}

internal sealed partial class BoundSliceLength(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    TypeSymbol type,
    BoundExpression operand
) : BoundExpression(semanticContext, syntax, type)
{
    public BoundExpression Operand { get; } = operand;

    public override bool IsTerminal => false;

    protected override ConstantValue? ComputeConstantValue()
    {
        if (Operand.ConstantValue is not string str)
        {
            return null;
        }

        var charCount = Encoding.UTF8.GetByteCount(str);
        return IntegerConstant.Create(
            SpecialType.USize.ToIntegerKind(SemanticContext.PointerWidth),
            unchecked((UInt128)charCount)
        );
    }
}
