using System.Collections.Immutable;
using Prism.Metadata.BoundTree.Builders;
using Prism.Metadata.Symbols;

namespace Prism.Metadata.BoundTree.Builders;

public closed class MetadataStatementBuilder : MetadataNodeBuilder
{
    private protected MetadataStatementBuilder(SourceLocation location)
        : base(location) { }
}

public sealed class MetadataBlockBuilder : MetadataStatementBuilder
{
    internal MetadataBlockBuilder(SourceLocation location, ImmutableArray<MetadataStatementBuilder> statements)
        : base(location)
    {
        Statements = statements;
    }

    public ImmutableArray<MetadataStatementBuilder> Statements { get; }
}

public sealed class MetadataVariableDeclarationBuilder : MetadataStatementBuilder
{
    internal MetadataVariableDeclarationBuilder(
        SourceLocation location,
        LocalVariableDefinition variable,
        MetadataExpression? initializer
    )
        : base(location)
    {
        Variable = variable;
        Initializer = initializer;
    }

    public LocalVariableDefinition Variable { get; }

    public MetadataExpression? Initializer { get; }
}

public sealed class MetadataExpressionStatementBuilder : MetadataStatementBuilder
{
    internal MetadataExpressionStatementBuilder(SourceLocation location, MetadataExpression expression)
        : base(location)
    {
        Expression = expression;
    }

    public MetadataExpression Expression { get; }
}

public sealed class MetadataReturnStatementBuilder : MetadataStatementBuilder
{
    internal MetadataReturnStatementBuilder(SourceLocation location, MetadataExpression? expression)
        : base(location)
    {
        Expression = expression;
    }

    public MetadataExpression? Expression { get; }
}

public sealed class MetadataIfStatementBuilder : MetadataStatementBuilder
{
    internal MetadataIfStatementBuilder(
        SourceLocation location,
        MetadataExpression condition,
        MetadataStatementBuilder thenStatement,
        MetadataStatementBuilder? elseStatement
    )
        : base(location)
    {
        Condition = condition;
        ThenStatement = thenStatement;
        ElseStatement = elseStatement;
    }

    public MetadataExpression Condition { get; }

    public MetadataStatementBuilder ThenStatement { get; }

    public MetadataStatementBuilder? ElseStatement { get; }
}

public closed class MetadataLoopStatementBuilderBase : MetadataStatementBuilder
{
    private protected MetadataLoopStatementBuilderBase(
        SourceLocation location,
        LabelDefinition label,
        MetadataStatementBuilder body
    )
        : base(location)
    {
        Label = label;
        Body = body;
    }

    public LabelDefinition Label { get; }

    public MetadataStatementBuilder Body { get; }
}

public sealed class MetadataWhileStatementBuilder : MetadataLoopStatementBuilderBase
{
    internal MetadataWhileStatementBuilder(
        SourceLocation location,
        LabelDefinition label,
        MetadataExpression condition,
        MetadataStatementBuilder body
    )
        : base(location, label, body)
    {
        Condition = condition;
    }

    public MetadataExpression Condition { get; }
}

public sealed class MetadataLoopStatementBuilder : MetadataLoopStatementBuilderBase
{
    internal MetadataLoopStatementBuilder(SourceLocation location, LabelDefinition label, MetadataStatementBuilder body)
        : base(location, label, body) { }
}

public sealed class MetadataForStatementBuilder : MetadataLoopStatementBuilderBase
{
    internal MetadataForStatementBuilder(
        SourceLocation location,
        LabelDefinition label,
        MetadataVariableDeclaration? variable,
        ImmutableArray<MetadataExpression> initializers,
        MetadataExpression? condition,
        ImmutableArray<MetadataExpression> incrementors,
        MetadataStatementBuilder body
    )
        : base(location, label, body)
    {
        Variable = variable;
        Initializers = initializers;
        Condition = condition;
        Incrementors = incrementors;
    }

    public MetadataVariableDeclaration? Variable { get; }

    public ImmutableArray<MetadataExpression> Initializers { get; }

    public MetadataExpression? Condition { get; }

    public ImmutableArray<MetadataExpression> Incrementors { get; }
}

public sealed class MetadataBreakStatementBuilder : MetadataStatementBuilder
{
    internal MetadataBreakStatementBuilder(SourceLocation location, LabelDefinition label)
        : base(location)
    {
        Label = label;
    }

    public LabelDefinition Label { get; }
}

public sealed class MetadataContinueStatementBuilder : MetadataStatementBuilder
{
    internal MetadataContinueStatementBuilder(SourceLocation location, LabelDefinition label)
        : base(location)
    {
        Label = label;
    }

    public LabelDefinition Label { get; }
}
