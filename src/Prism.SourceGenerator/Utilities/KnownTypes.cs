// @file KnownTypes.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.SourceGenerator.Utilities;

public static class KnownTypes
{
    private const string DiagnosticsNamespace = "Prism.Diagnostics";

    public const string DiagnosticInfo = $"{DiagnosticsNamespace}.DiagnosticInfo";
    public const string Diagnostic = $"{DiagnosticsNamespace}.Diagnostic";
    public const string DiagnosticDescriptor = $"{DiagnosticsNamespace}.DiagnosticDescriptor";
    public const string DiagnosticSeverity = $"{DiagnosticsNamespace}.DiagnosticSeverity";

    public const string Location = "Prism.Location";
}
