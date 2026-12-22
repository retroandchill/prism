// @file GenericBindingTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.BoundTree.Symbols;
using Prism.Compiler;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using Prism.Tests.Helpers;

namespace Prism.Tests.Generics;

public class SimpleInferenceTest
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
    public void SimpleGenericInference()
    {
        var tree = SyntaxTree.Parse(
            """
            public func identity<T>(x: T): T
            {
                return x;
            }

            public func foo(): i32 {
                return identity(42);
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var members = compilation.Assembly.GlobalNamespace.GetMembers("foo");
        Assert.That(members, Has.Length.EqualTo(1));
        Assert.That(members[0], Is.InstanceOf<FunctionSymbol>());

        var function = (FunctionSymbol)members[0];
        var bodyAnalysis = function.GetBoundBody();

        Assert.That(bodyAnalysis.Diagnostics, Is.Empty);
    }

    [Test]
    public void ReferenceInference()
    {
        var tree = SyntaxTree.Parse(
            """
            public func identity<T>(x: T&): T&
            {
                return x;
            }

            public func foo(): i32 {
                return *identity(&42);
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var members = compilation.Assembly.GlobalNamespace.GetMembers("foo");
        Assert.That(members, Has.Length.EqualTo(1));
        Assert.That(members[0], Is.InstanceOf<FunctionSymbol>());

        var function = (FunctionSymbol)members[0];
        var bodyAnalysis = function.GetBoundBody();

        Assert.That(bodyAnalysis.Diagnostics, Is.Empty);
    }

    [Test]
    public void NullableInference()
    {
        var tree = SyntaxTree.Parse(
            """
            public func identity<T>(x: T?): T?
            {
                return x;
            }

            public func foo(): i32? {
                return identity(42);
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var members = compilation.Assembly.GlobalNamespace.GetMembers("foo");
        Assert.That(members, Has.Length.EqualTo(1));
        Assert.That(members[0], Is.InstanceOf<FunctionSymbol>());

        var function = (FunctionSymbol)members[0];
        var bodyAnalysis = function.GetBoundBody();

        Assert.That(bodyAnalysis.Diagnostics, Is.Empty);
    }

    [Test]
    public void ArrayInference()
    {
        var tree = SyntaxTree.Parse(
            """
            public func identity<T>(x: T[], index: usize): T
            {
                return x[index];
            }

            public func foo(): i32 {
                return identity([1, 2, 3], 1);
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var members = compilation.Assembly.GlobalNamespace.GetMembers("foo");
        Assert.That(members, Has.Length.EqualTo(1));
        Assert.That(members[0], Is.InstanceOf<FunctionSymbol>());

        var function = (FunctionSymbol)members[0];
        var bodyAnalysis = function.GetBoundBody();

        Assert.That(bodyAnalysis.Diagnostics, Is.Empty);
    }

    [Test]
    public void ComplexArrayInference()
    {
        var tree = SyntaxTree.Parse(
            """
            public func identity<T, const N: usize>(x: T[N], index: usize): T
            {
                return x[index];
            }

            public func foo(): i32 {
                return identity([1, 2, 3], 1);
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var members = compilation.Assembly.GlobalNamespace.GetMembers("foo");
        Assert.That(members, Has.Length.EqualTo(1));
        Assert.That(members[0], Is.InstanceOf<FunctionSymbol>());

        var function = (FunctionSymbol)members[0];
        var bodyAnalysis = function.GetBoundBody();

        Assert.That(bodyAnalysis.Diagnostics, Is.Empty);
    }

    [Test]
    public void ArrayReferenceTest()
    {
        var tree = SyntaxTree.Parse(
            """
            public func get_data<T>(x: T[]&): T&;

            public func foo(): i32 {
                return  *get_data(&[1, 2, 3]);
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var members = compilation.Assembly.GlobalNamespace.GetMembers("foo");
        Assert.That(members, Has.Length.EqualTo(1));
        Assert.That(members[0], Is.InstanceOf<FunctionSymbol>());

        var function = (FunctionSymbol)members[0];
        var bodyAnalysis = function.GetBoundBody();

        Assert.That(bodyAnalysis.Diagnostics, Is.Empty);
    }

    [Test]
    public void GenericTypeInferenceTest()
    {
        var tree = SyntaxTree.Parse(
            """
            public class Foo<T>;

            public func get_data<T>(x: Foo<T>): T;

            public func foo(x: Foo<i32>): i32 {
                return get_data(x);
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var members = compilation.Assembly.GlobalNamespace.GetMembers("foo");
        Assert.That(members, Has.Length.EqualTo(1));
        Assert.That(members[0], Is.InstanceOf<FunctionSymbol>());

        var function = (FunctionSymbol)members[0];
        var bodyAnalysis = function.GetBoundBody();

        Assert.That(bodyAnalysis.Diagnostics, Is.Empty);
    }
}
