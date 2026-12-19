// @file DiagnosticDescriptorAttributeInfo.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Diagnostics;
using Prism.SourceGenerator.Models.Spec;
using Retro.SourceGeneratorUtilities.Utilities.Attributes;

namespace Prism.SourceGenerator.Models.Attributes;

[AttributeInfoType<DiagnosticDescriptorAttribute>]
public sealed record DiagnosticDescriptorAttributeInfo
{
    public string? Title { get; init; }

    public string Explanation { get; init; } = "";

    public string HelpLink { get; init; } = "";

    public required string MessageFormat { get; init; }

    public required DiagnosticSeverity DefaultSeverity { get; init; }

    public string[] Tags { get; init; } = [];
}

[AttributeInfoType<DiagnosticCategoryAttribute>]
public readonly record struct DiagnosticCategoryAttributeInfo(string Name)
{
    public required string Prefix { get; init; }
}
