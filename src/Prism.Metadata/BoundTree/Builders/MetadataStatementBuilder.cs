using System.Collections.Immutable;
using Prism.Metadata.BoundTree.Builders;
using Prism.Metadata.Builders;
using Prism.Metadata.Symbols;

namespace Prism.Metadata.BoundTree.Builders;

public closed class MetadataStatementBuilder : MetadataNodeBuilder
{
    private protected MetadataStatementBuilder(SourceLocation location)
        : base(location) { }
}

public sealed class MetadataBlockBuilder(SourceLocation location, ImmutableArray<MetadataStatementBuilder> statements)
    : MetadataStatementBuilder(location)
{
    public ImmutableArray<MetadataStatementBuilder> Statements { get; } = statements;
}

public sealed class MetadataVariableDeclarationBuilder(
    SourceLocation location,
    LocalVariableDefinitionBuilder variable,
    MetadataExpressionBuilder? initializer
) : MetadataStatementBuilder(location)
{
    public LocalVariableDefinitionBuilder Variable { get; } = variable;

    public MetadataExpressionBuilder? Initializer { get; } = initializer;
}

public sealed class MetadataExpressionStatementBuilder(SourceLocation location, MetadataExpressionBuilder expression)
    : MetadataStatementBuilder(location)
{
    public MetadataExpressionBuilder Expression { get; } = expression;
}

public sealed class MetadataReturnStatementBuilder(SourceLocation location, MetadataExpressionBuilder? expression)
    : MetadataStatementBuilder(location)
{
    public MetadataExpressionBuilder? Expression { get; } = expression;
}

public sealed class MetadataIfStatementBuilder(
    SourceLocation location,
    MetadataExpressionBuilder condition,
    MetadataStatementBuilder thenStatement,
    MetadataStatementBuilder? elseStatement
) : MetadataStatementBuilder(location)
{
    public MetadataExpressionBuilder Condition { get; } = condition;

    public MetadataStatementBuilder ThenStatement { get; } = thenStatement;

    public MetadataStatementBuilder? ElseStatement { get; } = elseStatement;
}

public closed class MetadataLoopStatementBuilderBase : MetadataStatementBuilder
{
    private protected MetadataLoopStatementBuilderBase(
        SourceLocation location,
        LabelDefinitionBuilder label,
        MetadataStatementBuilder body
    )
        : base(location)
    {
        Label = label;
        Body = body;
    }

    public LabelDefinitionBuilder Label { get; }

    public MetadataStatementBuilder Body { get; }
}

public sealed class MetadataWhileStatementBuilder(
    SourceLocation location,
    LabelDefinitionBuilder label,
    MetadataExpressionBuilder condition,
    MetadataStatementBuilder body
) : MetadataLoopStatementBuilderBase(location, label, body)
{
    public MetadataExpressionBuilder Condition { get; } = condition;
}

public sealed class MetadataLoopStatementBuilder(
    SourceLocation location,
    LabelDefinitionBuilder label,
    MetadataStatementBuilder body
) : MetadataLoopStatementBuilderBase(location, label, body);

public sealed class MetadataForStatementBuilder(
    SourceLocation location,
    LabelDefinitionBuilder label,
    MetadataVariableDeclarationBuilder? variable,
    ImmutableArray<MetadataExpressionBuilder> initializers,
    MetadataExpressionBuilder? condition,
    ImmutableArray<MetadataExpressionBuilder> incrementors,
    MetadataStatementBuilder body
) : MetadataLoopStatementBuilderBase(location, label, body)
{
    public MetadataVariableDeclarationBuilder? Variable { get; } = variable;

    public ImmutableArray<MetadataExpressionBuilder> Initializers { get; } = initializers;

    public MetadataExpressionBuilder? Condition { get; } = condition;

    public ImmutableArray<MetadataExpressionBuilder> Incrementors { get; } = incrementors;
}

public sealed class MetadataBreakStatementBuilder(SourceLocation location, LabelDefinitionBuilder label)
    : MetadataStatementBuilder(location)
{
    public LabelDefinitionBuilder Label { get; } = label;
}

public sealed class MetadataContinueStatementBuilder(SourceLocation location, LabelDefinitionBuilder label)
    : MetadataStatementBuilder(location)
{
    public LabelDefinitionBuilder Label { get; } = label;
}

public sealed class MetadataInitStatementBuilder(
    SourceLocation location,
    MetadataExpressionBuilder target,
    ImmutableArray<MetadataFieldInitializerBuilder> initializers
) : MetadataStatementBuilder(location)
{
    public MetadataExpressionBuilder Target { get; } = target;

    public ImmutableArray<MetadataFieldInitializerBuilder> Initializers { get; } = initializers;
}
