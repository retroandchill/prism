// @file DiagnosticCategory.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Prism.SourceGenerator.Models.Resolved;

public sealed class DiagnosticCategory
{
    public string Name { get; }

    public string Prefix { get; }

    private readonly List<DiagnosticInfo> _diagnostics = [];
    public IReadOnlyList<DiagnosticInfo> Diagnostics => _diagnostics;

    internal DiagnosticCategory(string name, string prefix)
    {
        Name = name;
        Prefix = prefix;
    }

    internal void AddDiagnostic(DiagnosticInfo diagnostic)
    {
        _diagnostics.Add(diagnostic);
    }
}
