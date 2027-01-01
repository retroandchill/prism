using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using Prism.Diagnostics;
using Prism.Syntax.Green;
using Prism.Syntax.Parser;
using Prism.Text;

namespace Prism.Syntax;

public sealed class SyntaxTree : ISourceDocument
{
    private SyntaxTree(string path, SourceText text, GreenNode root)
    {
        Path = path;
        Text = text;
        Root = root.CreateRed();
        Root.SyntaxTree = this;
    }

    internal SyntaxTree(SyntaxNode root)
    {
        Root = root;
    }

    public static SyntaxTree Parse(string text)
    {
        return Parse("", new SourceText(text));
    }

    public static SyntaxTree Parse(string filename, string text)
    {
        return Parse(filename, new SourceText(text));
    }

    private static SyntaxTree Parse(string filename, SourceText text)
    {
        var parser = new LanguageParser(text.Text);
        var root = parser.ParseCompilationUnit();
        return new SyntaxTree(filename, text, root);
    }

    public SyntaxTree WithNewText(string text)
    {
        return Text?.Text == text ? this : Parse(Path, text);
    }

    public Guid Id { get; } = Guid.CreateVersion7();
    public string Path { get; } = "";

    public SourceText? Text { get; }

    private string TextString
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, Text?.Text ?? Root.ToString(), null);
            return field;
        }
    }

    public string Md5Hash
    {
        get
        {
            if (field is not null)
                return field;

            var text = Text?.Text ?? Root.ToString();

            var inputBytes = Encoding.UTF8.GetBytes(text);
            var hashBytes = MD5.HashData(inputBytes);
            var hashString = Convert.ToHexString(hashBytes);
            return Interlocked.CompareExchange(ref field, hashString, null) ?? hashString;
        }
    }

    public SyntaxNode Root { get; }

    public ReadOnlySpan<char> GetText(TextSpan span)
    {
        var sourceText = TextString;
        if (span.Start > sourceText.Length || span.End > sourceText.Length)
            throw new ArgumentOutOfRangeException(nameof(span));

        return sourceText.AsSpan()[span.Start..span.End];
    }

    [MemberNotNull(nameof(Text))]
    public FileSourcePositionSpan GetPositionSpan(TextSpan span)
    {
        return Text is not null
            ? new FileSourcePositionSpan(Path, Text.PositionOf(span.Start), Text.PositionOf(span.End))
            : throw new InvalidOperationException("Text is null");
    }

    public IEnumerable<Diagnostic> GetDiagnostics()
    {
        return GetDiagnostics(Root);
    }

    public IEnumerable<Diagnostic> GetDiagnostics(SyntaxNode node)
    {
        return GetDiagnostics(node.Green, node.Position);
    }

    public IEnumerable<Diagnostic> GetDiagnostics(in SyntaxToken token)
    {
        return GetDiagnostics(token.Green, token.Position);
    }

    public IEnumerable<Diagnostic> GetDiagnostics(in SyntaxTrivia trivia)
    {
        return GetDiagnostics(trivia.Green, trivia.Position);
    }

    public IEnumerable<Diagnostic> GetDiagnostics(in SyntaxNodeOrToken node)
    {
        return node switch
        {
            SyntaxNode syntaxNode => GetDiagnostics(syntaxNode),
            SyntaxToken token => GetDiagnostics(token),
        };
    }

    private readonly record struct NodeIteration(GreenNode Node, int SlotIndex = -1, bool ProcessedDiagnostics = false);

    private IEnumerable<Diagnostic> GetDiagnostics(GreenNode root, int position)
    {
        if (!root.ContainsDiagnostics)
        {
            yield break;
        }

        var stack = new List<NodeIteration>();
        PushNodeOrToken(root);

        var fullTreeLength = Root.FullSpan.Length;
        while (stack.Count > 0)
        {
            var topIndex = stack.Count - 1;
            var frame = stack[topIndex];

            if (!frame.ProcessedDiagnostics)
            {
                foreach (var info in frame.Node.Diagnostics)
                {
                    var leadingWidthToAdd = frame.Node.IsToken ? 0 : frame.Node.LeadingTriviaWidth;

                    var spanStart = Math.Min(position + leadingWidthToAdd + info.Offset, fullTreeLength);
                    var spanEnd = Math.Min(spanStart + info.Width, fullTreeLength);
                    yield return new Diagnostic(
                        info.Info,
                        new SourceLocation(this, TextSpan.FromBounds(spanStart, spanEnd))
                    );
                }

                stack[topIndex] = frame with { ProcessedDiagnostics = true };
            }

            ProcessNode(frame.Node);
        }

        yield break;

        void ProcessNode(GreenNode node)
        {
            if (node.SlotCount == 0)
            {
                position += node.Width;
            }
            else
            {
                Debug.Assert(stack.Count > 0, "Stack is empty");
                for (var nextSlotIndex = stack[^1].SlotIndex + 1; nextSlotIndex < node.SlotCount; nextSlotIndex++)
                {
                    var child = node.GetSlot(nextSlotIndex);
                    if (child is null)
                        continue;

                    if (!child.ContainsDiagnostics)
                    {
                        position += child.FullWidth;
                        continue;
                    }

                    stack[^1] = stack[^1] with { SlotIndex = nextSlotIndex };
                    PushNodeOrToken(child);
                    return;
                }
            }

            stack.RemoveAt(stack.Count - 1);
        }

        void PushNodeOrToken(GreenNode node)
        {
            if (node is GreenToken token)
            {
                PushToken(token);
            }
            else
            {
                Push(node);
            }
        }

        void PushToken(GreenToken token)
        {
            Push(token.LeadingTrivia);
            Push(token);
            Push(token.TrailingTrivia);
        }

        void Push(GreenNode? node)
        {
            if (node is null)
                return;

            stack.Add(new NodeIteration(node));
        }
    }
}
