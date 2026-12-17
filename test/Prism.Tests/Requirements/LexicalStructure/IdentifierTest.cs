// @file IdentifierTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Syntax;
using Prism.Syntax.Parser;

namespace Prism.Tests.Requirements.LexicalStructure;

public class IdentifierTest
{
    [Test]
    [TestCase("a")]
    [TestCase("_")]
    [TestCase("x1")]
    [TestCase("abc")]
    [TestCase("_x")]
    [TestCase("Z")]
    [TestCase("a1")]
    [TestCase("a_b")]
    [TestCase("abc123")]
    [TestCase("abc_123")]
    [TestCase("A_B_C")]
    [TestCase("a__b")]
    [TestCase("___")]
    public void ValidIdentifiers(string identifier)
    {
        var lexer = new Lexer(identifier);
        var token = lexer.Next();
        Assert.That(token.Kind, Is.EqualTo(SyntaxKind.IdentifierToken));

        var identifierValue = token.GetValue<IdentifierData>();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(identifierValue.Value, Is.EqualTo(identifier));
            Assert.That(identifierValue.Text, Is.EqualTo(identifier));
            Assert.That(identifierValue.ContextualKind, Is.EqualTo(SyntaxKind.IdentifierToken));
            Assert.That(identifierValue.IsEscaped, Is.False);
        }
    }

    [Test]
    [TestCase("@x")]
    [TestCase("@_")]
    [TestCase("@abc")]
    [TestCase("@a1_b")]
    [TestCase("@if")]
    [TestCase("@if")]
    [TestCase("@for")]
    [TestCase("@while")]
    [TestCase("@return")]
    [TestCase("@file")]
    [TestCase("@where")]
    [TestCase("@partial")]
    [TestCase("@take")]
    [TestCase("@name")]
    [TestCase("@customer")]
    [TestCase("@x1")]
    [TestCase("@_temp")]
    [TestCase("@a1_b2")]
    [TestCase("@Z9")]
    public void EscapedIdentifiers(string identifier)
    {
        var lexer = new Lexer(identifier);
        var token = lexer.Next();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(token.Kind, Is.EqualTo(SyntaxKind.IdentifierToken));
            Assert.That(token.ContainsDiagnostics, Is.False);
        }

        var identifierValue = token.GetValue<IdentifierData>();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(identifierValue.Value, Is.EqualTo(identifier[1..]));
            Assert.That(identifierValue.Text, Is.EqualTo(identifier));
            Assert.That(identifierValue.ContextualKind, Is.EqualTo(SyntaxKind.IdentifierToken));
            Assert.That(identifierValue.IsEscaped, Is.True);
        }
    }

    [Test]
    [TestCase("file", SyntaxKind.FileKeyword)]
    [TestCase("where", SyntaxKind.WhereKeyword)]
    [TestCase("partial", SyntaxKind.PartialKeyword)]
    [TestCase("take", SyntaxKind.TakeKeyword)]
    public void ContextualKeywordsNeedNotBeEscaped(string identifier, SyntaxKind contextualKind)
    {
        var lexer = new Lexer(identifier);
        var token = lexer.Next();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(token.Kind, Is.EqualTo(SyntaxKind.IdentifierToken));
            Assert.That(token.ContainsDiagnostics, Is.False);
        }

        var identifierValue = token.GetValue<IdentifierData>();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(identifierValue.Value, Is.EqualTo(identifier));
            Assert.That(identifierValue.Text, Is.EqualTo(identifier));
            Assert.That(identifierValue.ContextualKind, Is.EqualTo(contextualKind));
            Assert.That(identifierValue.IsEscaped, Is.False);
        }
    }

    [Test]
    [TestCase("1abc")]
    [TestCase("9")]
    [TestCase("0name")]
    [TestCase("7_var")]
    public void IdentifierStartingWithDigitIsIllFormed(string identifier)
    {
        var lexer = new Lexer(identifier);
        var token = lexer.Next();
        Assert.That(token.Kind, Is.Not.EqualTo(SyntaxKind.IdentifierToken));
    }

    [Test]
    [TestCase("a-b")]
    [TestCase("a$b")]
    [TestCase("a!")]
    [TestCase("name?")]
    [TestCase("x.y")]
    [TestCase("a b")]
    public void IdentifierWithInvalidCharacterIsIllFormed(string identifier)
    {
        var lexer = new Lexer(identifier);
        var token = lexer.Next();
        Assert.That(token.Kind, Is.EqualTo(SyntaxKind.IdentifierToken));

        var identifierValue = token.GetValue<IdentifierData>();
        Assert.That(identifierValue.Value, Is.Not.EqualTo(identifier));
    }

    [Test]
    [TestCase("@1")]
    [TestCase("@9abc")]
    [TestCase("@0name")]
    [TestCase("@7_var")]
    public void EscapedIdentifierCannotStartWithDigit(string identifier)
    {
        var lexer = new Lexer(identifier);
        var token = lexer.Next();
        Assert.That(token.Kind, Is.Not.EqualTo(SyntaxKind.IdentifierToken));
    }

    [Test]
    [TestCase("@@x")]
    [TestCase("@@if")]
    [TestCase("@@get")]
    [TestCase("@@_tmp")]
    [TestCase("@@1")]
    public void MultipleLeadingAtSignsAreIllFormed(string identifier)
    {
        var lexer = new Lexer(identifier);
        var token = lexer.Next();
        Assert.That(token.Kind, Is.Not.EqualTo(SyntaxKind.IdentifierToken));
    }
}
