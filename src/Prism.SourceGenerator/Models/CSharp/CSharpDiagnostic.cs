// @file CSharpDiagnostic.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.SourceGenerator.Models.Spec;

namespace Prism.SourceGenerator.Models.CSharp;

public sealed class CSharpDiagnostic
{
    public string CSharpName { get; }

    public string Title { get; }

    public int Value { get; }

    public CSharpDiagnosticCategory Category { get; internal set; } = null!;

    public DiagnosticSeverity Severity { get; }

    public string Format { get; }

    public string Explanation { get; internal set; } = "";

    public string HelpLink { get; internal set; } = "";

    public ImmutableArray<string> Tags { get; internal set; } = [];

    public bool IsOnInfo { get; }

    public ImmutableArray<CSharpDiagnosticArgument> Arguments { get; internal set; } = [];

    public ImmutableArray<CSharpDiagnosticMessagePart> MessageParts { get; internal set; } = [];

    internal CSharpDiagnostic(
        string cSharpName,
        string title,
        int value,
        DiagnosticSeverity severity,
        string format,
        bool isOnInfo
    )
    {
        CSharpName = cSharpName;
        Title = title;
        Value = value;
        Severity = severity;
        Format = format;
        IsOnInfo = isOnInfo;
    }
}
