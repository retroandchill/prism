using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;
using ZLinq;

namespace Prism.Compiler.Symbols.Substituted;

internal class SubstitutedFunctionSymbol : WrappedFunctionSymbol, IEquatableSymbolData
{
    private readonly SubstitutionMap _inputMap;
    private PublicationOnlyValue<TypeSymbol?> _receiverType;
    private ImmutableArray<GenericParameterSymbol> _genericParameters;
    private SubstitutionMap? _lazyMap;
    private ImmutableDictionary<SymbolCompareKind, int> _cachedHashCodes = [];
    private readonly SpecializationContext _specializationContext;

    protected SubstitutedFunctionSymbol(
        MemberContainerSymbol containingSymbol,
        SubstitutionMap map,
        FunctionSymbol originalDefinition,
        FunctionSymbol? constructedFrom
    )
        : base(originalDefinition)
    {
        Debug.Assert(originalDefinition.IsDefinition);
        ContainingMemberContainer = containingSymbol;
        _inputMap = map;
        if (constructedFrom is not null)
        {
            ConstructedFrom = constructedFrom;
            Debug.Assert(ReferenceEquals(constructedFrom.ConstructedFrom, constructedFrom));
            _genericParameters = constructedFrom.GenericParameters;
            _lazyMap = map;
        }
        else
        {
            ConstructedFrom = PublicSymbol;
        }
        _specializationContext = new SpecializationContext(PublicSymbol);
    }

    public sealed override Symbol ContainingSymbol => ContainingMemberContainer;

    public override MemberContainerSymbol ContainingMemberContainer { get; }

    public override TypeSymbol ReturnType
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                @this.EnsureMapAndTypeParameters();
                return @this._lazyMap.SubstituteType(@this.UnderlyingSymbol.ReturnType, @this._specializationContext);
            }); }
    }

    public override TypeSymbol? ReceiverType
    {
        get { return _receiverType.GetOrInitialize(this, static @this =>
            {
                @this.EnsureMapAndTypeParameters();
                var receiverType = @this.UnderlyingSymbol.ReceiverType;
                return receiverType is not null
                    ? @this._lazyMap.SubstituteType(receiverType, @this._specializationContext)
                    : null;
            }); }
    }

    public override ImmutableArray<ParameterSymbol> Parameters
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.SubstituteParameters()); }
    }

    private ImmutableArray<ParameterSymbol> SubstituteParameters()
    {
        var originalParameters = UnderlyingSymbol.Parameters;
        if (originalParameters.IsEmpty)
            return [];

        EnsureMapAndTypeParameters();
        var newParameters = new ParameterSymbol[originalParameters.Length];
        foreach (var (i, param) in originalParameters.AsValueEnumerable().Index())
        {
            newParameters[i] = new SubstitutedParameterSymbol(
                PublicSymbol,
                _lazyMap,
                param,
                _specializationContext
            ).PublicSymbol;
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(newParameters);
    }

    public override ImmutableArray<GenericParameterSymbol> GenericParameters
    {
        get
        {
            EnsureMapAndTypeParameters();
            return _genericParameters;
        }
    }

    [MemberNotNull(nameof(_lazyMap))]
    private void EnsureMapAndTypeParameters()
    {
        if (!ImmutableInterlocked.VolatileRead(ref _genericParameters).IsDefault)
        {
            Debug.Assert(_lazyMap is not null);
            return;
        }

        Debug.Assert(ReferenceEquals(ConstructedFrom, PublicSymbol));
        var (newMap, genericParameters) = _inputMap.WithAlphaRename(
            OriginalDefinition,
            PublicSymbol,
            false,
            _specializationContext
        );

        var prevMap = Interlocked.CompareExchange(ref _lazyMap, newMap, null);
        if (prevMap is not null)
        {
            genericParameters = prevMap.SubstituteGenericParameters(
                OriginalDefinition.GenericParameters,
                _specializationContext
            );
        }

        ImmutableInterlocked.InterlockedInitialize(ref _genericParameters, genericParameters);
        Debug.Assert(_lazyMap is not null);
    }

    public sealed override FunctionSymbol ConstructedFrom { get; }

    protected override FunctionSymbol GetOriginalDefinition()
    {
        return UnderlyingSymbol;
    }

    public bool EqualsSymbolData(ISymbolData other, SymbolCompareKind kind)
    {
        if (other is not (IFunctionSymbolData and IGenericSymbolData genericSymbolData))
            return false;

        if (OriginalDefinition != other.OriginalDefinition)
            return false;

        if (!Symbol.Equals(ContainingMemberContainer, other.ContainingMemberContainer, kind))
            return false;

        var selfIsDeclaration = ReferenceEquals(PublicSymbol, OriginalDefinition);
        var otherIsDeclaration = ReferenceEquals(other.PublicSymbol, other.OriginalDefinition);
        if (selfIsDeclaration || otherIsDeclaration)
        {
            return selfIsDeclaration && otherIsDeclaration;
        }

        foreach (var (i, param) in GenericArguments.AsValueEnumerable().Index())
        {
            if (!param.Equals(genericSymbolData.GenericArguments[i], kind))
                return false;
        }

        return true;
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        return ImmutableInterlocked.GetOrAdd(
            ref _cachedHashCodes,
            kind,
            static (k, @this) => @this.ComputeHashCode(k),
            this
        );
    }

    private int ComputeHashCode(SymbolCompareKind kind)
    {
        var hashCode = new HashCode();
        hashCode.Add(OriginalDefinition.GetHashCode(kind));
        hashCode.Add(ContainingSymbol.GetHashCode(kind));

        if (ConstructedFrom != PublicSymbol)
        {
            foreach (var param in GenericArguments)
            {
                hashCode.Add(param.GetHashCode(kind));
            }
        }

        return hashCode.ToHashCode();
    }

    private sealed class SpecializationContext(FunctionSymbol functionSymbol) : ISpecializationContext
    {
        public TSymbol? GetRemappedSymbol<TSymbol>(TSymbol originalSymbol)
            where TSymbol : Symbol
        {
            if (
                originalSymbol is ParameterSymbol paramSymbol
                && paramSymbol.ContainingFunction?.OriginalDefinition == functionSymbol.OriginalDefinition
            )
            {
                return Unsafe.As<TSymbol>(functionSymbol.Parameters[paramSymbol.Ordinal]);
            }

            return null;
        }
    }
}
