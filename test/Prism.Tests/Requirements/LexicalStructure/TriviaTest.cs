// @file TriviaTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Syntax;
using Prism.Tests.Helpers;

namespace Prism.Tests.Requirements.LexicalStructure;

public class TriviaTest
{
    [Test]
    [TestCase("var x")]
    [TestCase("var\tx")]
    [TestCase("var\nx")]
    [TestCase("var\rx")]
    [TestCase("var\r\nx")]
    public void WhitespaceBetweenTokensIsIgnored(string source)
    {
        var tokens = LexerHelpers.LexAll(source);
        var kinds = tokens.Select(t => t.Kind).ToImmutableArray();

        Assert.That(kinds, Is.EqualTo([SyntaxKind.VarKeyword, SyntaxKind.IdentifierToken, SyntaxKind.EofToken]));
    }

    [Test]
    public void WhitespaceSeparatesTokens()
    {
        var tokens = LexerHelpers.LexAll("varx");
        var kinds = tokens.Select(t => t.Kind).ToImmutableArray();

        Assert.That(kinds, Is.EqualTo([SyntaxKind.IdentifierToken, SyntaxKind.EofToken]));
    }

    [Test]
    public void SkipsLineComments()
    {
        const string source = """
            // This is a line comment
            var x = 5; // This is another line comment
            """;
        var tokens = LexerHelpers.LexAll(source).Select(x => x.Kind).ToImmutableArray();
        Assert.That(
            tokens,
            Is.EqualTo([
                SyntaxKind.VarKeyword,
                SyntaxKind.IdentifierToken,
                SyntaxKind.EqualToken,
                SyntaxKind.IntegerLiteralToken,
                SyntaxKind.SemicolonToken,
                SyntaxKind.EofToken,
            ])
        );
    }

    [Test]
    public void BlockCommentSpansMultipleLines()
    {
        const string source = """
            /*
            This is a block comment
            that spans multiple lines
            */
            var x = 5;
            """;
        var tokens = LexerHelpers.LexAll(source).Select(x => x.Kind).ToImmutableArray();
        Assert.That(
            tokens,
            Is.EqualTo([
                SyntaxKind.VarKeyword,
                SyntaxKind.IdentifierToken,
                SyntaxKind.EqualToken,
                SyntaxKind.IntegerLiteralToken,
                SyntaxKind.SemicolonToken,
                SyntaxKind.EofToken,
            ])
        );
    }

    [Test]
    public void BlockCommentsSplitLine()
    {
        const string source = "var x = /* This is a block comment */ 5;";
        var tokens = LexerHelpers.LexAll(source).Select(x => x.Kind).ToImmutableArray();
        Assert.That(
            tokens,
            Is.EqualTo([
                SyntaxKind.VarKeyword,
                SyntaxKind.IdentifierToken,
                SyntaxKind.EqualToken,
                SyntaxKind.IntegerLiteralToken,
                SyntaxKind.SemicolonToken,
                SyntaxKind.EofToken,
            ])
        );
    }

    [Test]
    public void UnterminatedBlockComment()
    {
        const string source = """
            /*
            This is a block comment
            that spans multiple lines
            var x = 5;
            """;
        var tokens = LexerHelpers.LexAll(source);
        var kinds = tokens.Select(x => x.Kind).ToImmutableArray();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(tokens, Has.Count.EqualTo(1));
            Assert.That(kinds, Is.EqualTo([SyntaxKind.EofToken]));
        }

        Assert.That(tokens[0].LeadingTrivia, Is.Not.Null);
        Assert.That(tokens[0].LeadingTrivia.Diagnostics, Is.Not.Empty);
    }
}
