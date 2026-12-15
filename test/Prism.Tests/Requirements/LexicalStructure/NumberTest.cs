// @file NumberTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Numerics;
using Prism.Syntax;
using Prism.Syntax.Parser;
using Prism.Tests.Helpers;
using Prism.Utils;
using Singulink.Numerics;

namespace Prism.Tests.Requirements.LexicalStructure;

public class NumberTest
{
    private static void ParseIntegerLiteral(string number, int value, IntegerBase @base, IntegerSuffix suffix)
    {
        var lexer = new Lexer(number);
        var token = lexer.Next();
        Assert.That(token.Kind, Is.EqualTo(SyntaxKind.IntegerLiteralToken));

        var data = token.GetValue<IntegerLiteralData>();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(data.Base, Is.EqualTo(@base));
            Assert.That(data.Suffix, Is.EqualTo(suffix));
            Assert.That(data.Value, Is.EqualTo((BigInteger)value));
        }
    }

    private static void ParseFloatLiteral(string number, decimal value, FloatSuffix suffix)
    {
        var lexer = new Lexer(number);
        var token = lexer.Next();
        Assert.That(token.Kind, Is.EqualTo(SyntaxKind.FloatingPointLiteralToken));

        var data = token.GetValue<FloatLiteralData>();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(data.Suffix, Is.EqualTo(suffix));
            var (significand, exponent) = GetSignificandAndExponent(value);
            Assert.That(data.Significand, Is.EqualTo(significand));
            Assert.That(data.Exponent10, Is.EqualTo(exponent));
        }
    }

    private static (BigInteger, int) GetSignificandAndExponent(decimal value)
    {
        var bits = decimal.GetBits(value);

        var lo = (uint)bits[0];
        var mid = (uint)bits[1];
        var hi = (uint)bits[2];
        var flags = bits[3];

        var scale = -((flags >> 16) & 0xFF);
        var isNegative = (flags & unchecked((int)0x80000000)) != 0;

        var integer = lo | ((BigInteger)mid << 32) | ((BigInteger)hi << 64);

        if (isNegative)
            integer = -integer;

        return (integer, scale);
    }

    private static void ParseInvalidLiteral(string number)
    {
        var tokens = LexerHelpers.LexAll(number);
        Assert.That(tokens, Has.Count.GreaterThan(2));
    }

    [Test]
    [TestCase("123", 123)]
    [TestCase("435353", 435353)]
    [TestCase("0003", 3)]
    [TestCase("423ni", null)]
    [TestsRequirements("LEX-NUM-001")]
    public void ValidDecimalIntegers(string number, int? value)
    {
        if (value is not null)
        {
            ParseIntegerLiteral(number, value.Value, IntegerBase.Decimal, IntegerSuffix.None);
        }
        else
        {
            ParseInvalidLiteral(number);
        }
    }

    [Test]
    [TestCase("0x123", 0x123)]
    [TestCase("0X435353", 0x435353)]
    [TestCase("0xA423F", 0xA423F)]
    [TestCase("0xABC", 0xABC)]
    [TestCase("0Xdef", 0xdef)]
    [TestCase("0Xdefgh", null)]
    [TestCase("0xfasafasf", null)]
    [TestsRequirements("LEX-NUM-002", "LEX-NUM-004")]
    public void ValidHexIntegers(string number, int? value)
    {
        if (value is not null)
        {
            ParseIntegerLiteral(number, value.Value, IntegerBase.Hex, IntegerSuffix.None);
        }
        else
        {
            ParseInvalidLiteral(number);
        }
    }

    [Test]
    [TestCase("0b01011101", 0b01011101)]
    [TestCase("0B1010", 0b1010)]
    [TestCase("0b012", null)]
    [TestsRequirements("LEX-NUM-003", "LEX-NUM-005")]
    public void ValidBinaryIntegers(string number, int? value)
    {
        if (value is not null)
        {
            ParseIntegerLiteral(number, value.Value, IntegerBase.Binary, IntegerSuffix.None);
        }
        else
        {
            ParseInvalidLiteral(number);
        }
    }

    [Test]
    [TestCase("3_000", 3000, SyntaxKind.IntegerLiteralToken)]
    [TestCase("0xAB__CD", 0xABCD, SyntaxKind.IntegerLiteralToken)]
    [TestCase("0b0011___1110", 0b00111110, SyntaxKind.IntegerLiteralToken)]
    [TestCase("0x_123", 0x123, SyntaxKind.IntegerLiteralToken)]
    [TestCase("0b_00111110", 0b00111110, SyntaxKind.IntegerLiteralToken)]
    [TestsRequirements("LEX-NUM-007")]
    public void UnderscoresAsSeparators(string number, decimal value, SyntaxKind expectedKind)
    {
        var lexer = new Lexer(number);
        var token = lexer.Next();
        Assert.That(token.Kind, Is.EqualTo(expectedKind));

        switch (expectedKind)
        {
            case SyntaxKind.IntegerLiteralToken:
            {
                var data = token.GetValue<IntegerLiteralData>();
                Assert.That(data.Value, Is.EqualTo((BigInteger)value));
                break;
            }
            case SyntaxKind.FloatingPointLiteralToken:
            {
                var data = token.GetValue<FloatLiteralData>();
                break;
            }
            default:
                Assert.Fail($"Unexpected token kind: {expectedKind}");
                break;
        }
    }

    [Test]
    [TestCase("_200", true)]
    [TestCase("0xAB__", false)]
    [TestsRequirements("LEX-NUM-007")]
    public void LeadingAndTrailingUnderscores(string number, bool isLeading)
    {
        var lexer = new Lexer(number);
        var token = lexer.Next();
        if (isLeading)
        {
            // A leading digit separator should form an identifier
            Assert.That(token.Kind, Is.EqualTo(SyntaxKind.IdentifierToken));
        }
        else
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(token.Kind, Is.EqualTo(SyntaxKind.IntegerLiteralToken));
                Assert.That(token.ContainsDiagnostics, Is.True);
            }
        }
    }

    private static IEnumerable FloatParseCases()
    {
        yield return new TestCaseData<string, decimal?>("0.5", 0.5m);
        yield return new TestCaseData<string, decimal?>("4.505", 4.505m);
        yield return new TestCaseData<string, decimal?>("6.000", 6.000m);
        yield return new TestCaseData<string, decimal?>("0.5.5", null);
    }

    [Test]
    [TestCaseSource(nameof(FloatParseCases))]
    [TestsRequirements("LEX-NUM-008", "LEX-NUM-009")]
    public void AtMostOneDecimalPoint(string number, decimal? value)
    {
        if (value is not null)
        {
            ParseFloatLiteral(number, value.Value, FloatSuffix.None);
        }
        else
        {
            ParseInvalidLiteral(number);
        }
    }

    private static IEnumerable LeadingDecimalPlaceCases()
    {
        yield return new TestCaseData<string, decimal>(".5", .5m);
        yield return new TestCaseData<string, decimal>(".0", .0m);
        yield return new TestCaseData<string, decimal>(".1223", .1223m);
    }

    [Test]
    [TestCaseSource(nameof(LeadingDecimalPlaceCases))]
    [TestsRequirements("LEX-NUM-010")]
    public void LeadingDecimalPlace(string number, decimal value)
    {
        ParseFloatLiteral(number, value, FloatSuffix.None);
    }

    private static IEnumerable TrailingDecimalPlaceCases()
    {
        yield return new TestCaseData<string, decimal>("5.", 5m);
        yield return new TestCaseData<string, decimal>("0.", 0m);
        yield return new TestCaseData<string, decimal>("1223.", 1223m);
    }

    [Test]
    [TestCase("5.")]
    [TestCase("0.")]
    [TestCase("123.")]
    [TestsRequirements("LEX-NUM-011")]
    public void TrailingDecimalPlace(string number)
    {
        ParseInvalidLiteral(number);
    }
}
