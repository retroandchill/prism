using System.Diagnostics.CodeAnalysis;
using Prism.Text;

namespace Prism.Syntax;

public interface ISourceDocument
{
    Guid Id { get; }

    string? Path { get; }

    public SourceText? Text { get; }

    [MemberNotNull(nameof(Text))]
    FileSourcePositionSpan GetPositionSpan(TextSpan span);

    ReadOnlySpan<char> GetText(TextSpan span);
}
