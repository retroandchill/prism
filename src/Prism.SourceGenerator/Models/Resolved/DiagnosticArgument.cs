// @file SyntaxDiagnosticArgument.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace Prism.SourceGenerator.Models.Resolved;

public sealed class DiagnosticArgument
{
    public string Name { get; }

    public ITypeSymbol Type { get; }

    public DiagnosticInfo Owner { get; }

    internal DiagnosticArgument(string name, ITypeSymbol type, DiagnosticInfo owner)
    {
        Name = name;
        Type = type;
        Owner = owner;
    }
}
