// @file GenericSymbolTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Semantic;
using Prism.Symbols;
using Prism.Syntax;
using Prism.Tests.Helpers;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism.Tests.Generics;

public class GenericSymbolTest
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
    public void GenericFunctionDeclaration()
    {
        var tree = SyntaxTree.Parse(
            """
            public func foo<T, const N: usize>(x: T[N])
            {

            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var members = compilation.Assembly.GlobalNamespace.GetMembers("foo");
        Assert.That(members, Has.Length.EqualTo(1));
        Assert.That(members[0], Is.InstanceOf<FunctionSymbol>());

        var function = (FunctionSymbol)members[0];

        var genericParameters = function.GenericParameters;
        Assert.That(genericParameters, Has.Length.EqualTo(2));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(genericParameters[0].Name, Is.EqualTo("T"));
            Assert.That(genericParameters[0].Ordinal, Is.Zero);
            Assert.That(genericParameters[0].Value, Is.InstanceOf<TypeParameterSymbol>());
            Assert.That(genericParameters[1].Name, Is.EqualTo("N"));
            Assert.That(genericParameters[1].Ordinal, Is.EqualTo(1));
            Assert.That(genericParameters[1].Value, Is.InstanceOf<ConstantParameterSymbol>());
        }

        var typeParam = (TypeParameterSymbol)genericParameters[0].Value;
        var constParam = (ConstantParameterSymbol)genericParameters[1].Value;
        Assert.That(constParam.Type.SpecialType, Is.EqualTo(SpecialType.USize));

        var parameters = function.Parameters;
        Assert.That(parameters, Has.Length.EqualTo(1));

        var param1 = parameters[0];
        Assert.That(param1.Type, Is.InstanceOf<ArrayTypeSymbol>());
        var arrayType = (ArrayTypeSymbol)param1.Type;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(arrayType.ElementType, Is.EqualTo(typeParam));
            Assert.That(arrayType.Size.Value, Is.InstanceOf<ConstantParameterSymbol>());
        }

        var typeArg = compilation.GetSpecialType(SpecialType.I32);
        var integerKind = SpecialType.USize.ToIntegerKind(compilation.PointerWidth);
        ConstantValue sizeArg = IntegerConstant.Create(integerKind, 5);

        var constructedType = function.Construct(typeArg, sizeArg);
        var constructedParameters = constructedType.Parameters;
        var constructedParam = constructedParameters[0];
        Assert.That(constructedParam.Type, Is.InstanceOf<ArrayTypeSymbol>());
        var constructedArray = (ArrayTypeSymbol)constructedParam.Type;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(constructedArray.ElementType, Is.EqualTo(typeArg));
            Assert.That(constructedArray.Size is ulong);
        }
    }

    [Test]
    public void GenericClassDeclaration()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public class Foo<T>
            {
                public Bar: T { get; set; }
            }
            """
        );

        var allTypes = compilation.GlobalNamespace.GetMembers<NamedTypeSymbol>();
        Assert.That(allTypes, Has.Length.EqualTo(1));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(allTypes[0].Name, Is.EqualTo("Foo"));
            Assert.That(allTypes[0].IsGeneric, Is.True);
            Assert.That(allTypes[0].GenericParameters, Has.Length.EqualTo(1));
            Assert.That(allTypes[0].Properties, Has.Length.EqualTo(1));
        }

        var param1 = allTypes[0].GenericParameters[0];
        if (param1 is not TypeParameterSymbol typeParam)
        {
            Assert.Fail("Expected type parameter symbol");
            return;
        }

        var property1 = allTypes[0].Properties[0];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(typeParam.Name, Is.EqualTo("T"));
            Assert.That(property1.Type, Is.EqualTo(typeParam));
            Assert.That(compilation, Has.Diagnostics());
        }

        var typeArg = compilation.GetSpecialType(SpecialType.I32);
        var constructedType = allTypes[0].Construct(typeArg);
        var constructedProperties = constructedType.Properties;
        Assert.That(constructedProperties, Has.Length.EqualTo(1));
        Assert.That(constructedProperties[0].Type, Is.EqualTo(typeArg));
    }

    [Test]
    public void UsingGenericTypes()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public class Foo<T>
            {
                public constructor(arg: T) {
                    Bar = arg;
                }

                public Bar: T { get; set; }
            }

            public func make_foo<T>(arg: T): Foo<T> {
                return Foo<T>(arg);
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics());
    }

    [Test]
    public void GenericTypeScopeResolution()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public class Foo<T>
            {
                public static func bar() {
                }
            }

            public func baz() {
                Foo<i32>::bar();
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics());
    }

    [Test]
    public void GenericTypeWithinGenerics()
    {
        var compilation = TestHelpers.CreateCompilation(
            _context,
            """
            public class Foo<T>
            {
                public static func bar<U>() {
                }
            }

            public func baz() {
                Foo<i32>::bar<f32>();
            }
            """
        );

        Assert.That(compilation, Has.Diagnostics());
    }
}
