// @file LexerTests.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Syntax;
using Prism.Syntax.Green;
using Prism.Syntax.Parser;

namespace Prism.Tests;

public class LexerTests
{
    private static List<SyntaxKind> LexAll(string source)
    {
        var lexer = new Lexer(source);
        var tokens = new List<SyntaxKind>();
        while (true)
        {
            var token = lexer.Next();
            tokens.Add(token.Kind);
            if (token.Kind == SyntaxKind.EofToken)
                break;
        }

        return tokens;
    }

    [Test]
    public void SimpleGrammar()
    {
        const string source = """
            func do_thing(x: i32) {
              return x + 1;
            }
            """;
        var tokens = LexAll(source);
        Assert.That(
            tokens,
            Is.EqualTo([
                SyntaxKind.FuncKeyword,
                SyntaxKind.IdentifierToken,
                SyntaxKind.OpenParenToken,
                SyntaxKind.IdentifierToken,
                SyntaxKind.ColonToken,
                SyntaxKind.I32Keyword,
                SyntaxKind.CloseParenToken,
                SyntaxKind.OpenBraceToken,
                SyntaxKind.ReturnKeyword,
                SyntaxKind.IdentifierToken,
                SyntaxKind.PlusToken,
                SyntaxKind.IntegerLiteralToken,
                SyntaxKind.SemicolonToken,
                SyntaxKind.CloseBraceToken,
                SyntaxKind.EofToken,
            ])
        );
    }

    [Test]
    public void ActualPicksUpDotSeparators()
    {
        const string source = "Console::out.write(msg);";
        var tokens = LexAll(source);
        Assert.That(
            tokens,
            Is.EqualTo([
                SyntaxKind.IdentifierToken,
                SyntaxKind.DoubleColonToken,
                SyntaxKind.IdentifierToken,
                SyntaxKind.PeriodToken,
                SyntaxKind.IdentifierToken,
                SyntaxKind.OpenParenToken,
                SyntaxKind.IdentifierToken,
                SyntaxKind.CloseParenToken,
                SyntaxKind.SemicolonToken,
                SyntaxKind.EofToken,
            ])
        );
    }

    [Test]
    public void UnknownCharacterProducesBadToken()
    {
        var lexer = new Lexer("@");

        var token = lexer.Next();

        Assert.That(token, Is.InstanceOf<GreenBadToken>());
        using (Assert.EnterMultipleScope())
        {
            Assert.That(token.Kind, Is.EqualTo(SyntaxKind.BadToken));
            Assert.That(token.Text, Is.EqualTo("@"));
            Assert.That(token.Width, Is.EqualTo(1));
            Assert.That(lexer.Next().Kind, Is.EqualTo(SyntaxKind.EofToken));
        }
    }

    [Test]
    public void BadTokenConsumesOneUnicodeScalar()
    {
        var lexer = new Lexer("😀+");

        var badToken = lexer.Next();
        var plusToken = lexer.Next();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(badToken.Kind, Is.EqualTo(SyntaxKind.BadToken));
            Assert.That(badToken.Text, Is.EqualTo("😀"));
            Assert.That(badToken.Width, Is.EqualTo(2));
            Assert.That(plusToken.Kind, Is.EqualTo(SyntaxKind.PlusToken));
        }
    }

    [Test]
    public void BadTokenPreservesLeadingAndTrailingTrivia()
    {
        var lexer = new Lexer("  @  +");

        var badToken = lexer.Next();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(badToken.Kind, Is.EqualTo(SyntaxKind.BadToken));
            Assert.That(badToken.Text, Is.EqualTo("@"));
            Assert.That(badToken.HasLeadingTrivia, Is.True);
            Assert.That(badToken.HasTrailingTrivia, Is.True);
            Assert.That(lexer.Next().Kind, Is.EqualTo(SyntaxKind.PlusToken));
        }
    }
}
