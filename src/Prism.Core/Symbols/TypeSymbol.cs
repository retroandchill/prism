// @file TypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Prism.Semantic;
using Prism.Semantic.Layout;

namespace Prism.Symbols;

public enum TypeSizeKind : byte
{
    Fixed,
    Dynamic,
    SizedByConstraint,
    Indeterminate,
}

public closed class TypeSymbol : MemberContainerSymbol
{
    public virtual SpecialType SpecialType => SpecialType.None;

    public virtual bool IsErrorType => false;

    public virtual bool IsAttribute => false;

    public virtual bool IsNullType => false;

    internal virtual bool IsPartial => false;

    public bool IsVoid => SpecialType == SpecialType.Void;

    public abstract TypeSizeKind SizeKind { get; }

    public bool IsFixedSize => SizeKind == TypeSizeKind.Fixed;
    public bool IsDynamicallySized => SizeKind == TypeSizeKind.Dynamic;

    public bool IsConsideredSize => SizeKind is TypeSizeKind.Fixed or TypeSizeKind.SizedByConstraint;

    public bool HasConcreteLayout => SizeKind == TypeSizeKind.Fixed;

    public abstract bool IsDefaultConstructible { get; }

    public bool IsTriviallyDestructible => DestructorKind == SpecialOperationKind.Trivial;

    public abstract SpecialOperationKind DestructorKind { get; }

    public virtual bool IsOrContainsGenericParameters => false;

    public virtual ImmutableArray<TypeSymbol> AllConcepts => [];

    public new TypeSymbol OriginalDefinition => GetOriginalDefinition();

    protected abstract override TypeSymbol GetOriginalDefinition();

    public TypeLayout GetLayout(CancellationToken cancellationToken = default)
    {
        return TryGetLayout(cancellationToken) ?? throw new InvalidOperationException("Cannot get the layout of type");
    }

    internal virtual ConceptImplementations GetConceptImplementations()
    {
        return ConceptImplementations.Empty;
    }

    public abstract TypeLayout? TryGetLayout(CancellationToken cancellationToken = default);

    public TypeSymbol UnwrapTypeAlias()
    {
        var typeSymbol = this;
        while (typeSymbol is TypeAliasSymbol typeAliasSymbol)
        {
            typeSymbol = typeAliasSymbol.AliasedType;
        }

        return typeSymbol;
    }

    private protected virtual ConceptImplementations? GetConceptImplementation()
    {
        return null;
    }

    public TSymbol? FindImplementingMember<TSymbol>(TSymbol symbol)
        where TSymbol : Symbol
    {
        var conceptImplementations = GetConceptImplementation();
        if (conceptImplementations is null)
        {
            return null;
        }

        return symbol switch
        {
            FunctionSymbol f => Unsafe.As<TSymbol>(conceptImplementations.Methods.GetValueOrDefault(f)),
            PropertySymbol p => Unsafe.As<TSymbol>(conceptImplementations.Properties.GetValueOrDefault(p)),
            _ => null,
        };
    }

    protected sealed override bool EqualsCore(Symbol other, SymbolCompareKind kind)
    {
        return other switch
        {
            TypeAliasSymbol typeAliasSymbol => EqualsCore(typeAliasSymbol.AliasedType.UnwrapTypeAlias(), kind),
            TypeSymbol typeSymbol => EqualsCore(typeSymbol, kind),
            _ => false,
        };
    }

    public bool Equals(TypeSymbol? other, SymbolCompareKind kind)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
            return false;

        other = other.UnwrapTypeAlias();
        return EqualsCore(other, kind);
    }

    protected abstract bool EqualsCore(TypeSymbol other, SymbolCompareKind kind);

    internal static readonly IntegerLayout BoolLayout = new(8, false, new BoundedRangeValidity(0, 1));

    private static readonly ImmutableArray<IntegerLayout> SignedLayouts = MakeIntegerLayouts(128, true);
    private static readonly ImmutableArray<IntegerLayout> UnsignedLayouts = MakeIntegerLayouts(128, false);

    private const int ByteSize = (int)ScalarLayout.BitsPerByte;

    private static ImmutableArray<IntegerLayout> MakeIntegerLayouts(int maxBitSize, bool isSigned)
    {
        Debug.Assert(maxBitSize % ByteSize == 0);

        var size = maxBitSize / ByteSize;
        return
        [
            .. Enumerable
                .Range(0, size)
                .Select(bitSize => new IntegerLayout((ulong)(bitSize + 1) * ByteSize, isSigned)),
        ];
    }

    private protected static IntegerLayout GetIntegerLayout(int bitSize, bool isSigned)
    {
        Debug.Assert(bitSize % ByteSize == 0);
        var index = bitSize / ByteSize - 1;
        return isSigned ? SignedLayouts[index] : UnsignedLayouts[index];
    }
}
