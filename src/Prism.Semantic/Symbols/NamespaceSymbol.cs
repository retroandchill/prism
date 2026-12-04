// @file NamespaceSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Semantic.Symbols.Data;
using ZLinq;

namespace Prism.Semantic.Symbols;

public sealed class NamespaceSymbol : MemberContainerSymbol
{
    internal NamespaceSymbol(INamespaceSymbolData data)
        : base(data) { }

    internal new INamespaceSymbolData Data => Unsafe.As<INamespaceSymbolData>(base.Data);

    public bool IsGlobal => Name == CommonNames.Global;

    public NamespaceKind NamespaceKind => Data.NamespaceKind;

    public ImmutableArray<NamespaceSymbol> NestedNamespaces => Data.NestedNamespaces;

    public ImmutableArray<NamedTypeSymbol> Types => Data.Types;

    public ImmutableArray<TypeAliasSymbol> TypeAliases => Data.TypeAliases;

    public ImmutableArray<VariableSymbol> GlobalVariables => Data.GlobalVariables;

    public ImmutableArray<FunctionSymbol> Functions => Data.Functions;

    public NamespaceSymbol? GetNestedNamespace(string name)
    {
        return GetMembers<NamespaceSymbol>(name).FirstOrDefault();
    }

    public NamespaceSymbol? GetNestedNamespace(ReadOnlySpan<char> name)
    {
        return GetMembers<NamespaceSymbol>(name).FirstOrDefault();
    }

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        if (ContainingNamespace is { IsGlobal: false } owner)
        {
            owner.WriteDisplayString(ref builder);
            builder.Append("::");
        }

        builder.Append(Name);
    }
}
