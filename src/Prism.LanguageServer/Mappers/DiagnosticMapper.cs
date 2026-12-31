// @file DiagnosticMapper.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using PrismDiagnostic = Prism.Diagnostics.Diagnostic;
using PrismSeverity = Prism.Diagnostics.DiagnosticSeverity;
using Range = OmniSharp.Extensions.LanguageServer.Protocol.Models.Range;

namespace Prism.LanguageServer.Mappers;

public static class DiagnosticMapper
{
    public static Diagnostic? Map(PrismDiagnostic diagnostic)
    {
        if (diagnostic.Location is not SourceLocation { PositionSpan: var span })
            return null;

        return new Diagnostic
        {
            Severity = MapSeverity(diagnostic.Severity),
            Code = diagnostic.Id,
            Source = "prism",
            Message = diagnostic.GetMessage(),
            Range = new Range(
                new Position(span.StartLinePosition.Line, span.StartLinePosition.Column),
                new Position(span.EndLinePosition.Line, span.EndLinePosition.Column)
            ),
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
}
