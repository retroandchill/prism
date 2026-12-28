// @file SyntaxDiagnostics.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Diagnostics;

namespace Prism.Syntax;

[DiagnosticCategory("Syntax", Prefix = "SYN")]
internal static partial class SyntaxDiagnostics
{
    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Expected EOF")]
    private static partial DiagnosticInfo CreateExpectedEOF();

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Digit separator cannot be used in a position where it is not separating digits"
    )]
    private static partial DiagnosticInfo CreateTrailingDigitSeparator();

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Invalid floating point literal")]
    private static partial DiagnosticInfo CreateInvalidFloatLiteral();

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Expected {Token}")]
    private static partial DiagnosticInfo CreateUnexpectedToken(string token);

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Unexpected end of file")]
    private static partial DiagnosticInfo CreateUnexpectedEOF();

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Unexpected escape sequence")]
    private static partial DiagnosticInfo CreateUnexpectedEscape();

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Unterminated string literal")]
    private static partial DiagnosticInfo CreateUnterminatedStringLiteral();

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Unterminated character literal")]
    private static partial DiagnosticInfo CreateUnterminatedCharacterLiteral();

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "The supplied character does not fit in the character encoding"
    )]
    private static partial DiagnosticInfo CreateDoesNotFitInCharacterEncoding();

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Unterminated block comment")]
    private static partial DiagnosticInfo CreateUnterminatedBlockComment();

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Using directives must be the first member in a namespace"
    )]
    private static partial DiagnosticInfo CreateUsingAfterElements();

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Unexpected accessor declarator, expected get/set/take"
    )]
    private static partial DiagnosticInfo CreateGetSetTakeExpected();

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Generic enum declaration is not allowed"
    )]
    private static partial DiagnosticInfo CreateGenericEnumDeclaration();

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Invalid member declaration: {Text}"
    )]
    private static partial DiagnosticInfo CreateInvalidMemberDeclaration(string text);
}
