using System.Collections.Immutable;
using Prism.Semantic;
using Prism.Semantic.Symbols;

namespace Prism.BoundTree;

internal closed record BoundStatement : BoundNode
{
    protected BoundStatement(ISemanticContext semanticContext, IBoundSource syntax)
        : base(semanticContext, syntax) { }
}

internal sealed record BoundBlock : BoundStatement
{
    public BoundBlock(ISemanticContext semanticContext, IBoundSource syntax, ImmutableArray<BoundStatement> statements)
        : base(semanticContext, syntax)
    {
        Statements = statements;
    }

    public ImmutableArray<BoundStatement> Statements
    {
        get;
        init
        {
            field = value;
            if (value.Any(e => e.ContainsGenericParameters))
                ContainsGenericParameters = true;
        }
    }

    public override bool IsTerminal => false;
}

internal sealed record BoundVariableDeclaration : BoundStatement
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
    }

    public VariableSymbol Variable
    {
        get;
        init
        {
            field = value;
            if (value.Type.IsOrContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

    public BoundExpression? Initializer
    {
        get;
        init
        {
            field = value;
            if (value?.ContainsGenericParameters is true)
                ContainsGenericParameters = true;
        }
    }

    public override bool IsTerminal => false;
}

internal sealed record BoundExpressionStatement : BoundStatement
{
    public BoundExpressionStatement(ISemanticContext semanticContext, IBoundSource syntax, BoundExpression expression)
        : base(semanticContext, syntax)
    {
        Expression = expression;
    }

    public BoundExpression Expression { get; init; }

    public override bool IsTerminal => false;
}

internal sealed record BoundReturnStatement : BoundStatement
{
    public BoundReturnStatement(ISemanticContext semanticContext, IBoundSource syntax, BoundExpression? expression)
        : base(semanticContext, syntax)
    {
        Expression = expression;
    }

    public BoundExpression? Expression
    {
        get;
        init
        {
            field = value;
            if (value?.ContainsGenericParameters is true)
                ContainsGenericParameters = true;
        }
    }

    public override bool IsTerminal => Expression is null;
}

internal sealed record BoundIfStatement : BoundStatement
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
    }

    public BoundExpression Condition
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

    public BoundStatement ThenStatement
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

    public BoundStatement? ElseStatement
    {
        get;
        init
        {
            field = value;
            if (value?.ContainsGenericParameters is true)
                ContainsGenericParameters = true;
        }
    }

    public override bool IsTerminal => false;
}

internal closed record BoundLoopBase : BoundStatement
{
    protected BoundLoopBase(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundStatement loopBody,
        LabelSymbol label
    )
        : base(semanticContext, syntax)
    {
        Body = loopBody;
        Label = label;
    }

    public BoundStatement Body
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }

    public LabelSymbol Label { get; init; }

    public sealed override bool IsTerminal => false;
}

internal sealed record BoundWhileStatement : BoundLoopBase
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
    }

    public BoundExpression Condition
    {
        get;
        init
        {
            field = value;
            if (value.ContainsGenericParameters)
                ContainsGenericParameters = true;
        }
    }
}

internal sealed record BoundLoopStatement : BoundLoopBase
{
    public BoundLoopStatement(
        ISemanticContext semanticContext,
        IBoundSource syntax,
        BoundStatement loopBody,
        LabelSymbol label
    )
        : base(semanticContext, syntax, loopBody, label) { }
}

internal sealed record BoundForStatement : BoundLoopBase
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
    }

    public BoundVariableDeclaration? Variable
    {
        get;
        init
        {
            field = value;
            if (value?.ContainsGenericParameters is true)
                ContainsGenericParameters = true;
        }
    }

    public ImmutableArray<BoundExpression> Initializers
    {
        get;
        init
        {
            field = value;
            if (value.Any(e => e.ContainsGenericParameters))
                ContainsGenericParameters = true;
        }
    }

    public BoundExpression? Condition
    {
        get;
        init
        {
            field = value;
            if (value?.ContainsGenericParameters is true)
                ContainsGenericParameters = true;
        }
    }

    public ImmutableArray<BoundExpression> Incrementors
    {
        get;
        init
        {
            field = value;
            if (value.Any(e => e.ContainsGenericParameters))
                ContainsGenericParameters = true;
        }
    }
}

internal sealed record BoundBreakStatement : BoundStatement
{
    public BoundBreakStatement(ISemanticContext semanticContext, IBoundSource syntax, LabelSymbol label)
        : base(semanticContext, syntax)
    {
        Label = label;
    }

    public LabelSymbol Label { get; init; }

    public override bool IsTerminal => true;
}

internal sealed record BoundContinueStatement : BoundStatement
{
    public BoundContinueStatement(ISemanticContext semanticContext, IBoundSource syntax, LabelSymbol label)
        : base(semanticContext, syntax)
    {
        Label = label;
    }

    public LabelSymbol Label { get; init; }

    public override bool IsTerminal => true;
}
