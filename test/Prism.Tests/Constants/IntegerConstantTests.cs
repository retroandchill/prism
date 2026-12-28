// @file ConstantTests.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Semantic.Constants;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;
using IntegerKind = Prism.Semantic.Constants.IntegerKind;

namespace Prism.Tests.Constants;

public class IntegerConstantTests
{
    public sealed record IntegerKindCase(IntegerKind Kind, IntegerWidth Width, IntegerSign Sign);

    private static readonly IntegerKindCase[] IntegerKinds =
    [
        new(IntegerKind.I8, IntegerWidth.W8, IntegerSign.Signed),
        new(IntegerKind.I16, IntegerWidth.W16, IntegerSign.Signed),
        new(IntegerKind.I32, IntegerWidth.W32, IntegerSign.Signed),
        new(IntegerKind.I64, IntegerWidth.W64, IntegerSign.Signed),
        new(IntegerKind.I128, IntegerWidth.W128, IntegerSign.Signed),
        new(IntegerKind.U8, IntegerWidth.W8, IntegerSign.Unsigned),
        new(IntegerKind.U16, IntegerWidth.W16, IntegerSign.Unsigned),
        new(IntegerKind.U32, IntegerWidth.W32, IntegerSign.Unsigned),
        new(IntegerKind.U64, IntegerWidth.W64, IntegerSign.Unsigned),
        new(IntegerKind.U128, IntegerWidth.W128, IntegerSign.Unsigned),
    ];

    private static IEnumerable<TestCaseData<IntegerKindCase>> GetIntegerKinds()
    {
        return IntegerKinds.Select(kind => new TestCaseData<IntegerKindCase>(kind));
    }

    private static IEnumerable<TestCaseData<IntegerKindCase, IntegerKindCase>> GetIntegerKindConversions()
    {
        return IntegerKinds.SelectMany(
            _ => IntegerKinds,
            (source, target) => new TestCaseData<IntegerKindCase, IntegerKindCase>(source, target)
        );
    }

    [Test]
    public void SignExtensionWorksCorrectly()
    {
        IntegerConstant value = (sbyte)-15;

        var asShort = value.ConvertTo(IntegerKind.I16);
        if (asShort is not short sh)
        {
            Assert.Fail("Conversion failed");
            return;
        }
        Assert.That(sh, Is.EqualTo((short)-15));
    }

    [Test]
    public void SignTruncationWorksCorrectly()
    {
        IntegerConstant value = -14;

        var asShort = value.ConvertTo(IntegerKind.I16);
        if (asShort is not short sh)
        {
            Assert.Fail("Conversion failed");
            return;
        }
        Assert.That(sh, Is.EqualTo((short)-14));
    }

    [Test]
    public void NegatingUnsignedIncreasesPrecision()
    {
        IntegerConstant value = 14U;

        var negated = value.TryNegate();
        Assert.That(negated, Is.Not.Null);
        if (negated is not long l)
        {
            Assert.Fail("Conversion failed");
            return;
        }

        Assert.That(l, Is.EqualTo(-14L));
    }

