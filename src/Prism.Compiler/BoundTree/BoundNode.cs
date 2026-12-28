using System.Diagnostics;
using Prism.Semantic;

namespace Prism.BoundTree;

internal closed class BoundNode(ISemanticContext semanticContext, IBoundSource syntax)
{
    [Flags]
    private enum BoundNodeFlags : ushort
    {
        None = 0,
        HasErrors = 1 << 0,
        CompilerGenerated = 1 << 1,
        ContainsGenericParameters = 1 << 2,
    }

    public ISemanticContext SemanticContext { get; } = semanticContext;

    public IBoundSource Syntax { get; } = syntax;

    public SourceLocation Location => Syntax.Location;

    public abstract bool IsTerminal { get; }

    private readonly BoundNodeFlags _flags = BoundNodeFlags.None;

    public bool HasAnyErrors
    {
        get
        {
            if (HasErrors || Syntax is { HasErrors: true })
            {
                return true;
            }

            return this is BoundExpression { Type.IsErrorType: true };
        }
    }

    public bool HasErrors
    {
        get => _flags.HasFlag(BoundNodeFlags.HasErrors);
        init
        {
            if (value)
            {
                _flags |= BoundNodeFlags.HasErrors;
            }
            else
            {
                Debug.Assert(!_flags.HasFlag(BoundNodeFlags.HasErrors), "Can't remove the HasErrors flag");
            }
        }
    }

    public bool WasCompilerGenerated
    {
        get => _flags.HasFlag(BoundNodeFlags.CompilerGenerated);
        init
        {
            if (value)
            {
                _flags |= BoundNodeFlags.CompilerGenerated;
            }
            else
            {
                Debug.Assert(
                    !_flags.HasFlag(BoundNodeFlags.CompilerGenerated),
                    "Can't remove the CompilerGenerated flag"
                );
            }
        }
    }

    public bool ContainsGenericParameters
    {
        get => _flags.HasFlag(BoundNodeFlags.ContainsGenericParameters);
        init
        {
            if (value)
            {
                _flags |= BoundNodeFlags.ContainsGenericParameters;
            }
            else
            {
                Debug.Assert(
                    !_flags.HasFlag(BoundNodeFlags.ContainsGenericParameters),
                    "Can't remove the ContainsGenericParameters flag"
                );
            }
        }
    }

    public abstract BoundNode WithErrors();
}
