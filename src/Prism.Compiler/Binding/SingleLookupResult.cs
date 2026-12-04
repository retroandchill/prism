using System.Diagnostics;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Binding;

internal readonly struct SingleLookupResult
{
    public LookupResultKind Kind { get; }

    public Symbol? Symbol { get; }

    public DiagnosticInfo? Error { get; }

    public SingleLookupResult(LookupResultKind kind, Symbol? symbol, DiagnosticInfo? error = null)
    {
        Debug.Assert(symbol is not null || kind == LookupResultKind.Empty);
        Kind = kind;
        Symbol = symbol;
        Error = error;
    }
}
