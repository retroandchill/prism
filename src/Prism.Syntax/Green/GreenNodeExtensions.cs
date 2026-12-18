using System.Runtime.CompilerServices;
using Prism.Diagnostics;

namespace Prism.Syntax.Green;

internal static class GreenNodeExtensions
{
    extension<T>(T node)
        where T : GreenNode
    {
        public T AddDiagnostic(SyntaxDiagnosticInfo diagnostic)
        {
            return Unsafe.As<T>(node.WithDiagnostics(node.Diagnostics.Add(diagnostic)));
        }

        public T AddDiagnostic(DiagnosticInfo diagnostic)
        {
            return node.AddDiagnostic(new SyntaxDiagnosticInfo(diagnostic));
        }
    }
}
