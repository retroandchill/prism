// @file EntryPointDiagnostics.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Diagnostics;

[DiagnosticCategory("EntryPoints", Prefix = "ENTRY")]
internal static partial class EntryPointDiagnostics
{
    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "No entry point defined")]
    private static partial Diagnostic CreateNoEntryPointDefined(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Ambiguous entry point, could be any of: {Functions}"
    )]
    private static partial Diagnostic CreateAmbiguousEntryPoint(
        Location location,
        ImmutableArray<FunctionSymbol> functions
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Warning,
        MessageFormat = "Return type {Type} will make function {Function} not usable as an entry point"
    )]
    private static partial Diagnostic CreateInvalidEntryPointReturnType(
        Location location,
        TypeSymbol type,
        FunctionSymbol function
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Warning,
        MessageFormat = "Parameters ({Types}) will make function {Function} not usable as an entry point"
    )]
    private static partial Diagnostic CreateInvalidEntryPointParameters(
        Location location,
        ImmutableArray<TypeSymbol> types,
        FunctionSymbol function
    );
}
