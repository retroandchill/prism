using System.Collections.Immutable;

namespace Prism.Text;

public sealed class SourceText
{
    public string Text { get; }
    private readonly ImmutableArray<int> _lineOffsets;

    public SourceText(string text)
    {
        Text = text;
        var builder = ImmutableArray.CreateBuilder<int>();
        builder.Add(0);
        for (var i = 0; i < text.Length; i++)
        {
            var current = text[i];
            switch (current)
            {
                case '\n':
                    builder.Add(i + 1);
                    break;
                case '\r':
                    if (i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    builder.Add(i + 1);
                    break;
            }
        }

        _lineOffsets = builder.DrainToImmutable();
    }

    public SourcePosition PositionOf(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, Text.Length);

        var line = _lineOffsets.BinarySearch(index);
        if (line < 0)
        {
            line = ~line - 1;
        }
        var lineStart = _lineOffsets[line];
        var utfOffset = index - lineStart;
        var column = 1;
        foreach (var _ in Text.AsSpan(lineStart, utfOffset).EnumerateRunes())
        {
            column++;
        }

        return new SourcePosition(line + 1, column);
    }

    public SourcePosition RawPositionOf(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, Text.Length);

        var line = _lineOffsets.BinarySearch(index);
        if (line < 0)
        {
            line = ~line - 1;
        }
        var lineStart = _lineOffsets[line];
        var utfOffset = index - lineStart;

        return new SourcePosition(line + 1, utfOffset + 1);
    }

    public ReadOnlySpan<char> Slice(TextSpan span)
    {
        return Text.AsSpan(span.Start, span.Length);
    }
}
