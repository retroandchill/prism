using System.Collections.Immutable;
using System.Text;

namespace Prism.Syntax.Green;

internal sealed class GreenBadToken(Rune rune, GreenNode? leadingTrivia = null, GreenNode? trailingTrivia = null)
    : GreenToken(SyntaxKind.BadToken, rune.Utf16SequenceLength, leadingTrivia, trailingTrivia)
{
    public override string Text => rune.ToString();

    protected override GreenToken UpdateInternal(
        GreenNode? leadingTrivia,
        GreenNode? trailingTrivia,
        ImmutableArray<SyntaxDiagnosticInfo> diagnostics
    )
    {
        return new GreenBadToken(rune, leadingTrivia, trailingTrivia) { Diagnostics = diagnostics };
    }
}
