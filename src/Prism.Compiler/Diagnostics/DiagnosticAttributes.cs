// @file DiagnosticDescriptorAttribute.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

#if PRISM_GENERATOR
using Prism.SourceGenerator.Models.Spec;
#endif

namespace Prism.Diagnostics;

[AttributeUsage(AttributeTargets.Method)]
public sealed class DiagnosticDescriptorAttribute : Attribute
{
    public string? Title { get; init; }

    public string Explanation { get; init; } = "";

    public string HelpLink { get; init; } = "";

    public required string MessageFormat { get; init; }

    public required DiagnosticSeverity DefaultSeverity { get; init; }

    public string[] Tags { get; init; } = [];
}

[AttributeUsage(AttributeTargets.Class)]
public sealed class DiagnosticCategoryAttribute(string name) : Attribute
{
    public required string Prefix { get; init; }
}
