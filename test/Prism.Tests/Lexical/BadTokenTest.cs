// @file BadTokenTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Syntax;
using Prism.Syntax.Green;
using Prism.Syntax.Parser;

namespace Prism.Tests.Lexical;

public class BadTokenTest
{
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
