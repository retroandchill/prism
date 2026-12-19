// @file Diagnostic.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.SourceGenerator.Models.Spec;

namespace Prism.SourceGenerator.Models.Resolved;

public sealed class DiagnosticInfo
{
    public string Name { get; }

    public int Value { get; }

    public string Title { get; }

    public DiagnosticCategory Category { get; }

    public DiagnosticSeverity Severity { get; }

    public string Format { get; }

    public string Explanation { get; }

    public string HelpLink { get; }

    public bool IsOnInfo { get; set; }

    private readonly List<DiagnosticArgument> _arguments = [];
    public IReadOnlyList<DiagnosticArgument> Arguments => _arguments;

    private readonly List<DiagnosticMessagePart> _messageParts = [];
    public IReadOnlyList<DiagnosticMessagePart> MessageParts => _messageParts;

    public ImmutableArray<string> Tags { get; }

    internal DiagnosticInfo(
        string name,
        int value,
        string title,
        DiagnosticCategory category,
        DiagnosticSeverity severity,
        string format,
        string explanation,
        string helpLink,
        ImmutableArray<string> tags
    )
    {
        Name = name;
        Value = value;
        Title = title;
        Category = category;
        Severity = severity;
        Format = format;
        Explanation = explanation;
        HelpLink = helpLink;
        Tags = tags;
    }

    internal void AddArgument(DiagnosticArgument argument)
    {
        _arguments.Add(argument);
    }

    internal void AddMessagePart(DiagnosticMessagePart messagePart)
    {
        _messageParts.Add(messagePart);
    }
}
