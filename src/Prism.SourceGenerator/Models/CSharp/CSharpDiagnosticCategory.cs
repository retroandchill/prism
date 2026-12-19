// @file CSharpDiagnosticCategory.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.SourceGenerator.Models.CSharp;

public sealed class CSharpDiagnosticCategory
{
    public string Name { get; }

    public string Prefix { get; }

    public string CSharpName { get; }

    public string DisplayName { get; }

    public ImmutableArray<CSharpDiagnostic> Diagnostics { get; internal set; } = [];

    internal CSharpDiagnosticCategory(string name, string cSharpName, string prefix, string displayName)
    {
        Name = name;
        CSharpName = cSharpName;
        Prefix = prefix;
        DisplayName = displayName;
    }
}
