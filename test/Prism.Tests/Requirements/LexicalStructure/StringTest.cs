// @file StringTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Syntax;
using Prism.Syntax.Parser;

namespace Prism.Tests.Requirements.LexicalStructure;

public class StringTest
{
    private static void ParseValidCharacterLiteral(
        string input,
        string value,
        CharacterEncoding encoding = CharacterEncoding.Utf8
    )
    {
        var lexer = new Lexer(input);
        var token = lexer.Next();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(token.Kind, Is.EqualTo(SyntaxKind.StringLiteralToken));
            Assert.That(token.ContainsDiagnostics, Is.False);
        }

        var data = token.GetValue<StringLiteralData>();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(data.Value, Is.EqualTo(value));
            Assert.That(data.Encoding, Is.EqualTo(encoding));
        }
    }

    private static void ParseInvalidCharacterLiteral(string input)
    {
        var lexer = new Lexer(input);
        var token = lexer.Next();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(token.Kind, Is.EqualTo(SyntaxKind.StringLiteralToken));
            Assert.That(token.ContainsDiagnostics, Is.True);
        }
    }

    [Test]
    [TestCase("\"\"", "")]
    [TestCase("\"Hello\"", "Hello")]
    [TestCase("\"Pokémon\"", "Pokémon")]
    [TestCase("\"This has an emoji🚀\"", "This has an emoji🚀")]
    public void ParseStringValue(string input, string value)
    {
        ParseValidCharacterLiteral(input, value);
    }

    [Test]
    [TestCase("\"Hello\\n\"", "Hello\n")]
    [TestCase("\"Hello\\t\"", "Hello\t")]
    [TestCase("\"Hello\\r\"", "Hello\r")]
    [TestCase("\"\\\\Hello\\\\\"", @"\Hello\")]
    [TestCase("\"\'Hello\'\"", "'Hello'")]
    [TestCase("\"\\\"Hello\\\"\"", "\"Hello\"")]
    [TestCase("\"Hello\\b\"", "Hello\b")]
    [TestCase("\"Hello\\v\"", "Hello\v")]
    [TestCase("\"Hello\\0\"", "Hello\0")]
    public void StringWithValidEscapeSequences(string input, string value)
    {
        ParseValidCharacterLiteral(input, value);
    }

    [Test]
    [TestCase("\"\\i\"")]
    [TestCase("\"\\i\\1\\3\"")]
    [TestCase("\"\\n\\i\"")]
    [TestCase("\"Text and invalid\\i\"")]
    [TestCase("\"\\é\\🚀\"")]
    public void StringWithInvalidEscapeSequences(string input)
    {
        ParseInvalidCharacterLiteral(input);
    }

    [Test]
    [TestCase("\"Reaches EOF")]
    [TestCase("\"Tries to split\nthe line\"")]
    [TestCase("\"Tries to split\rthe line\"")]
    [TestCase("\"Tries to split\r\nthe line\"")]
    [TestCase("\"")]
    public void StringLiteralTermination(string input)
    {
        ParseInvalidCharacterLiteral(input);
    }
}
