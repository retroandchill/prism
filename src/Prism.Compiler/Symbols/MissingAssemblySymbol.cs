// @file MissingAssemblySymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Compiler.Symbols.Error;
using Prism.Configuration;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols;

internal sealed class MissingAssemblySymbol : IAssemblySymbolData, IEquatableSymbolData
{
    public MissingAssemblySymbol(AssemblyIdentity identity, TargetInfo targetInfo)
    {
        Identity = identity;
        TargetInfo = targetInfo;
        PublicSymbol = new AssemblySymbol(this);
        GlobalNamespace = new MissingGlobalNamespace(PublicSymbol).PublicSymbol;
    }

    public AssemblySymbol PublicSymbol { get; }
    Symbol ISymbolData.PublicSymbol => PublicSymbol;

    public string Name => Identity.Name;

    public Symbol? ContainingSymbol => null;
    public AssemblyIdentity Identity { get; }
    public TargetInfo TargetInfo { get; }
    public AssemblySymbol StandardLibrary => PublicSymbol;
    public AssemblyReferences References => AssemblyReferences.Empty;
    public NamespaceSymbol GlobalNamespace { get; }

    public NamedTypeSymbol GetDeclaredSpecialType(SpecialType specialType)
    {
        return new ErrorTypeSymbol(specialType.BuiltInTypeName).PublicSymbol;
    }

    public bool EqualsSymbolData(ISymbolData other, SymbolCompareKind kind)
    {
        return other is MissingAssemblySymbol otherAssembly
            && otherAssembly.Identity == Identity
            && otherAssembly.TargetInfo == TargetInfo;
    }

    public int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(Identity, TargetInfo);
    }
}

internal sealed class MissingGlobalNamespace : INamespaceSymbolData
{
    public MissingGlobalNamespace(AssemblySymbol containingAssembly)
    {
        ContainingAssembly = containingAssembly;
        PublicSymbol = new NamespaceSymbol(this);
    }

    public NamespaceSymbol PublicSymbol { get; }
    public ImmutableArray<NamespaceSymbol> NestedNamespaces => [];
    public ImmutableArray<NamedTypeSymbol> Types => [];
    public ImmutableArray<TypeAliasSymbol> TypeAliases => [];
    public ImmutableArray<VariableSymbol> GlobalVariables => [];
    public ImmutableArray<FunctionSymbol> Functions => [];
    Symbol ISymbolData.PublicSymbol => PublicSymbol;
    MemberContainerSymbol IMemberContainerSymbolData.PublicSymbol => PublicSymbol;

    public string Name => CommonNames.Global;

    public Symbol ContainingSymbol => ContainingAssembly;
    public AssemblySymbol ContainingAssembly { get; }
    public TypeSymbol? ContainingType => null;
    public NamespaceSymbol? ContainingNamespace => null;
    public MemberContainerSymbol? ContainingMemberContainer => null;

    public ImmutableArray<Symbol> GetMembers() => [];

    public ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name) => [];

    public ImmutableArray<TSymbol> GetMembers<TSymbol>()
        where TSymbol : Symbol => [];

    public ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
        where TSymbol : Symbol => [];

    public NamespaceKind NamespaceKind => NamespaceKind.Assembly;
}
