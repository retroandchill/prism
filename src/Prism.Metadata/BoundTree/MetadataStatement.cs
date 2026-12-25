using System.Collections.Immutable;
using Prism.Metadata.Builders;
using Prism.Metadata.Symbols;

namespace Prism.Metadata.BoundTree;

public closed class MetadataStatement : MetadataNode
{
    private protected MetadataStatement(SyntaxLocation location)
        : base(location) { }
}

public sealed class MetadataBlock : MetadataStatement
{
    internal MetadataBlock(SyntaxLocation location, ImmutableArray<MetadataStatement> statements)
        : base(location)
    {
        Statements = statements;
    }

    public ImmutableArray<MetadataStatement> Statements { get; }
}

public sealed class MetadataVariableDeclaration : MetadataStatement
{
    internal MetadataVariableDeclaration(
        SyntaxLocation location,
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

public sealed class MetadataExpressionStatement : MetadataStatement
{
    internal MetadataExpressionStatement(SyntaxLocation location, MetadataExpression expression)
        : base(location)
    {
        Expression = expression;
    }

    public MetadataExpression Expression { get; }
}

public sealed class MetadataReturnStatement : MetadataStatement
{
    internal MetadataReturnStatement(SyntaxLocation location, MetadataExpression? expression)
        : base(location)
    {
        Expression = expression;
    }

    public MetadataExpression? Expression { get; }
}

public sealed class MetadataIfStatement : MetadataStatement
{
    internal MetadataIfStatement(
        SyntaxLocation location,
        MetadataExpression condition,
        MetadataStatement thenStatement,
        MetadataStatement? elseStatement
    )
        : base(location)
    {
        Condition = condition;
        ThenStatement = thenStatement;
        ElseStatement = elseStatement;
    }

    public MetadataExpression Condition { get; }

    public MetadataStatement ThenStatement { get; }

    public MetadataStatement? ElseStatement { get; }
}

public closed class MetadataLoopStatementBase : MetadataStatement
{
    private protected MetadataLoopStatementBase(SyntaxLocation location, LabelDefinition label, MetadataStatement body)
        : base(location)
    {
        Label = label;
        Body = body;
    }

    public LabelDefinition Label { get; }

    public MetadataStatement Body { get; }
}

public sealed class MetadataWhileStatement : MetadataLoopStatementBase
{
    internal MetadataWhileStatement(
        SyntaxLocation location,
        LabelDefinition label,
        MetadataExpression condition,
        MetadataStatement body
    )
        : base(location, label, body)
    {
        Condition = condition;
    }

    public MetadataExpression Condition { get; }
}

public sealed class MetadataLoopStatement : MetadataLoopStatementBase
{
    internal MetadataLoopStatement(SyntaxLocation location, LabelDefinition label, MetadataStatement body)
        : base(location, label, body) { }
}

public sealed class MetadataForStatement : MetadataLoopStatementBase
{
    internal MetadataForStatement(
        SyntaxLocation location,
        LabelDefinition label,
        MetadataVariableDeclaration? variable,
        ImmutableArray<MetadataExpression> initializers,
        MetadataExpression? condition,
        ImmutableArray<MetadataExpression> incrementors,
        MetadataStatement body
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

public sealed class MetadataBreakStatement : MetadataStatement
{
    internal MetadataBreakStatement(SyntaxLocation location, LabelDefinition label)
        : base(location)
    {
        Label = label;
    }

    public LabelDefinition Label { get; }
}

public sealed class MetadataContinueStatement : MetadataStatement
{
    internal MetadataContinueStatement(SyntaxLocation location, LabelDefinition label)
        : base(location)
    {
        Label = label;
    }

    public LabelDefinition Label { get; }
}

public sealed class MetadataInitStatement : MetadataStatement
{
    internal MetadataInitStatement(
        SyntaxLocation location,
        MetadataExpression target,
        ImmutableArray<MetadataFieldInitializer> initializers
    )
        : base(location)
    {
        Target = target;
        Initializers = initializers;
    }

    public MetadataExpression Target { get; }

    public ImmutableArray<MetadataFieldInitializer> Initializers { get; }
}
