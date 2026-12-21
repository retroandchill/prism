using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Prism.BoundTree;
using Prism.BoundTree.Symbols;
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
    private BoundFunctionBody? _boundFunctionBody;

    public SubstitutedFunctionSymbol(
        NamedTypeSymbol containingType,
        FunctionSymbol originalDefinition,
        ISpecializationContext outerContext
    )
        : this(
            containingType,
            containingType.SubstitutionMap.RequireNonNull(),
            originalDefinition,
            outerContext: outerContext
        ) { }

    protected SubstitutedFunctionSymbol(
        MemberContainerSymbol containingSymbol,
        SubstitutionMap map,
        FunctionSymbol originalDefinition,
        FunctionSymbol? constructedFrom = null,
        ISpecializationContext? outerContext = null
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
        _specializationContext = new SpecializationContext(this, outerContext);
    }

    public SubstitutionMap SubstitutionMap
    {
        get
        {
            EnsureMapAndTypeParameters();
            return _lazyMap;
        }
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

        var newParameters = new ParameterSymbol[originalParameters.Length];
        foreach (var (i, param) in originalParameters.AsValueEnumerable().Index())
        {
            newParameters[i] = param.Substitute(PublicSymbol, _specializationContext);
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

    public override BoundFunctionBody GetBoundBody(CancellationToken cancellationToken = default)
    {
        return LazyComputation.LazyCompute(ref _boundFunctionBody, (this, cancellationToken), static t =>
        {
            var (@this, cancellationToken) = t;
            return @this.ComputeBoundFunctionBody(cancellationToken);
        });
    }

    private BoundFunctionBody ComputeBoundFunctionBody(CancellationToken cancellationToken)
    {
        var original = UnderlyingSymbol.GetBoundBody(cancellationToken);
        EnsureMapAndTypeParameters();
        if (!original.HasBody)
        {
            return new BoundFunctionBody(PublicSymbol, original.Location, original.Diagnostics);
        }

        var newBody = BoundSubstitutionRewriter.Rewrite(original.Body, _lazyMap, _specializationContext);
        var newAnalysis = BoundSubstitutionRewriter.Rewrite(original.Analysis, _lazyMap, _specializationContext);
        return new BoundFunctionBody(PublicSymbol, original.Location, newBody, newAnalysis, original.Diagnostics);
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

        if (ConstructedFrom == PublicSymbol)
            return hashCode.ToHashCode();

        foreach (var param in GenericArguments)
        {
            hashCode.Add(param.GetHashCode(kind));
        }

        return hashCode.ToHashCode();
    }

    private sealed class SpecializationContext(
        SubstitutedFunctionSymbol functionSymbol,
        ISpecializationContext? outerContext
    ) : ISpecializationContext
    {
        private readonly SubstitutedFunctionSymbol _functionSymbol = functionSymbol;

        private ConcurrentDictionary<Symbol, Symbol> SymbolMapping
        {
            get
            {
                if (field is not null)
                    return field;

                Interlocked.CompareExchange(
                    ref field,
                    new ConcurrentDictionary<Symbol, Symbol>(ReferenceEqualityComparer.Instance),
                    null
                );
                return field;
            }
        }

        public TSymbol? GetRemappedSymbol<TSymbol>(TSymbol originalSymbol)
            where TSymbol : Symbol
        {
            return originalSymbol switch
            {
                ParameterSymbol paramSymbol
                    when (paramSymbol.ContainingFunction?.OriginalDefinition == _functionSymbol.OriginalDefinition) =>
                    Unsafe.As<TSymbol>(_functionSymbol.Parameters[paramSymbol.Ordinal]),
                LabelSymbol label
                    when label.ContainingFunction.OriginalDefinition == _functionSymbol.OriginalDefinition => (TSymbol)
                    SymbolMapping.GetOrAdd(
                        label,
                        static (label, @this) =>
                            new SubstitutedLabelSymbol(
                                Unsafe.As<LabelSymbol>(label),
                                @this._functionSymbol.PublicSymbol
                            ).PublicSymbol,
                        this
                    ),
                VariableSymbol { IsLocal: true, ContainingFunction: var containingFunction } variable
                    when (containingFunction?.OriginalDefinition == _functionSymbol.OriginalDefinition) => (TSymbol)
                    SymbolMapping.GetOrAdd(
                        variable,
                        static (variable, @this) =>
                            Unsafe.As<VariableSymbol>(variable).Substitute(@this._functionSymbol.PublicSymbol, @this),
                        this
                    ),
                _ => outerContext?.GetRemappedSymbol(originalSymbol),
            };
        }
    }
}
