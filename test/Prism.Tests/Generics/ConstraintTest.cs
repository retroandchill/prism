using Prism.Compiler;
using Prism.Tests.Helpers;

namespace Prism.Tests.Generics;

public class ConstraintTest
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
    public void ConstraintOnNonGenericFunction()
    {
        var compilation = TestHelpers.CreateSingleFileCompilation(
            """
            public func foo() where T : Animal {

            }
            """,
            _context
        );

        Assert.That(compilation, Has.Diagnostics(new DiagnosticFinding("ConstraintsOnNonGenericDeclaration", 1)));
    }
}
