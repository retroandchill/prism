// @file CharacterTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Text;
using Prism.Syntax;
using Prism.Syntax.Parser;

namespace Prism.Tests.Requirements.LexicalStructure;

public class CharacterTest
{
    private static void ParseValidCharacterLiteral(
        string input,
        Rune value,
        CharacterEncoding encoding = CharacterEncoding.Utf8
    )
    {
        var lexer = new Lexer(input);
        var token = lexer.Next();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(token.Kind, Is.EqualTo(SyntaxKind.CharacterLiteralToken));
            Assert.That(token.ContainsDiagnostics, Is.False);
        }

        var data = token.GetValue<CharacterLiteralData>();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(data.Value, Is.EqualTo(value));
            Assert.That(data.Encoding, Is.EqualTo(encoding));
        }
    }

    private static void ParseInvalidCharacter(string input)
    {
        var lexer = new Lexer(input);
        var token = lexer.Next();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(token.Kind, Is.EqualTo(SyntaxKind.CharacterLiteralToken));
            Assert.That(token.ContainsDiagnostics, Is.True);
        }
    }

    [Test]
    [TestCase("'e'", 'e')]
    [TestCase("'1'", '1')]
    [TestCase("'A'", 'A')]
    [TestCase("'$'", '$')]
    public void ValidCharacterLiterals(string input, char character)
    {
        ParseValidCharacterLiteral(input, new Rune(character));
    }

    [Test]
    public void EmptyCharacterLiteralInvalid()
    {
        ParseInvalidCharacter("''");
    }

    [Test]
    [TestCase("'ab'")]
    [TestCase("'abc'")]
    [TestCase("'arfAKNLKDSAGN'")]
    public void MultiCharacterLiteralInvalid(string input)
    {
        ParseInvalidCharacter(input);
    }

    [Test]
    [TestCase("u'e'", 'e')]
    [TestCase("u'1'", '1')]
    [TestCase("u'A'", 'A')]
    [TestCase("u'$'", '$')]
    public void Utf16Prefix(string input, char character)
    {
        ParseValidCharacterLiteral(input, new Rune(character), CharacterEncoding.Utf16);
    }

    [Test]
    [TestCase("U'e'", 'e')]
    [TestCase("U'1'", '1')]
    [TestCase("U'A'", 'A')]
    [TestCase("U'$'", '$')]
    public void Utf32Prefix(string input, char character)
    {
        ParseValidCharacterLiteral(input, new Rune(character), CharacterEncoding.Utf32);
    }

    private static IEnumerable ValidEncodings()
    {
        yield return TestCaseData.Create("'r'", new Rune('r'), CharacterEncoding.Utf8);
        yield return TestCaseData.Create("u'r'", new Rune('r'), CharacterEncoding.Utf16);
        yield return TestCaseData.Create("U'r'", new Rune('r'), CharacterEncoding.Utf32);

        yield return TestCaseData.Create("u'¡'", new Rune('¡'), CharacterEncoding.Utf16);
        yield return TestCaseData.Create("U'¡'", new Rune('¡'), CharacterEncoding.Utf32);

        yield return TestCaseData.Create("u'é'", new Rune('é'), CharacterEncoding.Utf16);
        yield return TestCaseData.Create("U'é'", new Rune('é'), CharacterEncoding.Utf32);

        yield return TestCaseData.Create("u'π'", new Rune('π'), CharacterEncoding.Utf16);
        yield return TestCaseData.Create("U'π'", new Rune('π'), CharacterEncoding.Utf32);

        yield return TestCaseData.Create("u'߿'", new Rune('߿'), CharacterEncoding.Utf16);
        yield return TestCaseData.Create("U'߿'", new Rune('߿'), CharacterEncoding.Utf32);

        yield return TestCaseData.Create("u'ࠀ'", new Rune('ࠀ'), CharacterEncoding.Utf16);
        yield return TestCaseData.Create("U'ࠀ'", new Rune('ࠀ'), CharacterEncoding.Utf32);

        yield return TestCaseData.Create("u'—'", new Rune('—'), CharacterEncoding.Utf16);
        yield return TestCaseData.Create("U'—'", new Rune('—'), CharacterEncoding.Utf32);

        yield return TestCaseData.Create("u'€'", new Rune('€'), CharacterEncoding.Utf16);
        yield return TestCaseData.Create("U'€'", new Rune('€'), CharacterEncoding.Utf32);

        yield return TestCaseData.Create("u'漢'", new Rune('漢'), CharacterEncoding.Utf16);
        yield return TestCaseData.Create("U'漢'", new Rune('漢'), CharacterEncoding.Utf32);

        yield return TestCaseData.Create("U'𐀀'", new Rune(0x10000), CharacterEncoding.Utf32);
        yield return TestCaseData.Create("U'🚀'", new Rune(0x1F680), CharacterEncoding.Utf32);
        yield return TestCaseData.Create("U'𝕏'", new Rune(0x1D54F), CharacterEncoding.Utf32);
        yield return TestCaseData.Create("U'𠀀'", new Rune(0x20000), CharacterEncoding.Utf32);
    }

    [Test]
    [TestCaseSource(nameof(ValidEncodings))]
    public void ValidEncodingUnits(string input, Rune character, CharacterEncoding encoding)
    {
        ParseValidCharacterLiteral(input, character, encoding);
    }

    [Test]
    [TestCase("'¡'")]
    [TestCase("'é'")]
    [TestCase("'π'")]
    [TestCase("'߿'")]
    [TestCase("'ࠀ'")]
    [TestCase("'—'")]
    [TestCase("'€'")]
    [TestCase("'漢'")]
    [TestCase("'𐀀'")]
    [TestCase("u'𐀀'")]
    [TestCase("'🚀'")]
    [TestCase("u'🚀'")]
    [TestCase("'𝕏'")]
    [TestCase("u'𝕏'")]
    [TestCase("'𠀀'")]
    [TestCase("u'𠀀'")]
    public void InvalidEncodingUnits(string input)
    {
        ParseInvalidCharacter(input);
    }

    [Test]
    [TestCase(@"'\n'", '\n')]
    [TestCase(@"'\t'", '\t')]
    [TestCase(@"'\r'", '\r')]
    [TestCase(@"'\\'", '\\')]
    [TestCase(@"'\''", '\'')]
    [TestCase("'\\\"'", '"')]
    [TestCase(@"'\b'", '\b')]
    [TestCase(@"'\v'", '\v')]
    [TestCase(@"'\0'", '\0')]
    public void ValidEscapeCharacters(string input, char value)
    {
        ParseValidCharacterLiteral(input, new Rune(value));
    }

    [Test]
    [TestCase(@"'\5'")]
    [TestCase(@"'\i'")]
    [TestCase(@"'\N'")]
    [TestCase(@"'\é'")]
    [TestCase(@"'\🚀'")]
    public void InvalidEscapeCharacters(string input)
    {
        ParseInvalidCharacter(input);
    }
}
