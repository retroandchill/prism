// @file PunctuationTests.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections;
using Prism.Syntax;
using Prism.Syntax.Parser;

namespace Prism.Tests.Requirements.LexicalStructure;

public class PunctuationTests
{
    private static IEnumerable PrimitiveTokens()
    {
        for (var punc = SyntaxKind.PunctuationStart; punc <= SyntaxKind.PunctuationEnd; punc++)
        {
            if (punc.IsCompoundOperator)
                continue;

            yield return TestCaseData.Create(punc.DisplayText, punc);
        }
    }

    [Test]
    [TestCaseSource(nameof(PrimitiveTokens))]
    public void TestPunctuations(string input, SyntaxKind kind)
    {
        var lexer = new Lexer(input);
        var tokens = lexer.Next();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(tokens.Kind, Is.EqualTo(kind));
            Assert.That(tokens.Text, Is.EqualTo(input));
            Assert.That(tokens.ContainsDiagnostics, Is.False);
        }
    }
}
