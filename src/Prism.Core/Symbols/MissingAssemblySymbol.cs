// @file MissingAssemblySymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Configuration;
using Prism.Symbols.Error;

namespace Prism.Symbols;

internal sealed class MissingAssemblySymbol : AssemblySymbol
{
    public MissingAssemblySymbol(AssemblyIdentity identity, TargetInfo targetInfo)
    {
        Identity = identity;
        TargetInfo = targetInfo;
        GlobalNamespace = new MissingGlobalNamespace(this);
    }

    public override string Name => Identity.Name;

    public override Symbol? ContainingSymbol => null;
    public override AssemblyIdentity Identity { get; }
    public override TargetInfo TargetInfo { get; }
    internal override AssemblySymbol StandardLibrary => this;
    private protected override AssemblyReferences References => AssemblyReferences.Empty;
    public override NamespaceSymbol GlobalNamespace { get; }

    protected override NamedTypeSymbol GetDeclaredSpecialType(SpecialType specialType)
    {
        return new ErrorTypeSymbol(specialType.BuiltInTypeName);
    }

    internal override NamedTypeSymbol? GetDeclaredWellKnownAttributeType(WellKnownAttribute attribute) => null;

    protected override bool EqualsCore(Symbol other, SymbolCompareKind kind)
    {
        return other is MissingAssemblySymbol otherAssembly
            && otherAssembly.Identity == Identity
            && otherAssembly.TargetInfo == TargetInfo;
    }

    public override int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(Identity, TargetInfo);
    }
}

internal sealed class MissingGlobalNamespace(AssemblySymbol containingAssembly) : NamespaceSymbol
{
    public override ImmutableArray<NamespaceSymbol> NestedNamespaces => [];
    public override ImmutableArray<NamedTypeSymbol> Types => [];
    public override ImmutableArray<TypeAliasSymbol> TypeAliases => [];
    public override ImmutableArray<VariableSymbol> GlobalVariables => [];
    public override ImmutableArray<FunctionSymbol> Functions => [];

    public override string Name => CommonNames.Global;

    public override Symbol ContainingSymbol => ContainingAssembly;
    public override AssemblySymbol ContainingAssembly { get; } = containingAssembly;
    public override NamedTypeSymbol? ContainingType => null;
    public override NamespaceSymbol? ContainingNamespace => null;
    public override MemberContainerSymbol? ContainingMemberContainer => null;

    public override ImmutableArray<Symbol> GetMembers() => [];

    public override ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name) => [];

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>() => [];

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name) => [];

    public override NamespaceKind NamespaceKind => NamespaceKind.Assembly;
}
