// @file LexerHelpers.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Syntax;
using Prism.Syntax.Green;
using Prism.Syntax.Parser;

namespace Prism.Tests.Helpers;

internal static class LexerHelpers
{
    public static List<GreenToken> LexAll(string source)
    {
        var lexer = new Lexer(source);
        var tokens = new List<GreenToken>();
        while (true)
        {
            var token = lexer.Next();
            tokens.Add(token);
            if (token.Kind == SyntaxKind.EofToken)
                break;
        }

        return tokens;
    }
}
