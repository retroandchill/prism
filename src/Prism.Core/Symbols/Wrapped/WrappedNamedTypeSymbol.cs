// @file WrappedNamedTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Syntax;
using Prism.Text;
using Prism.Utils;

namespace Prism.Symbols.Wrapped;

internal abstract class WrappedNamedTypeSymbol : NamedTypeSymbol
{
    private readonly NamedTypeMemberCache _memberCache;

    protected WrappedNamedTypeSymbol(NamedTypeSymbol underlyingSymbol, ImmutableArray<GenericArgument> genericArguments)
    {
        UnderlyingSymbol = underlyingSymbol;
        _memberCache = new NamedTypeMemberCache(this);
        GenericArguments = genericArguments.NullToEmpty();
    }

    protected NamedTypeSymbol UnderlyingSymbol { get; }

    public override string Name => UnderlyingSymbol.Name;
    public override string MetadataName => UnderlyingSymbol.MetadataName;
    public override Symbol? ContainingSymbol => UnderlyingSymbol.ContainingSymbol;

    public override ImmutableArray<Location> Locations => UnderlyingSymbol.Locations;

    public override DeclaredVisibility DeclaredVisibility => UnderlyingSymbol.DeclaredVisibility;
    public override bool IsFileLocal => UnderlyingSymbol.IsFileLocal;
    public override bool IsImplicitlyDeclared => UnderlyingSymbol.IsImplicitlyDeclared;

    public override bool IsDefinedInSourceTree(ISourceDocument tree, TextSpan? definedWithin)
    {
        return UnderlyingSymbol.IsDefinedInSourceTree(tree, definedWithin);
    }

    public override ImmutableArray<AttributeData> GetAttributes()
    {
        return UnderlyingSymbol.GetAttributes();
    }

    internal override Compilation? DeclaringCompilation => UnderlyingSymbol.DeclaringCompilation;
    public override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences =>
        UnderlyingSymbol.DeclaringSyntaxReferences;

    protected abstract override NamedTypeSymbol GetOriginalDefinition();

    public override NamedTypeKind Kind => UnderlyingSymbol.Kind;

    public override TypeSizeKind SizeKind => UnderlyingSymbol.SizeKind;
    public override bool IsDefaultConstructible => UnderlyingSymbol.IsDefaultConstructible;
    public override SpecialOperationKind DestructorKind => UnderlyingSymbol.DestructorKind;

    public override ImmutableArray<TypeSymbol> Concepts => UnderlyingSymbol.Concepts;
    public override bool IsGeneric => UnderlyingSymbol.IsGeneric;
    public override bool IsConcrete => UnderlyingSymbol.IsConcrete;
    public override int Arity => UnderlyingSymbol.Arity;

    public override ImmutableArray<GenericArgument> GenericArguments
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeGenericArguments()); }
    }

    protected virtual ImmutableArray<GenericArgument> ComputeGenericArguments()
    {
        return [.. GenericParameters.Select(p => (GenericArgument)p)];
    }

    public abstract override ImmutableArray<EnumOrdinalSymbol> EnumOrdinals { get; }

    public abstract override ImmutableArray<ParameterSymbol> AttributeParameters { get; }

    public abstract override ImmutableArray<Symbol> GetMembers();
    public abstract override ImmutableArray<Symbol> GetMembers(string name);
    public abstract override ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name);

    public sealed override ImmutableArray<TSymbol> GetMembers<TSymbol>()
    {
        return _memberCache.GetMembers<TSymbol>();
    }

    public sealed override ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
    {
        return _memberCache.GetMembersByName<TSymbol>(name);
    }
}
