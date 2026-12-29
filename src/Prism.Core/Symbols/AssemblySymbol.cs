// @file AssemblySymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Cysharp.Text;
using Prism.Configuration;
using Prism.Utils;

namespace Prism.Symbols;

public abstract class AssemblySymbol : Symbol, IMetadataReferenceProvider
{
    internal abstract AssemblySymbol StandardLibrary { get; }

    public abstract AssemblyIdentity Identity { get; }

    public abstract TargetInfo TargetInfo { get; }

    public abstract NamespaceSymbol GlobalNamespace { get; }

    internal NamedTypeSymbol GetSpecialType(SpecialType specialType)
    {
        return StandardLibrary.GetDeclaredSpecialType(specialType);
    }

    protected abstract NamedTypeSymbol GetDeclaredSpecialType(SpecialType specialType);

    internal abstract NamedTypeSymbol? GetDeclaredWellKnownAttributeType(WellKnownAttribute attribute);

    internal NamedTypeSymbol? GetStdLibWellKnownAttributeType(WellKnownAttribute attribute)
    {
        return StandardLibrary.GetDeclaredWellKnownAttributeType(attribute);
    }

    private protected abstract AssemblyReferences References { get; }

    internal ImmutableArray<AssemblyIdentity> ReferencedAssemblies => References.Identities;

    internal ImmutableArray<AssemblySymbol> ReferencedAssemblySymbols => References.Symbols;

    internal ImmutableArray<UnifiedAssembly> UnifiedAssemblies => References.UnifiedAssemblies;

    internal IEnumerable<AssemblySymbol> GetAllReferencedAssemblies()
    {
        return ImmutableCollectionsMarshal
            .AsArray(ReferencedAssemblySymbols)
            .NullToEmpty()
            .SelectMany(a => a.GetAllReferenceAssembliesIncludingSelf());
    }

    private IEnumerable<AssemblySymbol> GetAllReferenceAssembliesIncludingSelf()
    {
        yield return this;

        foreach (var assembly in GetAllReferencedAssemblies())
        {
            yield return assembly;
        }
    }

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        builder.Append(Name);
    }
}
