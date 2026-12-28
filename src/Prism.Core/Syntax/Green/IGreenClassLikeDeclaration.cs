// @file IGreenClassLikeDeclaration.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Syntax.Green;

internal interface IGreenClassLikeDeclaration<out T>
    where T : GreenTypeDeclaration, IGreenClassLikeDeclaration<T>
{
    static abstract T Create(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers,
        GreenToken keyword,
        GreenToken identifier,
        GreenGenericParameterList? genericParameters,
        GreenBaseList? baseList,
        GreenConstraintList? constraints,
        GreenToken? openBrace,
        GreenSyntaxList<GreenDeclaration> members,
        GreenToken? closeBrace,
        GreenToken? semicolon
    );
}

internal partial class GreenClassDeclaration : IGreenClassLikeDeclaration<GreenClassDeclaration>
{
    public static GreenClassDeclaration Create(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers,
        GreenToken keyword,
        GreenToken identifier,
        GreenGenericParameterList? genericParameters,
        GreenBaseList? baseList,
        GreenConstraintList? constraints,
        GreenToken? openBrace,
        GreenSyntaxList<GreenDeclaration> members,
        GreenToken? closeBrace,
        GreenToken? semicolon
    )
    {
        return new GreenClassDeclaration(
            attributes,
            modifiers,
            keyword,
            identifier,
            genericParameters,
            baseList,
            constraints,
            openBrace,
            members,
            closeBrace,
            semicolon
        );
    }
}

internal partial class GreenConceptDeclaration : IGreenClassLikeDeclaration<GreenConceptDeclaration>
{
    public static GreenConceptDeclaration Create(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers,
        GreenToken keyword,
        GreenToken identifier,
        GreenGenericParameterList? genericParameters,
        GreenBaseList? baseList,
        GreenConstraintList? constraints,
        GreenToken? openBrace,
        GreenSyntaxList<GreenDeclaration> members,
        GreenToken? closeBrace,
        GreenToken? semicolon
    )
    {
        return new GreenConceptDeclaration(
            attributes,
            modifiers,
            keyword,
            identifier,
            genericParameters,
            baseList,
            constraints,
            openBrace,
            members,
            closeBrace,
            semicolon
        );
    }
}
