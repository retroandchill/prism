// @file CodegenDiagnostics.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Diagnostics;

namespace Prism.Codegen;

[DiagnosticCategory("Declarations", Prefix = "DECL")]
internal static partial class CodegenDiagnostics
{
    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Info,
        MessageFormat = "An external diagnostic occurred: {Message}"
    )]
    private static partial Diagnostic CreateExternalDiagnostic(Location location, string message);
}
