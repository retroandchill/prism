// @file TextHelpers.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using JetBrains.Annotations;
using Prism.Compiler;
using Prism.Compiler.Host;
using Prism.Configuration;
using Prism.Syntax;

namespace Prism.Tests.Helpers;

[UsedImplicitly]
public readonly record struct DiagnosticFinding(string Name, int Count);

internal static class TestHelpers
{
    private static readonly CompilationSettings Settings = new() { OutputKind = OutputKind.StaticLibrary };

    public static readonly ImmutableArray<MetadataReference> TestReferences = [new UnresolvedReference("prism-std")];

    extension(CompilationContext)
    {
        public static CompilationContext CreateTestContext()
        {
            return CompilationContext
                .CreateBuilder()
                .UseReferenceResolver<TestReferenceResolver>()
                .UseAssemblyLoader<TestAssemblyLoader>()
                .Build();
        }
    }

    public static Compilation CreateSingleFileCompilation(string source, CompilationContext context)
    {
        var tree = SyntaxTree.Parse(source);
        const string assemblyName = "test";
        return Compilation.Create(context, assemblyName, [tree], TestReferences, settings: Settings);
    }

    public static void CheckDiagnostics(
        this Compilation compilation,
        params ImmutableArray<DiagnosticFinding> expectedFindings
    )
    {
        var diagnostics = compilation.GetDiagnostics();
        var actualFindings = diagnostics
            .GroupBy(d => d.Id)
            .Select(g => new DiagnosticFinding(g.Key, g.Count()))
            .ToImmutableArray();

        Assert.That(actualFindings, Is.EquivalentTo(expectedFindings));
    }
}
