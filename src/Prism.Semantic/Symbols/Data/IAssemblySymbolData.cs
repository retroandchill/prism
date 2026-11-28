// @file IAssemblySymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Configuration;

namespace Prism.Semantic.Symbols.Data;

internal interface IAssemblySymbolData : ISymbolData
{
    new AssemblySymbol PublicSymbol { get; }
    AssemblyIdentity Identity { get; }

    TargetInfo TargetInfo { get; }

    AssemblySymbol StandardLibrary { get; }

    AssemblyReferences References { get; }

    NamespaceSymbol GlobalNamespace { get; }

    NamedTypeSymbol GetDeclaredSpecialType(SpecialType specialType);
}
