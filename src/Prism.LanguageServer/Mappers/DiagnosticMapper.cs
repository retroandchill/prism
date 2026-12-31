// @file DiagnosticMapper.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using Prism.Text;
using PrismDiagnostic = Prism.Diagnostics.Diagnostic;
using PrismSeverity = Prism.Diagnostics.DiagnosticSeverity;
using Range = OmniSharp.Extensions.LanguageServer.Protocol.Models.Range;

namespace Prism.LanguageServer.Mappers;

public static class DiagnosticMapper
{
    public static Diagnostic? Map(PrismDiagnostic diagnostic)
    {
        if (diagnostic.Location is not SourceLocation({ Text: { } text }, var span))
            return null;

        return new Diagnostic
        {
            Severity = MapSeverity(diagnostic.Severity),
            Code = diagnostic.Id,
            Source = "prism",
            Message = diagnostic.GetMessage(),
            Range = MapRange(text, span),
        };
    }

    private static DiagnosticSeverity MapSeverity(PrismSeverity severity)
    {
        return severity switch
        {
            PrismSeverity.Error => DiagnosticSeverity.Error,
            PrismSeverity.Warning => DiagnosticSeverity.Warning,
            PrismSeverity.Info => DiagnosticSeverity.Information,
            PrismSeverity.Hint => DiagnosticSeverity.Hint,
            _ => DiagnosticSeverity.Error,
        };
    }

    private static TextSpan NormalizeSpan(SourceText text, TextSpan span)
    {
        if (!span.IsEmpty)
            return span;

        if (span.Start > 0)
        {
            var previousCharSpan = new TextSpan(span.Start - 1, 1);
            var previousChar = text.Slice(previousCharSpan);

            if (!previousChar.IsEmpty && previousChar[0] is not '\r' and not '\n')
                return previousCharSpan;
        }

        if (span.Start >= text.Text.Length)
            return span;
        var nextCharSpan = new TextSpan(span.Start, 1);
        var nextChar = text.Slice(nextCharSpan);

        if (!nextChar.IsEmpty && nextChar[0] is not '\r' and not '\n')
            return nextCharSpan;

        return span;
    }

    private static Range MapRange(SourceText text, TextSpan span)
    {
        var normalizedSpan = NormalizeSpan(text, span);

        return new Range(
            MapPosition(text.RawPositionOf(normalizedSpan.Start)),
            MapPosition(text.RawPositionOf(normalizedSpan.End))
        );
    }

    private static Position MapPosition(SourcePosition position)
    {
        return new Position(position.Line - 1, position.Column - 1);
    }
}
