using Prism.BoundTree;
using Prism.Compiler.Semantic;
using Prism.Compiler.Symbols;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Syntax;

namespace Prism.Compiler.Binding;

internal sealed class TerminalBinder(Compilation compilation) : Binder(compilation)
{
    protected override Symbol? ContainingSymbol => null;

    protected override bool IsGenericContext => false;

    protected override SyntaxNode? ScopeDesignator => null;

    public override Binder? GetBinder(SyntaxNode node) => null;

    public override BoundExpression? TryGetImplicitReceiver() => null;

    protected override void EnsureLocals()
    {
        // Do nothing
    }

    protected override void LookupLocal(
        LookupResult result,
        string name,
        int arity,
        LookupOptions options,
        bool diagnose = true
    ) { }

    public override LabelSymbol? LookupLoopLabel(string name) => null;

    protected override bool CheckAccessibility(
        Symbol symbol,
        TypeSymbol? accessThroughType,
        out bool failedThroughTypeCheck
    )
    {
        failedThroughTypeCheck = false;
        return AccessCheck.IsSymbolAccessible(symbol, Compilation.Assembly);
    }
}
