// @file FloatConstantTests.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Globalization;
using Prism.Semantic.Constants;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;
using FloatConstant = Prism.Semantic.Constants.FloatConstant;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism.Tests.Constants;

public class FloatConstantTests
{
    public sealed record FloatKindCase(FloatKind Kind, Type ValueType);

    private static readonly FloatKindCase[] FloatKinds =
    [
        new(FloatKind.F32, typeof(float)),
        new(FloatKind.F64, typeof(double)),
    ];

    private static IEnumerable<TestCaseData<FloatKindCase>> GetFloatKinds()
    {
        return FloatKinds.Select(kind => new TestCaseData<FloatKindCase>(kind));
    }

    private static IEnumerable<TestCaseData<FloatKindCase, FloatKindCase>> GetFloatKindConversions()
    {
        return FloatKinds.SelectMany(
            _ => FloatKinds,
            (source, target) => new TestCaseData<FloatKindCase, FloatKindCase>(source, target)
        );
    }

    [Test]
    [TestCaseSource(nameof(GetFloatKinds))]
    public void FloatKindsHaveExpectedType(FloatKindCase kindCase)
    {
        var zero = FloatConstant.Zero(kindCase.Kind);
        var value = new ConstantValue(zero);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(zero.Kind, Is.EqualTo(kindCase.Kind));
            Assert.That(zero.IsZero, Is.True);
            Assert.That(zero.IsOne, Is.False);
            Assert.That(zero.Value.GetType(), Is.EqualTo(kindCase.ValueType));
            Assert.That(value.IsFloat, Is.True);
        }
    }

    [Test]
    [TestCaseSource(nameof(GetFloatKinds))]
    public void FloatBinaryOperationsFoldForEveryKind(FloatKindCase kindCase)
    {
        var left = kindCase.Kind == FloatKind.F32 ? new FloatConstant(-37.0F) : new FloatConstant(-37.0D);
        var right = kindCase.Kind == FloatKind.F32 ? new FloatConstant(5.0F) : new FloatConstant(5.0D);
        var leftValue = new ConstantValue(left);
        var rightValue = new ConstantValue(right);

        AssertFloatFold(leftValue.TryBinary(ConstantBinaryOperation.Addition, rightValue), -32, kindCase, "addition");
        AssertFloatFold(
            leftValue.TryBinary(ConstantBinaryOperation.Subtraction, rightValue),
            -42,
            kindCase,
            "subtraction"
        );
        AssertFloatFold(
            leftValue.TryBinary(ConstantBinaryOperation.Multiplication, rightValue),
            -185,
            kindCase,
            "multiplication"
        );
        AssertFloatFold(leftValue.TryBinary(ConstantBinaryOperation.Division, rightValue), -7.4, kindCase, "division");
        AssertFloatFold(leftValue.TryBinary(ConstantBinaryOperation.Modulo, rightValue), -2, kindCase, "modulo");

        AssertBooleanFold(leftValue.TryBinary(ConstantBinaryOperation.Equality, rightValue), false, "equality");
        AssertBooleanFold(leftValue.TryBinary(ConstantBinaryOperation.NotEquals, rightValue), true, "inequality");
        AssertBooleanFold(leftValue.TryBinary(ConstantBinaryOperation.LessThan, rightValue), true, "less-than");
        AssertBooleanFold(
            leftValue.TryBinary(ConstantBinaryOperation.LessThanOrEquals, rightValue),
            true,
            "less-than-or-equal"
        );
        AssertBooleanFold(leftValue.TryBinary(ConstantBinaryOperation.GreaterThan, rightValue), false, "greater-than");
        AssertBooleanFold(
            leftValue.TryBinary(ConstantBinaryOperation.GreaterThanOrEquals, rightValue),
            false,
            "greater-than-or-equal"
        );
        AssertIntegerFold(
            leftValue.TryBinary(ConstantBinaryOperation.ThreeWayComparison, rightValue),
            -1,
            "three-way comparison"
        );
    }

    [Test]
    [TestCaseSource(nameof(GetFloatKinds))]
    public void FloatUnaryNegationFoldsForEveryKind(FloatKindCase kindCase)
    {
        var source = kindCase.Kind == FloatKind.F32 ? new FloatConstant(-37.0F) : new FloatConstant(-37.0D);
        AssertFloatFold(new ConstantValue(source).TryNegate(), 37, kindCase, "negation");
    }

    [Test]
    [TestCaseSource(nameof(GetFloatKindConversions))]
    public void FloatConversionsPreserveValueAndTargetKind(FloatKindCase sourceCase, FloatKindCase targetCase)
    {
        var source = sourceCase.Kind == FloatKind.F32 ? new FloatConstant(37.25F) : new FloatConstant(37.25D);
        var converted = source.ConvertTo(targetCase.Kind);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(converted.Kind, Is.EqualTo(targetCase.Kind));
            Assert.That(
                Convert.ToDouble(converted.Value, CultureInfo.InvariantCulture),
                Is.EqualTo(37.25).Within(0.00001)
            );
        }
    }

    [Test]
    public void FloatOperationsPromoteToDoubleWhenKindsDiffer()
    {
        var result = new ConstantValue(new FloatConstant(1.5F)).TryBinary(
            ConstantBinaryOperation.Addition,
            new ConstantValue(new FloatConstant(2.25D))
        );

        AssertFloatFold(result, 3.75, FloatKinds[1], "mixed-kind addition");
    }

    private static void AssertFloatFold(ConstantValue? result, double expected, FloatKindCase kindCase, string context)
    {
        Assert.That(result, Is.Not.Null, context);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.Value.TryGetValue(out FloatConstant actual), Is.True, context);
            Assert.That(actual.Kind, Is.EqualTo(kindCase.Kind), context);
            Assert.That(
                Convert.ToDouble(actual.Value, CultureInfo.InvariantCulture),
                Is.EqualTo(expected).Within(0.00001),
                context
            );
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

    private static void AssertIntegerFold(ConstantValue? result, int expected, string context)
    {
        Assert.That(result, Is.Not.Null, context);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result!.Value.TryGetValue(out IntegerConstant actual), Is.True, context);
            Assert.That(Convert.ToInt32(actual.Value), Is.EqualTo(expected), context);
        }
    }
}
