// @file Diagnostic.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cysharp.Text;
using Prism.Syntax;
using Prism.Text;

namespace Prism.Diagnostics;

public sealed class Diagnostic
{
    internal Diagnostic(DiagnosticInfo info, Location location)
    {
        Info = info;
        Location = location;
    }

    private Diagnostic(DiagnosticInfo info, Location location, ImmutableArray<Location> additionalLocations)
    {
        Info = info;
        Location = location;
        AdditionalLocations = additionalLocations;
    }

    public Diagnostic(DiagnosticDescriptor descriptor, Location location, params ImmutableArray<object?> args)
        : this(new DiagnosticInfo(descriptor, args), location) { }

    public Diagnostic(
        DiagnosticDescriptor descriptor,
        DiagnosticSeverity severity,
        Location location,
        params ImmutableArray<object?> args
    )
        : this(new DiagnosticInfo(descriptor, severity, args), location) { }

    public Diagnostic(
        DiagnosticDescriptor descriptor,
        Location location,
        IEnumerable<Location> additionalLocations,
        params ImmutableArray<object?> args
    )
        : this(new DiagnosticInfo(descriptor, args), location, [.. additionalLocations]) { }

    public Diagnostic(
        DiagnosticDescriptor descriptor,
        Location location,
        ImmutableArray<Location> additionalLocations,
        params ImmutableArray<object?> args
    )
        : this(new DiagnosticInfo(descriptor, args), location, additionalLocations) { }

    public Diagnostic(
        DiagnosticDescriptor descriptor,
        DiagnosticSeverity severity,
        Location location,
        ImmutableArray<Location> additionalLocations,
        params ImmutableArray<object?> args
    )
        : this(new DiagnosticInfo(descriptor, severity, args), location, additionalLocations) { }

    internal DiagnosticInfo Info { get; }

    public Location Location { get; }

    public ImmutableArray<Location> AdditionalLocations { get; } = [];

    public DiagnosticDescriptor Descriptor => Info.Descriptor;

    public string Id => Descriptor.Id;

    public string Category => Descriptor.Category;

    public DiagnosticSeverity Severity => Info.Severity;

    public string GetMessage() => Info.GetMessage();

    internal bool HasIntersectingLocation(SyntaxTree tree, TextSpan? filterSpanWithinTree = null)
    {
        if (IsLocationWithinSpan(Location, tree, filterSpanWithinTree))
        {
            return true;
        }

        foreach (var location in AdditionalLocations)
        {
            if (IsLocationWithinSpan(location, tree, filterSpanWithinTree))
            {
                return true;
            }
        }

        return false;

        static bool IsLocationWithinSpan(Location location, SyntaxTree tree, TextSpan? filterSpan)
        {
            if (location is not SourceLocation(var targetTree, var sourceSpan) || targetTree != tree)
                return false;

            return filterSpan is null || filterSpan.Value.IntersectsWith(sourceSpan);
        }
    }

    public override string ToString()
    {
        using var builder = ZString.CreateStringBuilder();
        builder.Append(Severity);
        builder.Append(": ");
        switch (Location)
        {
            case NoLocation:
                // Don't print anything
                break;
            case SourceLocation sourceLocation:
                builder.Append(sourceLocation.PositionSpan.FilePath);
                builder.Append(" (");
                builder.Append(sourceLocation.PositionSpan.StartLinePosition);
                builder.Append("): ");
                break;
            default:
                throw new InvalidOperationException("Unknown location type");
        }

        builder.Append(GetMessage());
        return builder.ToString();
    }
}
