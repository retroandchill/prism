// @file ConstraintSubstitutionTest.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Compiler;
using Prism.Tests.Helpers;

namespace Prism.Tests.Generics;

public class ConstraintSubstitutionTest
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
    public void TestSingleTypeSingleConstraint()
    {
        var compilation = TestHelpers.CreateSingleFileCompilation(
            """
            public concept Animal {
                func speak();
            }

            public class Dog : Animal {
                func speak() { }
            }

            public func ask<T>(t: T&) where T : Animal {
                t.speak();
            }

            public func foo() {
                var dog = Dog();
                ask(&dog);
            }
            """,
            _context
        );

        compilation.CheckDiagnostics();
    }

    [Test]
    public void TestMissingConstraint()
    {
        var compilation = TestHelpers.CreateSingleFileCompilation(
            """
            public concept Animal {
                func speak();
            }

            public class Dog {
                func speak() { }
            }

            public func ask<T>(t: T&) where T : Animal {
                t.speak();
            }

            public func foo() {
                var dog = Dog();
                ask(&dog);
            }
            """,
            _context
        );

        compilation.CheckDiagnostics(new DiagnosticFinding("MustImplementConcept", 1));
    }
}
