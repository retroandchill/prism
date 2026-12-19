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
using ZLinq;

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

    public static Compilation CreateCompilation(CompilationContext context, params ReadOnlySpan<string> sources)
    {
        Assert.That(sources.Length, Is.GreaterThan(0));
        var trees = sources.AsValueEnumerable().Select(SyntaxTree.Parse).ToImmutableArray();
        const string assemblyName = "test";
        return Compilation.Create(context, assemblyName, trees, TestReferences, settings: Settings);
    }
}
