using System.Collections.Immutable;
using System.Diagnostics;

namespace Prism.Syntax.Green;

internal sealed class GreenListNode : GreenNode
{
    private readonly ImmutableArray<GreenNode> _children;

    public GreenListNode(ImmutableArray<GreenNode> children)
        : base(SyntaxKind.List)
    {
        _children = children;
        SlotCount = children.Length;
        foreach (var child in children)
        {
            Debug.Assert(child is not null);
            AdjustFlagsAndWidth(child);
        }
    }

    public override GreenNode? GetSlot(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return index < _children.Length ? _children[index] : null;
    }

    public GreenListNode WithSlot(int index, GreenNode newSlot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _children.Length);
        return new GreenListNode(_children.SetItem(index, newSlot)) { Diagnostics = Diagnostics };
    }

    public override GreenListNode WithDiagnostics(ImmutableArray<SyntaxDiagnosticInfo> diagnostics)
    {
        if (diagnostics == Diagnostics)
            return this;

        return new GreenListNode(_children) { Diagnostics = diagnostics };
    }

    public override SyntaxNode CreateRed(SyntaxNode? parent = null, int positon = 0)
    {
        return new SyntaxList(this, parent, positon);
    }

    public readonly struct Builder()
    {
        private readonly ImmutableArray<GreenNode>.Builder _children = ImmutableArray.CreateBuilder<GreenNode>();

        public int Count => _children.Count;

        public GreenNode this[int index]
        {
            get => _children[index];
            set => _children[index] = value;
        }

        public void Add(GreenNode node)
        {
            _children.Add(node);
        }

        public void AddRange(ReadOnlySpan<GreenNode> nodes)
        {
            _children.AddRange(nodes);
        }

        public void AddRange(GreenSyntaxList<GreenNode> nodes)
        {
            foreach (var node in nodes)
            {
                _children.Add(node);
            }
        }

        public void AddRange<TNode>(GreenSyntaxList<TNode> nodes)
            where TNode : GreenNode
        {
            foreach (var node in nodes)
            {
                _children.Add(node);
            }
        }

        public void Clear()
        {
            _children.Clear();
        }

        public GreenNode? Build()
        {
            return _children.Count switch
            {
                0 => null,
                1 => _children[0],
                _ => new GreenListNode(_children.ToImmutable()),
            };
        }

        public GreenNode? BuildAndClear()
        {
            return _children.Count switch
            {
                0 => null,
                1 => _children[0],
                _ => new GreenListNode(_children.DrainToImmutable()),
            };
        }
    }
}
