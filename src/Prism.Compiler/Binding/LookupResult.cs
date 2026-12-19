// @file LookupResult.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.ObjectPool;
using Prism.Compiler.Diagnostics;
using Prism.Compiler.Symbols;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Utils;

namespace Prism.Compiler.Binding;

internal sealed class LookupResult : IDisposable
{
    private readonly ObjectPool<LookupResult> _pool;

    private static readonly ObjectPool<LookupResult> StaticPool = CreatePool();

    private LookupResult(ObjectPool<LookupResult> pool)
    {
        _pool = pool;
    }

    public static LookupResult Get() => StaticPool.Get();

    public LookupResultKind Kind { get; private set; }

    public List<Symbol> Symbols { get; } = [];

    public Symbol? SingleSymbol => Symbols.Count == 1 ? Symbols[0] : null;

    public TypeSymbol? AccessThroughType { get; set; }

    public DiagnosticInfo? Error { get; private set; }

    public bool IsClear => Kind == LookupResultKind.Empty && Symbols.Count == 0 && Error == null;

    public void Clear()
    {
        Kind = LookupResultKind.Empty;
        Symbols.Clear();
        AccessThroughType = null;
        Error = null;
    }

    public bool IsMultiViable => Kind == LookupResultKind.Viable;

    [MemberNotNullWhen(true, nameof(SingleSymbol))]
    public bool IsSingleViable => Kind == LookupResultKind.Viable && Symbols.Count == 1;

    public static SingleLookupResult Good(Symbol symbol)
    {
        return new SingleLookupResult(LookupResultKind.Viable, symbol);
    }

    public static SingleLookupResult WrongArity(Symbol symbol, DiagnosticInfo? error)
    {
        return new SingleLookupResult(LookupResultKind.WrongArity, symbol, error);
    }

    public static SingleLookupResult WrongKind(Symbol symbol, DiagnosticInfo? error)
    {
        return new SingleLookupResult(LookupResultKind.WrongKind, symbol, error);
    }

    public static SingleLookupResult NotInvocable(Symbol symbol, bool diagnose)
    {
        var diagnosticInfo = diagnose ? DiagnosticInfo.NoCallOperatorDefined(symbol) : null;
        return new SingleLookupResult(LookupResultKind.NotInvocable, symbol, diagnosticInfo);
    }

    public static SingleLookupResult NotConstructible(TypeSymbol symbol, bool diagnose)
    {
        var diagnosticInfo = diagnose ? DiagnosticInfo.NotCreatable(symbol) : null;
        return new SingleLookupResult(LookupResultKind.NotCreatable, symbol, diagnosticInfo);
    }

    public static SingleLookupResult NotAttributeType(TypeSymbol symbol, bool diagnose)
    {
        var diagnosticInfo = diagnose ? DiagnosticInfo.TypeIsNotAttribute(symbol) : null;
        return new SingleLookupResult(LookupResultKind.NotCreatable, symbol, diagnosticInfo);
    }

    public static SingleLookupResult NotUsableAtRuntime(TypeSymbol symbol, bool diagnose)
    {
        var diagnosticInfo = diagnose ? DiagnosticInfo.TypeIsNotUsableAtRuntime(symbol) : null;
        return new SingleLookupResult(LookupResultKind.NotCreatable, symbol, diagnosticInfo);
    }

    public static SingleLookupResult Empty()
    {
        return new SingleLookupResult(LookupResultKind.Empty, null);
    }

    public static SingleLookupResult Inaccessible(Symbol symbol, DiagnosticInfo? error)
    {
        return new SingleLookupResult(LookupResultKind.Inaccessible, symbol, error);
    }

    public static SingleLookupResult StaticInstanceMismatch(Symbol symbol, DiagnosticInfo? error)
    {
        return new SingleLookupResult(LookupResultKind.Inaccessible, symbol, error);
    }

    public void SetFrom(SingleLookupResult other)
    {
        Kind = other.Kind;
        Symbols.Clear();
        Symbols.AddIfNotNull(other.Symbol);
        Error = other.Error;
    }

    public void SetFrom(LookupResult other)
    {
        Kind = other.Kind;
        Symbols.Clear();
        Symbols.AddRange(other.Symbols);
        Error = other.Error;
    }

    public void SetFrom(DiagnosticInfo error)
    {
        Clear();
        Error = error;
    }

    public void MergePrioritized(LookupResult other)
    {
        if (other.Kind > Kind)
        {
            SetFrom(other);
        }
    }

    public void MergeEqual(LookupResult other)
    {
        if (Kind > other.Kind)
            return;

        if (other.Kind > Kind)
        {
            SetFrom(other);
            return;
        }

        if (Kind == LookupResultKind.Viable)
        {
            Symbols.AddRange(other.Symbols);
        }
    }

    public void MergeEqual(SingleLookupResult other)
    {
        if (Kind > other.Kind)
        {
            return;
        }

        if (other.Kind > Kind)
        {
            SetFrom(other);
            return;
        }

        if (Kind == LookupResultKind.WrongArity && other.Kind == LookupResultKind.WrongArity)
        {
            if (IsNonGenericVersusGeneric(other.Symbol, SingleSymbol))
            {
                return;
            }

            if (IsNonGenericVersusGeneric(SingleSymbol, other.Symbol))
            {
                SetFrom(other);
                return;
            }
        }

        Symbols.AddIfNotNull(other.Symbol);

        return;

        static bool IsNonGenericVersusGeneric(Symbol? left, Symbol? right)
        {
            return left.GetArity() == 0 && right.GetArity() > 0;
        }
    }

    public void Dispose()
    {
        _pool.Return(this);
    }

    private static ObjectPool<LookupResult> CreatePool()
    {
        var provider = new DefaultObjectPoolProvider();
        return provider.Create(new ContextObjectPolicy(() => new LookupResult(StaticPool)));
    }

    private sealed class ContextObjectPolicy(Func<LookupResult> factory) : IPooledObjectPolicy<LookupResult>
    {
        public LookupResult Create()
        {
            return factory();
        }

        public bool Return(LookupResult obj)
        {
            obj.Clear();
            return true;
        }
    }
}
