using System.Collections.Immutable;
using MagicArchive;

namespace Prism.Metadata.BoundTree.Serialized;

[Archivable]
[ArchivableUnion(0, typeof(MetadataBlockEntry))]
[ArchivableUnion(1, typeof(MetadataVariableDeclarationEntry))]
[ArchivableUnion(2, typeof(MetadataExpressionStatementEntry))]
[ArchivableUnion(3, typeof(MetadataReturnStatementEntry))]
[ArchivableUnion(4, typeof(MetadataIfStatementEntry))]
[ArchivableUnion(5, typeof(MetadataWhileStatementEntry))]
[ArchivableUnion(6, typeof(MetadataLoopStatementEntry))]
[ArchivableUnion(7, typeof(MetadataForStatementEntry))]
[ArchivableUnion(8, typeof(MetadataBreakStatementEntry))]
[ArchivableUnion(9, typeof(MetadataContinueStatementEntry))]
[ArchivableUnion(10, typeof(MetadataInitStatementEntry))]
internal closed partial class MetadataStatementEntry : MetadataNodeEntry
{
    private protected MetadataStatementEntry(SyntaxLocationData location)
        : base(location) { }
}

[Archivable]
internal sealed partial class MetadataBlockEntry : MetadataStatementEntry
{
    internal MetadataBlockEntry(SyntaxLocationData location, ImmutableArray<MetadataStatementEntry> statements)
        : base(location)
    {
        Statements = statements;
    }

    public ImmutableArray<MetadataStatementEntry> Statements { get; }
}

[Archivable]
internal sealed partial class MetadataVariableDeclarationEntry : MetadataStatementEntry
{
    internal MetadataVariableDeclarationEntry(
        SyntaxLocationData location,
        LocalVariableHandle variable,
        MetadataExpressionEntry? initializer
    )
        : base(location)
    {
        Variable = variable;
        Initializer = initializer;
    }

    public LocalVariableHandle Variable { get; }

    public MetadataExpressionEntry? Initializer { get; }
}

[Archivable]
internal sealed partial class MetadataExpressionStatementEntry : MetadataStatementEntry
{
    internal MetadataExpressionStatementEntry(SyntaxLocationData location, MetadataExpressionEntry expression)
        : base(location)
    {
        Expression = expression;
    }

    public MetadataExpressionEntry Expression { get; }
}

[Archivable]
internal sealed partial class MetadataReturnStatementEntry : MetadataStatementEntry
{
    internal MetadataReturnStatementEntry(SyntaxLocationData location, MetadataExpressionEntry? expression)
        : base(location)
    {
        Expression = expression;
    }

    public MetadataExpressionEntry? Expression { get; }
}

[Archivable]
internal sealed partial class MetadataIfStatementEntry : MetadataStatementEntry
{
    internal MetadataIfStatementEntry(
        SyntaxLocationData location,
        MetadataExpressionEntry condition,
        MetadataStatementEntry thenStatement,
        MetadataStatementEntry? elseStatement
    )
        : base(location)
    {
        Condition = condition;
        ThenStatement = thenStatement;
        ElseStatement = elseStatement;
    }

    public MetadataExpressionEntry Condition { get; }

    public MetadataStatementEntry ThenStatement { get; }

    public MetadataStatementEntry? ElseStatement { get; }
}

internal closed partial class MetadataLoopStatementEntryBase : MetadataStatementEntry
{
    private protected MetadataLoopStatementEntryBase(
        SyntaxLocationData location,
        LabelHandle label,
        MetadataStatementEntry body
    )
        : base(location)
    {
        Label = label;
        Body = body;
    }

    public LabelHandle Label { get; }

    public MetadataStatementEntry Body { get; }
}

[Archivable]
internal sealed partial class MetadataWhileStatementEntry : MetadataLoopStatementEntryBase
{
    internal MetadataWhileStatementEntry(
        SyntaxLocationData location,
        LabelHandle label,
        MetadataExpressionEntry condition,
        MetadataStatementEntry body
    )
        : base(location, label, body)
    {
        Condition = condition;
    }

    public MetadataExpressionEntry Condition { get; }
}

[Archivable]
internal sealed partial class MetadataLoopStatementEntry : MetadataLoopStatementEntryBase
{
    internal MetadataLoopStatementEntry(SyntaxLocationData location, LabelHandle label, MetadataStatementEntry body)
        : base(location, label, body) { }
}

[Archivable]
internal sealed partial class MetadataForStatementEntry : MetadataLoopStatementEntryBase
{
    internal MetadataForStatementEntry(
        SyntaxLocationData location,
        LabelHandle label,
        MetadataVariableDeclarationEntry? variable,
        ImmutableArray<MetadataExpressionEntry> initializers,
        MetadataExpressionEntry? condition,
        ImmutableArray<MetadataExpressionEntry> incrementors,
        MetadataStatementEntry body
    )
        : base(location, label, body)
    {
        Variable = variable;
        Initializers = initializers;
        Condition = condition;
        Incrementors = incrementors;
    }

    public MetadataVariableDeclarationEntry? Variable { get; }

    public ImmutableArray<MetadataExpressionEntry> Initializers { get; }

    public MetadataExpressionEntry? Condition { get; }

    public ImmutableArray<MetadataExpressionEntry> Incrementors { get; }
}

[Archivable]
internal sealed partial class MetadataBreakStatementEntry : MetadataStatementEntry
{
    internal MetadataBreakStatementEntry(SyntaxLocationData location, LabelHandle label)
        : base(location)
    {
        Label = label;
    }

    public LabelHandle Label { get; }
}

[Archivable]
internal sealed partial class MetadataContinueStatementEntry : MetadataStatementEntry
{
    internal MetadataContinueStatementEntry(SyntaxLocationData location, LabelHandle label)
        : base(location)
    {
        Label = label;
    }

    public LabelHandle Label { get; }
}

[Archivable]
internal sealed partial class MetadataInitStatementEntry : MetadataStatementEntry
{
    internal MetadataInitStatementEntry(
        SyntaxLocationData location,
        MetadataExpressionEntry target,
        ImmutableArray<MetadataFieldInitializerData> initializers
    )
        : base(location)
    {
        Target = target;
        Initializers = initializers;
    }

    public MetadataExpressionEntry Target { get; }

    public ImmutableArray<MetadataFieldInitializerData> Initializers { get; }
}
