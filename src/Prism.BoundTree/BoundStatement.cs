using System.Collections.Immutable;
using Prism.Semantic;
using Prism.Semantic.Symbols;

namespace Prism.BoundTree;

internal closed partial class BoundStatement : BoundNode
{
    protected BoundStatement(ISemanticContext semanticContext, IBoundSource syntax)
        : base(semanticContext, syntax) { }
}

internal sealed partial class BoundBlock : BoundStatement
{
    public BoundBlock(ISemanticContext semanticContext, IBoundSource syntax, ImmutableArray<BoundStatement> statements)
        : base(semanticContext, syntax)
    {
        Statements = statements;
        if (statements.Any(e => e.ContainsGenericParameters))
            ContainsGenericParameters = true;
    }

    public ImmutableArray<BoundStatement> Statements { get; }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundVariableDeclaration : BoundStatement
{
    public BoundVariableDeclaration(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        VariableSymbol variable,
        BoundExpression? initializer
    )
        : base(semanticContext, syntax)
    {
        Variable = variable;
        Initializer = initializer;
        if (variable.Type.IsOrContainsGenericParameters || initializer?.ContainsGenericParameters is true)
            ContainsGenericParameters = true;
    }

    public VariableSymbol Variable { get; }

    public BoundExpression? Initializer { get; }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundExpressionStatement : BoundStatement
{
    public BoundExpressionStatement(ISemanticContext semanticContext, IBoundSource syntax, BoundExpression expression)
        : base(semanticContext, syntax)
    {
        Expression = expression;
        if (expression.ContainsGenericParameters)
            ContainsGenericParameters = true;
    }

    public BoundExpression Expression { get; }

    public override bool IsTerminal => false;
}

internal sealed partial class BoundReturnStatement : BoundStatement
{
    public BoundReturnStatement(ISemanticContext semanticContext, IBoundSource syntax, BoundExpression? expression)
        : base(semanticContext, syntax)
    {
        Expression = expression;
        if (expression?.ContainsGenericParameters is true)
            ContainsGenericParameters = true;
    }

    public BoundExpression? Expression { get; }

    public override bool IsTerminal => Expression is null;
}

internal sealed partial class BoundIfStatement : BoundStatement
{
    public BoundIfStatement(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundExpression condition,
        BoundStatement thenStatement,
        BoundStatement? elseStatement
    )
        : base(semanticContext, syntax)
    {
        Condition = condition;
        ThenStatement = thenStatement;
        ElseStatement = elseStatement;
        if (
            condition.ContainsGenericParameters
            || thenStatement.ContainsGenericParameters
            || elseStatement?.ContainsGenericParameters is true
        )
            ContainsGenericParameters = true;
    }

    public BoundExpression Condition { get; }

    public BoundStatement ThenStatement { get; }

    public BoundStatement? ElseStatement { get; }

    public override bool IsTerminal => false;
}

internal closed partial class BoundLoopBase : BoundStatement
{
    protected BoundLoopBase(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundStatement body,
        LabelSymbol label
    )
        : base(semanticContext, syntax)
    {
        Body = body;
        Label = label;
        if (body.ContainsGenericParameters)
            ContainsGenericParameters = true;
    }

    public BoundStatement Body { get; }

    public LabelSymbol Label { get; init; }

    public sealed override bool IsTerminal => false;
}

internal sealed partial class BoundWhileStatement : BoundLoopBase
{
    public BoundWhileStatement(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundExpression condition,
        BoundStatement body,
        LabelSymbol label
    )
        : base(semanticContext, syntax, body, label)
    {
        Condition = condition;
        if (condition.ContainsGenericParameters)
            ContainsGenericParameters = true;
    }

    public BoundExpression Condition { get; }
}

internal sealed partial class BoundLoopStatement(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    BoundStatement body,
    LabelSymbol label
) : BoundLoopBase(semanticContext, syntax, body, label);

internal sealed partial class BoundForStatement : BoundLoopBase
{
    public BoundForStatement(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundVariableDeclaration? variable,
        ImmutableArray<BoundExpression> initializers,
        BoundExpression? condition,
        ImmutableArray<BoundExpression> incrementors,
        BoundStatement body,
        LabelSymbol label
    )
        : base(semanticContext, syntax, body, label)
    {
        Variable = variable;
        Initializers = initializers;
        Condition = condition;
        Incrementors = incrementors;
        if (
            variable?.ContainsGenericParameters is true
            || initializers.Any(e => e.ContainsGenericParameters)
            || condition?.ContainsGenericParameters is true
            || incrementors.Any(e => e.ContainsGenericParameters)
        )
            ContainsGenericParameters = true;
    }

    public BoundVariableDeclaration? Variable { get; }

    public ImmutableArray<BoundExpression> Initializers { get; }

    public BoundExpression? Condition { get; }

    public ImmutableArray<BoundExpression> Incrementors { get; }
}

internal sealed partial class BoundBreakStatement(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    LabelSymbol label
) : BoundStatement(semanticContext, syntax)
{
    public LabelSymbol Label { get; init; } = label;

    public override bool IsTerminal => true;
}

internal sealed partial class BoundContinueStatement(
    ISemanticContext semanticContext,
    IBoundSource syntax,
    LabelSymbol label
) : BoundStatement(semanticContext, syntax)
{
    public LabelSymbol Label { get; init; } = label;

    public override bool IsTerminal => true;
}

internal sealed partial class BoundInitStatement : BoundStatement
{
    public BoundInitStatement(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundExpression target,
        ImmutableArray<BoundFieldInitializer> initializers
    )
        : base(semanticContext, syntax)
    {
        Target = target;
        Initializers = initializers;

        if (Target.ContainsGenericParameters)
        {
            ContainsGenericParameters = true;
        }

        if (initializers.Any(i => i.ContainsGenericParameters))
        {
            ContainsGenericParameters = true;
        }
    }

    public BoundExpression Target { get; }

    public ImmutableArray<BoundFieldInitializer> Initializers { get; }
    public override bool IsTerminal => false;
}
