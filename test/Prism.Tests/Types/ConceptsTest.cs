// @file ConceptsTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Compiler;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using Prism.Tests.Helpers;

namespace Prism.Tests.Types;

public class ConceptsTest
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
    public void ImplementingMemberLookup()
    {
        var tree = SyntaxTree.Parse(
            """
            extern func print(msg: str&) {}

            concept Animal {
                cuteness: i32 { get; }
                func speak();
            }

            class Dog : Animal {
                public cuteness: i32 => 100;

                public func speak() {
                    print("Woof!");
                }
            }

            class Cat : Animal {
                public cuteness: i32 => 80;

                public func speak() {
                    print("Meow!");
                }
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var animal = compilation.GlobalNamespace.GetMembers<NamedTypeSymbol>("Animal").FirstOrDefault();
        var dog = compilation.GlobalNamespace.GetMembers<NamedTypeSymbol>("Dog").FirstOrDefault();
        var cat = compilation.GlobalNamespace.GetMembers<NamedTypeSymbol>("Cat").FirstOrDefault();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(animal, Is.Not.Null);
            Assert.That(dog, Is.Not.Null);
            Assert.That(cat, Is.Not.Null);
        }

        var animalCuteness = animal.GetMembers<PropertySymbol>("cuteness").FirstOrDefault()!;
        var animalSpeak = animal.GetMembers<FunctionSymbol>("speak").FirstOrDefault()!;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(animalCuteness, Is.Not.Null);
            Assert.That(animalSpeak, Is.Not.Null);
        }

        var dogCuteness = dog.FindImplementingMember(animalCuteness);
        var catCuteness = cat.FindImplementingMember(animalCuteness);
        var dogSpeak = dog.FindImplementingMember(animalSpeak);
        var catSpeak = cat.FindImplementingMember(animalSpeak);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(dogSpeak, Is.Not.Null);
            Assert.That(catSpeak, Is.Not.Null);
            Assert.That(dogCuteness, Is.Not.Null);
            Assert.That(catCuteness, Is.Not.Null);
        }
    }

    [Test]
    public void MissingMethodResultsInDiagnostic()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public concept Animal {
                func speak();
            }

            public class Dog : Animal {

            }
            """
        );

        Assert.That(compilation, Has.Diagnostics(new DiagnosticFinding("MissingMember", 1)));
    }

    [Test]
    public void MissingPropertyResultsInDiagnostic()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public concept Animal {
                cuteness: i32 { get; set; }
            }

            public class Dog : Animal {

            }
            """
        );

        Assert.That(compilation, Has.Diagnostics(new DiagnosticFinding("MissingMember", 1)));
    }

    [Test]
    public void MissingGetterResultsInDiagnostic()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public concept Animal {
                cuteness: i32 { get; set; }
            }

            public class Dog : Animal {
                public cuteness: i32 { set; }
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics(new DiagnosticFinding("MissingGetter", 1)));
    }

    [Test]
    public void MissingSetterResultsInDiagnostic()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public concept Animal {
                cuteness: i32 { get; set; }
            }

            public class Dog : Animal {
                public cuteness: i32 { get; }
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics(new DiagnosticFinding("MissingSetter", 1)));
    }

    [Test]
    public void ImplicitImplementationsMustBePublic()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public concept Animal {
                cuteness: i32 { get; }
                func speak();
            }

            public class Dog : Animal {
                private cuteness: i32 { get; }
                private func speak() {

                }
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics(new DiagnosticFinding("ImplicitImplementationsMustBePublic", 2)));
    }

    [Test]
    public void CannotHaveAccessGatedAccessors()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public concept Foo {
                prop1: i32 { get; set; }
                prop2: i32 { get; set; }
            }

            public class Bar : Foo {
                public prop1: i32 { get; private set; }
                public prop2: i32 { private get; set; }
            }
            """
        );

        Assert.That(
            compilation,
            Has.Diagnostics(new DiagnosticFinding("ImplicitImplementationsAccessorsMustBePublic", 2))
        );
    }

    [Test]
    public void BindsStaticMethodsCorrectly()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public concept Foo {
                static func create() { }
            }

            public class Bar : Foo {
                public static func create() {

                }
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics());
    }

    [Test]
    public void StaticInstanceMismatch()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public concept Foo {
                static prop1: i32 { get; }
                prop2: i32 { get; }

                static func create() { }
                func non_static() { }
            }

            public class Bar : Foo {
                public prop1: i32 { get; }
                public static prop2: i32 { get; }

                public func create() {

                }

                public static func non_static() { }
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics(new DiagnosticFinding("MissingMember", 4)));
    }

    [Test]
    public void TypeMismatches()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public concept Foo {
                p: f32 { get; }
                func f(): i32;
            }

            public class Bar : Foo {
                public p: i32 { get; }

                public func f(): f32 {
                    return 0;
                }
            }
            """
        );

        Assert.That(
            compilation,
            Has.Diagnostics(
                new DiagnosticFinding("ReturnTypeMismatch", 1),
                new DiagnosticFinding("PropertyTypeMismatch", 1)
            )
        );
    }
}
