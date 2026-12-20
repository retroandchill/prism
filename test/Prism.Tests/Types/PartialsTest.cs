// @file PartialsTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Compiler;
using Prism.Semantic.Symbols;
using Prism.Tests.Helpers;

namespace Prism.Tests.Types;

public class PartialsTest
{
    private CompilationContext _context;

    [SetUp]
    public void CreateContext()
    {
        _context = CompilationContext.CreateTestContext();
    }

    [TearDown]
    public void DisposeContext()
    {
        _context.Dispose();
    }

    [Test]
    public void PartialDeclarationsAreSeenAsOneType()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial class Foo
            {
                public Bar: i32 { get; set; }
            }
            public partial class Foo
            {
                public Baz: i32 { get; set; }
            }
            """
        );

        var allTypes = compilation.GlobalNamespace.GetMembers<NamedTypeSymbol>();
        Assert.That(allTypes, Has.Length.EqualTo(1));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(allTypes[0].Name, Is.EqualTo("Foo"));
            Assert.That(compilation, Has.Diagnostics());
        }
    }

    [Test]
    public void AccessibilityOnlyOnOne()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial class Foo
            {
                public Bar: i32 { get; set; }
            }
            partial class Foo
            {
                public Baz: i32 { get; set; }
            }
            """
        );

        var allTypes = compilation.GlobalNamespace.GetMembers<NamedTypeSymbol>();
        Assert.That(allTypes, Has.Length.EqualTo(1));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(allTypes[0].Name, Is.EqualTo("Foo"));
            Assert.That(allTypes[0].DeclaredVisibility, Is.EqualTo(DeclaredVisibility.Public));
            Assert.That(compilation, Has.Diagnostics());
        }
    }

    [Test]
    public void MismatchedAccessibility()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial class Foo
            {
                public Bar: i32 { get; set; }
            }
            internal partial class Foo
            {
                public Baz: i32 { get; set; }
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics(new DiagnosticFinding("DifferentAccessibility", 1)));
    }

    [Test]
    public void PartialEnumWithSplitOrdinalList()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial enum Foo
            {
                Bar = 0,
                Baz = 1,
            }
            public partial enum Foo
            {
                FooBar = 2
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics());
    }

    [Test]
    public void PartialEnumWithSplitOrdinalListWithoutValues()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial enum Foo
            {
                Bar,
                Baz,
            }
            public partial enum Foo
            {
                FooBar
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics(new DiagnosticFinding("PartialEnumOrdinalMustBeExplicit", 1)));
    }

    [Test]
    public void PartialEnumWithOrdinalsOnOne()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial enum Foo
            {
                Bar,
                Baz
            }
            public partial enum Foo
            {
                ;

                public const FooBar: i32 = 2;
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics());
    }
}
