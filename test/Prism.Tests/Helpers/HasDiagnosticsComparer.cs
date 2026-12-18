using System.Collections.Immutable;
using NUnit.Framework.Constraints;
using Prism.Compiler;
using Prism.Syntax;

namespace Prism.Tests.Helpers;

public sealed class HasDiagnosticsComparer(ImmutableArray<DiagnosticFinding> expectedFindings) : Constraint
{
    private readonly CollectionEquivalentConstraint _constraint = new(expectedFindings);

    public override string Description => "Checks if a given compilation or syntax tree has specific diagnostics";

    public override ConstraintResult ApplyTo<TActual>(TActual actual)
    {
        var diagnostics = actual switch
        {
            Compilation compilation => compilation.GetDiagnostics(),
            SyntaxTree syntaxTree => [.. syntaxTree.GetDiagnostics()],
            _ => throw new ArgumentException("Actual must be either a Compilation or a SyntaxTree", nameof(actual)),
        };

        var actualFindings = diagnostics
            .GroupBy(d => d.Id)
            .Select(g => new DiagnosticFinding(g.Key, g.Count()))
            .ToImmutableArray();

        return _constraint.ApplyTo(actualFindings);
    }
}

public static class HasDiagnosticsExtensions
{
    extension(Has)
    {
        public static HasDiagnosticsComparer Diagnostics(params ImmutableArray<DiagnosticFinding> expectedFindings)
        {
            return new HasDiagnosticsComparer(expectedFindings);
        }
    }
}