    [Test]
    [TestCaseSource(nameof(GetIntegerKinds))]
    public void IntegerKindsHaveExpectedWidthAndSignedness(IntegerKindCase kindCase)
    {
        var zero = IntegerConstant.Zero(kindCase.Kind);
        var value = new ConstantValue(zero);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(kindCase.Kind.Width, Is.EqualTo(kindCase.Width));
            Assert.That(kindCase.Kind.Sign, Is.EqualTo(kindCase.Sign));
            Assert.That(value.IsSignedInteger, Is.EqualTo(kindCase.Sign == IntegerSign.Signed));
            Assert.That(value.IsUnsignedInteger, Is.EqualTo(kindCase.Sign == IntegerSign.Unsigned));
            Assert.That(HasExpectedIntegerType(zero, kindCase), Is.True);
        }
    }

    [Test]
    [TestCaseSource(nameof(GetIntegerKinds))]
    public void IntegerBinaryOperationsFoldForEveryKind(IntegerKindCase kindCase)
    {
        var kind = kindCase.Kind;
        var left = kindCase.Sign == IntegerSign.Signed ? EncodeSigned(-37, kindCase.Width) : 37;
        UInt128 right = 5;
        var mask = GetMask(kindCase.Width);

        AssertIntegerFold(kindCase, ConstantBinaryOperation.Addition, left, right, (left + right) & mask);
        AssertIntegerFold(kindCase, ConstantBinaryOperation.Subtraction, left, right, (left - right) & mask);
        AssertIntegerFold(kindCase, ConstantBinaryOperation.Multiplication, left, right, (left * right) & mask);
        AssertIntegerFold(
            kindCase,
            ConstantBinaryOperation.Division,
            left,
            right,
            kindCase.Sign == IntegerSign.Signed ? EncodeSigned(-7, kindCase.Width) : 7
        );
        AssertIntegerFold(
            kindCase,
            ConstantBinaryOperation.Modulo,
            left,
            right,
            kindCase.Sign == IntegerSign.Signed ? EncodeSigned(-2, kindCase.Width) : 2
        );
        AssertIntegerFold(kindCase, ConstantBinaryOperation.BitwiseAnd, left, right, left & right);
        AssertIntegerFold(kindCase, ConstantBinaryOperation.BitwiseOr, left, right, left | right);
        AssertIntegerFold(kindCase, ConstantBinaryOperation.BitwiseXor, left, right, left ^ right);

        var shiftLeft = new ConstantValue(IntegerConstant.Create(kind, left)).TryBinary(
            ConstantBinaryOperation.ShiftLeft,
            new ConstantValue(IntegerConstant.One(IntegerKind.I32))
        );
        AssertIntegerFold(shiftLeft, kind, kindCase.Sign, (left << 1) & mask, $"{kindCase} left shift");

        AssertIntegerFold(
            kindCase,
            ConstantBinaryOperation.ShiftRight,
            left,
            1,
            kindCase.Sign == IntegerSign.Signed ? EncodeSigned(-19, kindCase.Width) : left >> 1
        );
        AssertIntegerFold(kindCase, ConstantBinaryOperation.UnsignedShiftRight, left, 1, left >> 1);

        var leftValue = new ConstantValue(IntegerConstant.Create(kind, left));
        var rightValue = new ConstantValue(IntegerConstant.Create(kind, right));
        AssertBooleanFold(
            leftValue.TryBinary(ConstantBinaryOperation.Equality, rightValue),
            false,
            $"{kindCase} equality"
        );
        AssertBooleanFold(
            leftValue.TryBinary(ConstantBinaryOperation.NotEquals, rightValue),
            true,
            $"{kindCase} inequality"
        );
        AssertBooleanFold(
            leftValue.TryBinary(ConstantBinaryOperation.LessThan, rightValue),
            kindCase.Sign == IntegerSign.Signed,
            $"{kindCase} less-than"
        );
        AssertBooleanFold(
            leftValue.TryBinary(ConstantBinaryOperation.LessThanOrEquals, rightValue),
            kindCase.Sign == IntegerSign.Signed,
            $"{kindCase} less-than-or-equal"
        );
        AssertBooleanFold(
            leftValue.TryBinary(ConstantBinaryOperation.GreaterThan, rightValue),
            kindCase.Sign == IntegerSign.Unsigned,
            $"{kindCase} greater-than"
        );
        AssertBooleanFold(
            leftValue.TryBinary(ConstantBinaryOperation.GreaterThanOrEquals, rightValue),
            kindCase.Sign == IntegerSign.Unsigned,
            $"{kindCase} greater-than-or-equal"
        );

        var comparison = leftValue.TryBinary(ConstantBinaryOperation.ThreeWayComparison, rightValue);
        var expectedComparison = kindCase.Sign == IntegerSign.Signed ? -1 : 1;
        AssertIntegerFold(
            comparison,
            IntegerKind.I8,
            IntegerSign.Signed,
            EncodeSigned(expectedComparison, IntegerWidth.W8),
            $"{kindCase} three-way comparison"
        );
    }

    [Test]
    [TestCaseSource(nameof(GetIntegerKinds))]
    public void IntegerUnaryOperationsFoldForEveryKind(IntegerKindCase kindCase)
    {
        var sourceRaw = kindCase.Sign == IntegerSign.Signed ? EncodeSigned(-37, kindCase.Width) : 37;
        var source = new ConstantValue(IntegerConstant.Create(kindCase.Kind, sourceRaw));
        var complement = source.TryBitwiseNot();

        AssertIntegerFold(
            complement,
            kindCase.Kind,
            kindCase.Sign,
            ~sourceRaw & GetMask(kindCase.Width),
            $"{kindCase} bitwise complement"
        );

        var negation = source.TryNegate();
        if (kindCase is { Sign: IntegerSign.Unsigned, Width: IntegerWidth.W128 })
        {
            Assert.That(negation, Is.Null, $"{kindCase} negation cannot be represented");
            return;
        }

        var expectedKind =
            kindCase.Sign == IntegerSign.Signed
                ? kindCase.Kind
                : IntegerKind.Create(kindCase.Width + 1, IntegerSign.Signed);
        var expectedRaw = kindCase.Sign == IntegerSign.Signed ? 37 : EncodeSigned(-37, kindCase.Width + 1);
        AssertIntegerFold(negation, expectedKind, IntegerSign.Signed, expectedRaw, $"{kindCase} negation");
    }

    [Test]
    [TestCaseSource(nameof(GetIntegerKindConversions))]
    public void IntegerConversionsPreserveExpectedBitsAndTargetKind(
        IntegerKindCase sourceCase,
        IntegerKindCase targetCase
    )
    {
        var sourceRaw = sourceCase.Sign == IntegerSign.Signed ? EncodeSigned(-37, sourceCase.Width) : 37;
        var source = IntegerConstant.Create(sourceCase.Kind, sourceRaw);
        var converted = new ConstantValue(source.ConvertTo(targetCase.Kind));
        var expectedRaw =
            sourceCase.Sign == IntegerSign.Signed && targetCase.Sign == IntegerSign.Signed
                ? EncodeSigned(-37, targetCase.Width)
                : sourceRaw & GetMask(targetCase.Width);

        AssertIntegerFold(
            converted,
            targetCase.Kind,
            targetCase.Sign,
            expectedRaw,
            $"{sourceCase} to {targetCase} conversion"
        );
    }

    [Test]
    [TestCaseSource(nameof(GetIntegerKinds))]
    public void IntegerShiftsHandleOutOfRangeAndNegativeAmounts(IntegerKindCase kindCase)
    {
        var sourceRaw = kindCase.Sign == IntegerSign.Signed ? EncodeSigned(-37, kindCase.Width) : 37;
        var source = new ConstantValue(IntegerConstant.Create(kindCase.Kind, sourceRaw));
        var shiftByWidth = new IntegerConstant(kindCase.Kind.BitCount);
        var negativeShift = new IntegerConstant(-1);

        AssertIntegerFold(
            source.TryBinary(ConstantBinaryOperation.ShiftLeft, shiftByWidth),
            kindCase.Kind,
            kindCase.Sign,
            0,
            $"{kindCase} left shift by width"
        );
        AssertIntegerFold(
            source.TryBinary(ConstantBinaryOperation.ShiftRight, shiftByWidth),
            kindCase.Kind,
            kindCase.Sign,
            kindCase.Sign == IntegerSign.Signed ? GetMask(kindCase.Width) : 0,
            $"{kindCase} arithmetic right shift by width"
        );
        AssertIntegerFold(
            source.TryBinary(ConstantBinaryOperation.UnsignedShiftRight, shiftByWidth),
            kindCase.Kind,
            kindCase.Sign,
            0,
            $"{kindCase} unsigned right shift by width"
        );

        using (Assert.EnterMultipleScope())
        {
            Assert.That(source.TryBinary(ConstantBinaryOperation.ShiftLeft, negativeShift), Is.Null);
            Assert.That(source.TryBinary(ConstantBinaryOperation.ShiftRight, negativeShift), Is.Null);
            Assert.That(source.TryBinary(ConstantBinaryOperation.UnsignedShiftRight, negativeShift), Is.Null);
        }
    }

    private static void AssertIntegerFold(
        IntegerKindCase kindCase,
        ConstantBinaryOperation operation,
        UInt128 left,
        UInt128 right,
        UInt128 expected
    )
    {
        var leftValue = new ConstantValue(IntegerConstant.Create(kindCase.Kind, left));
        var rightValue = new ConstantValue(IntegerConstant.Create(kindCase.Kind, right));
        AssertIntegerFold(
            leftValue.TryBinary(operation, rightValue),
            kindCase.Kind,
            kindCase.Sign,
            expected,
            $"{kindCase} {operation}"
        );
    }

    private static void AssertIntegerFold(
        ConstantValue? result,
        IntegerKind expectedKind,
        IntegerSign expectedSign,
        UInt128 expectedRaw,
        string context
    )
    {
        Assert.That(result, Is.Not.Null, context);
        Assert.That(result!.Value.TryGetValue(out IntegerConstant actual), Is.True, context);

        var actualValue = new ConstantValue(actual);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(actualValue.IsSignedInteger, Is.EqualTo(expectedSign == IntegerSign.Signed), context);
            Assert.That(actualValue.IsUnsignedInteger, Is.EqualTo(expectedSign == IntegerSign.Unsigned), context);
            Assert.That(
                HasExpectedIntegerType(actual, new IntegerKindCase(expectedKind, expectedKind.Width, expectedSign)),
                Is.True,
                context
            );
            Assert.That(actual.Value, Is.EqualTo(IntegerConstant.Create(expectedKind, expectedRaw).Value), context);
        }
    }

    private static void AssertBooleanFold(ConstantValue? result, bool expected, string context)
    {
        Assert.That(result, Is.Not.Null, context);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.Value.TryGetValue(out bool actual), Is.True, context);
            Assert.That(actual, Is.EqualTo(expected), context);
        }
    }

    private static UInt128 EncodeSigned(long value, IntegerWidth width)
    {
        return unchecked((UInt128)(Int128)value) & GetMask(width);
    }

    private static UInt128 GetMask(IntegerWidth width)
    {
        return width switch
        {
            IntegerWidth.W8 => byte.MaxValue,
            IntegerWidth.W16 => ushort.MaxValue,
            IntegerWidth.W32 => uint.MaxValue,
            IntegerWidth.W64 => ulong.MaxValue,
            IntegerWidth.W128 => UInt128.MaxValue,
            _ => throw new ArgumentOutOfRangeException(nameof(width), width, null),
        };
    }

    private static bool HasExpectedIntegerType(IntegerConstant value, IntegerKindCase kindCase)
    {
        return (kindCase.Width, kindCase.Sign) switch
        {
            (IntegerWidth.W8, IntegerSign.Signed) => value is sbyte,
            (IntegerWidth.W16, IntegerSign.Signed) => value is short,
            (IntegerWidth.W32, IntegerSign.Signed) => value is int,
            (IntegerWidth.W64, IntegerSign.Signed) => value is long,
            (IntegerWidth.W128, IntegerSign.Signed) => value is Int128,
            (IntegerWidth.W8, IntegerSign.Unsigned) => value is byte,
            (IntegerWidth.W16, IntegerSign.Unsigned) => value is ushort,
            (IntegerWidth.W32, IntegerSign.Unsigned) => value is uint,
            (IntegerWidth.W64, IntegerSign.Unsigned) => value is ulong,
            (IntegerWidth.W128, IntegerSign.Unsigned) => value is UInt128,
            _ => throw new ArgumentOutOfRangeException(nameof(kindCase), kindCase, null),
        };
    }
}
