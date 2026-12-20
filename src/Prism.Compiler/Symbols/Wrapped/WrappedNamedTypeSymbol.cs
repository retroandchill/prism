// @file WrappedNamedTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Wrapped;

internal abstract class WrappedNamedTypeSymbol
    : WrappedSymbol,
        INamedTypeSymbolData,
        IMemberContainerSymbolData,
        IGenericSymbolData<NamedTypeSymbol>
{
    private readonly NamedTypeMemberCache _memberCache;

    protected WrappedNamedTypeSymbol(NamedTypeSymbol underlyingSymbol)
        : base(underlyingSymbol)
    {
        PublicSymbol = new NamedTypeSymbol(this);
        _memberCache = new NamedTypeMemberCache(PublicSymbol);
    }

    protected new NamedTypeSymbol UnderlyingSymbol => Unsafe.As<NamedTypeSymbol>(base.UnderlyingSymbol);

    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;

    MemberContainerSymbol IMemberContainerSymbolData.PublicSymbol => PublicSymbol;

    public new NamedTypeSymbol PublicSymbol
    {
        get => Unsafe.As<NamedTypeSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    TypeSymbol ITypeSymbolData.OriginalDefinition => OriginalDefinition;
    public abstract ImmutableArray<NamedTypeSymbol> LookupNestedTypes(string name);

    public abstract ImmutableArray<TypeAliasSymbol> LookupTypeAliases(string name);

    public abstract ImmutableArray<VariableSymbol> LookupFields(string name);

    public abstract ImmutableArray<FunctionSymbol> LookupMethods(string name);

    public abstract ImmutableArray<EnumOrdinalSymbol> LookupEnumOrdinals(string name);

    public abstract ImmutableArray<ParameterSymbol> LookupAttributeParameters(string name);

    public new NamedTypeSymbol OriginalDefinition => GetOriginalDefinition();

    protected abstract override NamedTypeSymbol GetOriginalDefinition();

    public virtual NamedTypeKind Kind => UnderlyingSymbol.Kind;

    public virtual TypeSizeKind SizeKind => UnderlyingSymbol.SizeKind;
    public virtual bool IsDefaultConstructible => UnderlyingSymbol.IsDefaultConstructible;

    public virtual ImmutableArray<TypeSymbol> Concepts => UnderlyingSymbol.Concepts;
    public virtual bool IsGeneric => UnderlyingSymbol.IsGeneric;
    public virtual bool IsConcrete => UnderlyingSymbol.IsConcrete;
    public virtual int Arity => UnderlyingSymbol.Arity;
    public abstract ImmutableArray<GenericParameterSymbol> GenericParameters { get; }

    public ImmutableArray<GenericArgument> GenericArguments
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeGenericArguments()); }
        protected init;
    }

    protected virtual ImmutableArray<GenericArgument> ComputeGenericArguments()
    {
        return [.. GenericParameters.Select(p => (GenericArgument)p)];
    }

    public virtual NamedTypeSymbol ConstructedFrom => PublicSymbol;

    public virtual NamedTypeSymbol Construct(params ImmutableArray<GenericArgument> arguments)
    {
        return SymbolConstruction.Construct(PublicSymbol, arguments);
    }

    public abstract ImmutableArray<NamedTypeSymbol> NestedTypes { get; }
    public abstract ImmutableArray<TypeAliasSymbol> TypeAliases { get; }
    public abstract ImmutableArray<VariableSymbol> Fields { get; }
    public abstract ImmutableArray<FunctionSymbol> Methods { get; }
    public abstract ImmutableArray<PropertySymbol> Properties { get; }

    public abstract ImmutableArray<EnumOrdinalSymbol> EnumOrdinals { get; }

    public abstract ImmutableArray<ParameterSymbol> AttributeParameters { get; }

    public abstract ImmutableArray<Symbol> GetMembers();
    public abstract ImmutableArray<Symbol> GetMembers(string name);
    public abstract ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name);

    public ImmutableArray<TSymbol> GetMembers<TSymbol>()
        where TSymbol : Symbol
    {
        return _memberCache.GetMembers<TSymbol>();
    }

    public ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
        where TSymbol : Symbol
    {
        return _memberCache.GetMembersByName<TSymbol>(name);
    }
}
