// @file ISymbolWrapper.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cysharp.Text;
using Prism.Text;

namespace Prism.Semantic.Symbols;

public interface ISymbolWrapper<T> : IEquatable<T>
    where T : struct, ISymbolWrapper<T>
{
    Symbol WrappedSymbol { get; }

    T OriginalDefinition { get; }
}

public static class SymbolWrapperExtensions
{
    extension<T>(T symbol)
        where T : struct, ISymbolWrapper<T>
    {
        public string Name => symbol.WrappedSymbol.Name;

        public string MetadataName => symbol.WrappedSymbol.MetadataName;

        public DeclaredVisibility Visibility => symbol.WrappedSymbol.DeclaredVisibility;

        public ImmutableArray<Location> Locations => symbol.WrappedSymbol.Locations;

        public Location FirstLocation() => symbol.WrappedSymbol.FirstLocation();

        public Location? TryGetFirstLocation() => symbol.WrappedSymbol.TryGetFirstLocation();

        public Location FirstLocationOrNone() => symbol.WrappedSymbol.FirstLocationOrNone();

        public bool IsImplicitlyDeclared => symbol.WrappedSymbol.IsImplicitlyDeclared;

        public Symbol? ContainingSymbol => symbol.WrappedSymbol.ContainingSymbol;

        public AssemblySymbol? ContainingAssembly => symbol.WrappedSymbol.ContainingAssembly;

        public NamespaceSymbol? ContainingNamespace => symbol.WrappedSymbol.ContainingNamespace;

        public TypeSymbol? ContainingType => symbol.WrappedSymbol.ContainingType;

        public MemberContainerSymbol? ContainingMemberContainer =>
            symbol.WrappedSymbol.ContainingMemberContainer;

        public ImmutableArray<AttributeData> GetAttributes() =>
            symbol.WrappedSymbol.GetAttributes();

        public bool IsDefinedInSourceTree(ISourceDocument tree, TextSpan? definedWithin)
        {
            return symbol.WrappedSymbol.IsDefinedInSourceTree(tree, definedWithin);
        }

        internal void ForceComplete(
            SourceLocation? location,
            Predicate<Symbol>? filter,
            CancellationToken cancellationToken
        )
        {
            symbol.WrappedSymbol.ForceComplete(location, filter, cancellationToken);
        }

        internal bool IsComplete(CompletionPart part) => symbol.WrappedSymbol.IsComplete(part);

        public void WriteDisplayString(ref Utf16ValueStringBuilder builder)
        {
            symbol.WrappedSymbol.WriteDisplayString(ref builder);
        }

        public string ToDisplayString() => symbol.WrappedSymbol.ToDisplayString();

        public bool Equals(Symbol? other, SymbolCompareKind kind) =>
            symbol.WrappedSymbol.Equals(other, kind);

        public int GetHashCode(SymbolCompareKind kind) => symbol.WrappedSymbol.GetHashCode(kind);
    }
}
