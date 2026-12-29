// @file ReferenceTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cysharp.Text;
using Prism.Configuration;
using Prism.Semantic.Layout;

namespace Prism.Symbols;

public sealed class ReferenceTypeSymbol : TypeSymbol
{
    internal ReferenceTypeSymbol(AssemblySymbol declaringAssembly, TypeSymbol referencedType, bool isMutable)
        : this(referencedType, isMutable, declaringAssembly.TargetInfo.PointerWidth) { }

    internal ReferenceTypeSymbol(TypeSymbol referencedType, bool isMutable, PointerWidth pointerWidth)
    {
        ReferencedType = referencedType;
        IsMutable = isMutable;
        PointerWidth = pointerWidth;
    }

    public override string Name => $"{ReferencedType.Name}{(IsMutable ? " mut" : "")}&";

    public TypeSymbol ReferencedType { get; }

    public bool IsMutable { get; }

    internal PointerWidth PointerWidth { get; }

    public override Symbol? ContainingSymbol => null;
    public override TypeSizeKind SizeKind => TypeSizeKind.Fixed;
    public override bool IsDefaultConstructible => false;
    public override SpecialOperationKind DestructorKind => SpecialOperationKind.Trivial;

    public override bool IsOrContainsGenericParameters => ReferencedType.IsOrContainsGenericParameters;

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        ReferencedType.WriteDisplayString(ref builder);
        builder.Append(IsMutable ? " mut&" : "&");
    }

    protected override ReferenceTypeSymbol GetOriginalDefinition() => this;

    public override TypeLayout TryGetLayout(CancellationToken cancellationToken = default)
    {
        if (ReferencedType.IsDynamicallySized)
        {
            return PointerWidth switch
            {
                PointerWidth.X32 => Slice32,
                PointerWidth.X64 => Slice64,
                _ => throw new ArgumentException("Invalid pointer width"),
            };
        }

        return PointerWidth switch
        {
            PointerWidth.X32 => Reference32,
            PointerWidth.X64 => Reference64,
            _ => throw new ArgumentException("Invalid pointer width"),
        };
    }

    protected override bool EqualsCore(TypeSymbol other, SymbolCompareKind kind)
    {
        return Equals(other as ReferenceTypeSymbol, kind);
    }

    private bool Equals(ReferenceTypeSymbol? other, SymbolCompareKind kind)
    {
        if (ReferenceEquals(this, other))
            return true;

        if (other is null || !ReferencedType.Equals(other.ReferencedType, kind))
        {
            return false;
        }

        if (kind.HasFlag(SymbolCompareKind.IgnoreMutability))
            return true;

        return IsMutable == other.IsMutable;
    }

    public override int GetHashCode(SymbolCompareKind kind)
    {
        var hashCode = new HashCode();

        hashCode.Add(ReferencedType.GetHashCode(kind));

        if (!kind.HasFlag(SymbolCompareKind.IgnoreMutability))
        {
            hashCode.Add(IsMutable);
        }

        return hashCode.ToHashCode();
    }

    private static readonly PointerLayout Reference32 = new(PointerWidth.X32, true);
    private static readonly PointerLayout Reference64 = new(PointerWidth.X64, true);

    private static readonly StructLayout Slice32 = MakeSliceLayout(PointerWidth.X32);
    private static readonly StructLayout Slice64 = MakeSliceLayout(PointerWidth.X64);

    private static StructLayout MakeSliceLayout(PointerWidth width)
    {
        var pointer = width switch
        {
            PointerWidth.X32 => Reference32,
            PointerWidth.X64 => Reference64,
            _ => throw new ArgumentOutOfRangeException(nameof(width), width, null),
        };

        var size = GetIntegerLayout(width.BitWidth, false);

        Debug.Assert(pointer.Alignment == size.Alignment);
        var typeLayoutInfo = new TypeLayoutInfo(pointer.Size + size.Size, pointer.Alignment);
        return new StructLayout(
            typeLayoutInfo,
            [new StructField("data", pointer, 0), new StructField("size", size, pointer.Size)]
        );
    }
}
