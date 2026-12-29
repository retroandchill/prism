// @file NamespaceSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Cysharp.Text;

namespace Prism.Symbols;

public enum NamespaceKind
{
    Assembly,
    Compilation,
}

public abstract class NamespaceSymbol : MemberContainerSymbol
{
    public bool IsGlobal => Name == CommonNames.Global;

    public abstract NamespaceKind NamespaceKind { get; }

    public abstract ImmutableArray<NamespaceSymbol> NestedNamespaces { get; }

    public abstract ImmutableArray<NamedTypeSymbol> Types { get; }

    public abstract ImmutableArray<TypeAliasSymbol> TypeAliases { get; }

    public abstract ImmutableArray<VariableSymbol> GlobalVariables { get; }

    public abstract ImmutableArray<FunctionSymbol> Functions { get; }

    public virtual Compilation? ContainingCompilation => null;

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
