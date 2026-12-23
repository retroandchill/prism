// @file DestructibilityTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Compiler;
using Prism.Semantic.Symbols;
using Prism.Tests.Helpers;

namespace Prism.Tests.ObjectLifecycle;

public class DestructibilityTest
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
    public void EmptyTypesAreTrivial()
    {
        var compilation = TestHelpers.CreateCompilation(_context, "public partial class Foo;");

        var allTypes = compilation.GlobalNamespace.GetMembers<NamedTypeSymbol>();
        Assert.That(allTypes, Has.Length.EqualTo(1));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(allTypes[0].Name, Is.EqualTo("Foo"));
            Assert.That(compilation, Has.Diagnostics());
        }

        Assert.That(allTypes[0].IsTriviallyDestructible, Is.True);
    }

    [Test]
    public void TypeWithTrivialMembersAreTrivial()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial class Foo {
                public bar: i32 { get; set; }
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

        Assert.That(allTypes[0].IsTriviallyDestructible, Is.True);
    }

    [Test]
    public void TypeWithReferenceMembersAreTrivial()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial class Foo {
                public bar: i32& { get; set; }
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

        Assert.That(allTypes[0].IsTriviallyDestructible, Is.True);
    }

    [Test]
    public void TypeWithTrivialArrayMembersAreTrivial()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial class Foo {
                public bar: i32[4] { get; set; }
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

        Assert.That(allTypes[0].IsTriviallyDestructible, Is.True);
    }

    [Test]
    public void TypeWithTrivialNullableMembersAreTrivial()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial class Foo {
                public bar: i32? { get; set; }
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

        Assert.That(allTypes[0].IsTriviallyDestructible, Is.True);
    }

    [Test]
    public void TypeWithDefaultedDestructorIsTrivial()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial class Foo {
                public destructor = default;

                public bar: i32& { get; set; }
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

        Assert.That(allTypes[0].IsTriviallyDestructible, Is.True);
    }

    [Test]
    public void TypeWithNonDefaultedDestructorIsNotTrivial()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public partial class Foo {
                public destructor { }

                public bar: i32& { get; set; }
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

        Assert.That(allTypes[0].IsTriviallyDestructible, Is.False);
    }
}
