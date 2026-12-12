using Prism.Compiler;
using Prism.Compiler.Symbols;
using Prism.Metadata;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using Prism.Tests.Helpers;

namespace Prism.Tests;

public class SymbolCreationTest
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
    public void DeclarationMerging()
    {
        var tree = SyntaxTree.Parse(
            """
            namespace A::B {
                var x: i32 = 5;
            }

            namespace A {
                namespace B {
                    func f(p: i32) {}
                }
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var members = compilation.Assembly.GlobalNamespace.GetMembers();
        Assert.That(members, Has.Length.EqualTo(2));
        Assert.That(members[0].Name, Is.EqualTo("A"));

        Assert.That(members[0], Is.InstanceOf<NamespaceSymbol>());
        members = ((NamespaceSymbol)members[0]).GetMembers();
        Assert.That(members, Has.Length.EqualTo(1));
        Assert.That(members[0].Name, Is.EqualTo("B"));
        Assert.That(members[0], Is.InstanceOf<NamespaceSymbol>());

        members = ((NamespaceSymbol)members[0]).GetMembers();

        Assert.That(members, Has.Length.EqualTo(2));
        Assert.That(members[0].Name, Is.EqualTo("x"));
        Assert.That(members[0], Is.InstanceOf<VariableSymbol>());
        Assert.That(members[1].Name, Is.EqualTo("f"));
        Assert.That(members[1], Is.InstanceOf<FunctionSymbol>());

        var x = ((VariableSymbol)members[0]).Type;
        Assert.That(x.SpecialType, Is.EqualTo(SpecialType.I32));

        var f = ((FunctionSymbol)members[1]).ReturnType;
        Assert.That(f.SpecialType, Is.EqualTo(SpecialType.Void));

        var p = ((FunctionSymbol)members[1]).Parameters[0].Type;
        Assert.That(p.SpecialType, Is.EqualTo(SpecialType.I32));
    }

    [Test]
    public void DefaultTopLevelVisibilityIsInternal()
    {
        var tree = SyntaxTree.Parse(
            """
            func foo() {}

            namespace a {
                func bar() {}

                var baz: i32 = 5;
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var members = compilation.Assembly.GlobalNamespace.GetMembers();
        Assert.That(members, Has.Length.EqualTo(3));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(members[0].Name, Is.EqualTo("foo"));
            Assert.That(members[0], Is.InstanceOf<FunctionSymbol>());
            Assert.That(members[0].DeclaredVisibility, Is.EqualTo(DeclaredVisibility.Internal));
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(members[1].Name, Is.EqualTo("a"));
            Assert.That(members[1], Is.InstanceOf<NamespaceSymbol>());
        }

        var ns = (NamespaceSymbol)members[1];
        members = ns.GetMembers();

        Assert.That(members, Has.Length.EqualTo(2));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(members[0].Name, Is.EqualTo("bar"));
            Assert.That(members[0], Is.InstanceOf<FunctionSymbol>());
            Assert.That(members[0].DeclaredVisibility, Is.EqualTo(DeclaredVisibility.Internal));
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(members[1].Name, Is.EqualTo("baz"));
            Assert.That(members[1], Is.InstanceOf<VariableSymbol>());
            Assert.That(members[1].DeclaredVisibility, Is.EqualTo(DeclaredVisibility.Internal));
        }
    }

    [Test]
    public void DefaultConceptVisibilityIsPublic()
    {
        var tree = SyntaxTree.Parse(
            """
            public concept Foo {
                func bar();
            }
            """
        );

        const string assemblyName = "test";
        var compilation = Compilation.Create(_context, assemblyName, [tree], TestHelpers.TestReferences);

        var members = compilation.Assembly.GlobalNamespace.GetMembers<NamedTypeSymbol>();
        Assert.That(members, Has.Length.EqualTo(1));
        Assert.That(members[0].Name, Is.EqualTo("Foo"));

        var functions = members[0].GetMembers<FunctionSymbol>();
        Assert.That(functions, Has.Length.EqualTo(1));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(functions[0].Name, Is.EqualTo("bar"));
            Assert.That(functions[0].DeclaredVisibility, Is.EqualTo(DeclaredVisibility.Public));
        }
    }
}
