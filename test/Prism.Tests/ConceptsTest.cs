// @file ConceptsTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.BoundTree.Symbols;
using Prism.Compiler;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using Prism.Tests.Helpers;

namespace Prism.Tests;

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
    public void TestImplementingMemberLookup()
    {
        var tree = SyntaxTree.Parse(
            """
            extern func print(msg: str&) {}

            concept Animal {
                func speak();
            }

            class Dog : Animal {
                func speak() {
                    print("Woof!");
                }
            }

            class Cat : Animal {
                func speak() {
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

        var animalSpeak = animal.GetMembers<FunctionSymbol>("speak").FirstOrDefault()!;
        Assert.That(animalSpeak, Is.Not.Null);

        var dogSpeak = dog.FindImplementingMember(animalSpeak);
        var catSpeak = cat.FindImplementingMember(animalSpeak);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(dogSpeak, Is.Not.Null);
            Assert.That(catSpeak, Is.Not.Null);
        }
    }

    [Test]
    public void TestConstraintTypes()
    {
        var tree = SyntaxTree.Parse(
            """
            concept Animal {
                func speak();
            }

            func request_speak<T>(animal: T) where T : Animal {
                animal.speak();
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var animal = compilation.GlobalNamespace.GetMembers<NamedTypeSymbol>("Animal").FirstOrDefault();
        var requestSpeak = compilation.GlobalNamespace.GetMembers<FunctionSymbol>("request_speak").FirstOrDefault();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(animal, Is.Not.Null);
            Assert.That(requestSpeak, Is.Not.Null);
        }

        Assert.That(requestSpeak.GenericParameters, Has.Length.EqualTo(1));
        Assert.That(requestSpeak.GenericParameters[0].Value, Is.InstanceOf<TypeParameterSymbol>());

        var typeParam = (TypeParameterSymbol)requestSpeak.GenericParameters[0].Value;
        Assert.That(typeParam, Is.Not.Null);

        Assert.That(typeParam.ConstraintTypes, Has.Length.EqualTo(1));
        Assert.That(typeParam.ConstraintTypes[0], Is.EqualTo(animal));

        var body = requestSpeak.GetBoundBody();
        Assert.That(body.Diagnostics, Is.Empty);
    }
}
