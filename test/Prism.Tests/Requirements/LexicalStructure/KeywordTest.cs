// @file KeywordTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Collections.Immutable;
using System.Globalization;
using Cysharp.Text;
using Prism.Syntax;
using Prism.Tests.Helpers;

namespace Prism.Tests.Requirements.LexicalStructure;

public class KeywordTest
{
    private static IEnumerable<TestCaseData<string, SyntaxKind>> GetKeywords()
    {
        for (var keyword = SyntaxKind.KeywordStart; keyword <= SyntaxKind.KeywordEnd; keyword++)
        {
            if (keyword.IsContextual)
                continue;

            yield return new TestCaseData<string, SyntaxKind>(keyword.DisplayText, keyword);
        }
    }

    private static IEnumerable<TestCaseData<string, SyntaxKind>> GetContextualKeywords()
    {
        for (var keyword = SyntaxKind.KeywordStart; keyword <= SyntaxKind.KeywordEnd; keyword++)
        {
            if (!keyword.IsContextual)
                continue;

            yield return new TestCaseData<string, SyntaxKind>(keyword.DisplayText, keyword);
        }
    }

    private static IEnumerable<TestCaseData<string>> GetCaseSwappedKeywords()
    {
        for (var keyword = SyntaxKind.KeywordStart; keyword <= SyntaxKind.KeywordEnd; keyword++)
        {
            var baseText = keyword.DisplayText;
            var swappedText = char.IsUpper(baseText[0])
                ? $"{char.ToLowerInvariant(baseText[0])}{baseText.AsSpan()[1..]}"
                : $"{char.ToUpperInvariant(baseText[0])}{baseText.AsSpan()[1..]}";
            yield return new TestCaseData<string>(swappedText);
        }
    }

    [Test]
    [TestCaseSource(nameof(GetKeywords))]
    [TestsRequirements("LEX-KEY-001", "LEX-KEY-002")]
    public void ReservedWordsAreRecognizedAsKeywords(string keyword, SyntaxKind kind)
    {
        var tokens = LexerHelpers.LexAll(keyword).Select(x => x.Kind).ToImmutableArray();
        Assert.That(tokens, Is.EquivalentTo([kind, SyntaxKind.EofToken]));
    }

    [Test]
    [TestCaseSource(nameof(GetCaseSwappedKeywords))]
    [TestsRequirements("LEX-KEY-003")]
    public void KeywordsAreCaseSensitive(string keyword)
    {
        var tokens = LexerHelpers.LexAll(keyword);
        Assert.That(tokens, Has.Count.EqualTo(2));

        var kinds = tokens.Select(x => x.Kind).ToImmutableArray();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(kinds, Is.EquivalentTo([SyntaxKind.IdentifierToken, SyntaxKind.EofToken]));

            Assert.That(tokens[0].Kind, Is.EqualTo(SyntaxKind.IdentifierToken));
            Assert.That(tokens[0].ContextualKind, Is.EqualTo(SyntaxKind.IdentifierToken));
        }

        var identifierData = tokens[0].TryGetValue<IdentifierData>();
        Assert.That(identifierData, Is.Not.Null);
        Assert.That(identifierData.Value.IsEscaped, Is.False);
    }

    [Test]
    [TestCaseSource(nameof(GetContextualKeywords))]
    [TestsRequirements("LEX-CKEY-003")]
    public void ContextualKeywordsAreNotGloballyReserved(string keyword, SyntaxKind kind)
    {
        var tokens = LexerHelpers.LexAll(keyword);
        Assert.That(tokens, Has.Count.EqualTo(2));

        var kinds = tokens.Select(x => x.Kind).ToImmutableArray();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(kinds, Is.EquivalentTo([SyntaxKind.IdentifierToken, SyntaxKind.EofToken]));

            Assert.That(tokens[0].Kind, Is.EqualTo(SyntaxKind.IdentifierToken));
            Assert.That(tokens[0].ContextualKind, Is.EqualTo(kind));
        }

        var identifierData = tokens[0].TryGetValue<IdentifierData>();
        Assert.That(identifierData, Is.Not.Null);
        Assert.That(identifierData.Value.IsEscaped, Is.False);
    }
}
