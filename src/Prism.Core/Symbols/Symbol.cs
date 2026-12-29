// @file Symbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Binding;
using Prism.Syntax;
using Prism.Text;

namespace Prism.Symbols;

public closed class Symbol : IEquatable<Symbol>
{
    public abstract string Name { get; }

    public virtual string MetadataName => Name;

    public virtual DeclaredVisibility DeclaredVisibility => DeclaredVisibility.NotApplicable;

    public virtual bool IsFileLocal => false;

    public virtual ImmutableArray<Location> Locations => [];

    public virtual ImmutableArray<SyntaxReference> DeclaringSyntaxReferences => [];

    internal virtual Compilation? DeclaringCompilation => null;

    internal virtual SubstitutionMap? SubstitutionMap => null;

    public Location FirstLocation()
    {
        return TryGetFirstLocation() ?? throw new InvalidOperationException("Symbol has no locations");
    }

    public Location? TryGetFirstLocation()
    {
        return Locations.Length > 0 ? Locations[0] : null;
    }

    public Location FirstLocationOrNone()
    {
        return TryGetFirstLocation() ?? Location.None;
    }

    public virtual bool IsImplicitlyDeclared => false;

    public abstract Symbol? ContainingSymbol { get; }

    public virtual AssemblySymbol? ContainingAssembly
    {
        get
        {
            var containing = ContainingSymbol;
            var container = containing as AssemblySymbol;
            return ReferenceEquals(containing, container) ? container : containing?.ContainingAssembly;
        }
    }

    public virtual NamespaceSymbol? ContainingNamespace
    {
        get
        {
            var containing = ContainingSymbol;
            var container = containing as NamespaceSymbol;
            return ReferenceEquals(containing, container) ? container : containing?.ContainingNamespace;
        }
    }

    public virtual NamedTypeSymbol? ContainingType
    {
        get
        {
            var containing = ContainingSymbol;
            var container = containing as NamedTypeSymbol;
            return ReferenceEquals(containing, container) ? container : containing?.ContainingType;
        }
    }

    public virtual MemberContainerSymbol? ContainingMemberContainer
    {
        get
        {
            var containing = ContainingSymbol;
            var container = containing as MemberContainerSymbol;
            return ReferenceEquals(containing, container) ? container : containing?.ContainingMemberContainer;
        }
    }

    public Symbol OriginalDefinition => GetOriginalDefinition();

    protected virtual Symbol GetOriginalDefinition()
    {
        return this;
    }

    public bool IsDefinition => this == OriginalDefinition;

    public virtual ImmutableArray<AttributeData> GetAttributes()
    {
        return [];
    }

    public virtual bool IsDefinedInSourceTree(ISourceDocument tree, TextSpan? definedWithin)
    {
        return false;
    }

    internal LexicalSortKey GetLexicalSortKey()
    {
        var firstLocation = TryGetFirstLocation();
        if (firstLocation is null)
            return LexicalSortKey.NotInSource;

        var declaringCompilation = DeclaringCompilation;
        Debug.Assert(declaringCompilation is not null);
        return new LexicalSortKey((SourceLocation)firstLocation, declaringCompilation);
    }

    private protected virtual bool IsCompletable => false;

    internal virtual void ForceComplete(
        SourceLocation? location,
        Predicate<Symbol>? filter,
        CancellationToken cancellationToken
    )
    {
        Debug.Assert(!IsCompletable);
    }

    internal virtual bool IsComplete(CompletionPart part)
    {
        Debug.Assert(!IsCompletable);
        return true;
    }

    private protected static void ForceCompleteMemberConditionally(
        SourceLocation? location,
        Predicate<Symbol>? predicate,
        Symbol member,
        CancellationToken cancellationToken
    )
    {
        if (
            location is null
            || member.IsDefinedInSourceTree(location.SyntaxTree, location.SourceSpan)
                && predicate?.Invoke(member) != false
        )
        {
            member.ForceComplete(location, predicate, cancellationToken);
        }
    }

    private protected void AddDeclarationDiagnostics(BindingContext diagnostics)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);
        compilation.DeclarationDiagnostics.AddRange(diagnostics.AccumulatedDiagnostics);
    }

    public abstract void WriteDisplayString(ref Utf16ValueStringBuilder builder);

    public string ToDisplayString()
    {
        var builder = ZString.CreateStringBuilder();
        try
        {
            WriteDisplayString(ref builder);
            return builder.ToString();
        }
        finally
        {
            builder.Dispose();
        }
    }

    public override string ToString() => ToDisplayString();

    public override bool Equals(object? obj)
    {
        return Equals(obj as Symbol);
    }

    public bool Equals(Symbol? other)
    {
        return other is not null && Equals(other, SymbolCompareKind.ConsiderEverything);
    }

    public static bool Equals(
        Symbol? left,
        Symbol? right,
        SymbolCompareKind kind = SymbolCompareKind.ConsiderEverything
    )
    {
        if (ReferenceEquals(left, right))
            return true;

        if (left is null)
        {
            return right is null;
        }

        return left.Equals(right, kind);
    }

    public bool Equals(Symbol? other, SymbolCompareKind kind)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null && EqualsCore(other, kind);
    }

    protected virtual bool EqualsCore(Symbol other, SymbolCompareKind kind)
    {
        return false;
    }

    public override int GetHashCode()
    {
        return GetHashCode(SymbolCompareKind.ConsiderEverything);
    }

    public virtual int GetHashCode(SymbolCompareKind kind)
    {
        return RuntimeHelpers.GetHashCode(this);
    }

    public static bool operator ==(Symbol? left, Symbol? right)
    {
        if (ReferenceEquals(left, right))
            return true;

        return left is not null && left.Equals(right);
    }

    public static bool operator !=(Symbol? left, Symbol? right)
    {
        return !(left == right);
    }
}
