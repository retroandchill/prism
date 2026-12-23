// @file ArrayTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Semantic.Layout;
using Prism.Semantic.Symbols.Data;

namespace Prism.Semantic.Symbols;

public sealed class ArrayTypeSymbol : TypeSymbol
{
    internal ArrayTypeSymbol(TypeSymbol elementType, ArraySize size = default)
        : base(new DataInternal(elementType, size))
    {
        Data.PublicSymbol = this;
    }

    private new DataInternal Data => Unsafe.As<DataInternal>(base.Data);

    public TypeSymbol ElementType => Data.ElementType;

    [MemberNotNullWhen(false, nameof(Size))]
    public new bool IsDynamicallySized => base.IsDynamicallySized;

    public ArraySize Size => Data.Size;

    public override bool IsOrContainsGenericParameters =>
        ElementType.IsOrContainsGenericParameters || Size.ContainsGenericParameters;

    public override TypeLayout? TryGetLayout(CancellationToken cancellationToken = default)
    {
        if (Size is not ulong size)
            return null;

        var elementType = ElementType.GetLayout(cancellationToken);
        return new ArrayLayout(elementType, size);
    }

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        ElementType.WriteDisplayString(ref builder);
        builder.Append('[');
        Size.WriteDisplayString(ref builder);
        builder.Append(']');
    }

    protected override bool EqualsCore(TypeSymbol other, SymbolCompareKind kind)
    {
        return Equals(other as ArrayTypeSymbol, kind);
    }

    private bool Equals(ArrayTypeSymbol? other, SymbolCompareKind kind)
    {
        if (ReferenceEquals(this, other))
            return true;

        return other is not null && ElementType.Equals(other.ElementType, kind) && Size.Equals(other.Size, kind);
    }

    protected override int GetHashCodeCore(SymbolCompareKind kind)
    {
        return HashCode.Combine(ElementType.GetHashCode(kind), Size);
    }

    private sealed record DataInternal(TypeSymbol ElementType, ArraySize Size) : ITypeSymbolData
    {
        Symbol ISymbolData.PublicSymbol => PublicSymbol;
        public TypeSymbol PublicSymbol { get; set; } = null!;
        public string Name => $"{ElementType.Name}[{Size}]";
        public Symbol? ContainingSymbol => null;

        public TypeSizeKind SizeKind
        {
            get
            {
                return Size switch
                {
                    null => TypeSizeKind.Dynamic,
                    ulong => TypeSizeKind.Fixed,
                    IUnevaluatedExpression => TypeSizeKind.SizedByConstraint,
                };
            }
        }

        public bool IsDefaultConstructible => Size is ulong s && (s == 0 || ElementType.IsDefaultConstructible);

        public SpecialOperationKind DestructorKind
        {
            get
            {
                if (Size is not ulong s)
                {
                    return SpecialOperationKind.NonApplicable;
                }

                if (s == 0)
                {
                    return SpecialOperationKind.Trivial;
                }

                return ElementType.DestructorKind switch
                {
                    SpecialOperationKind.Trivial => SpecialOperationKind.Trivial,
                    SpecialOperationKind.NonTrivialImplicit or SpecialOperationKind.UserDefined =>
                        SpecialOperationKind.NonTrivialImplicit,
                    SpecialOperationKind.NonApplicable => SpecialOperationKind.NonApplicable,
                    _ => throw new ArgumentOutOfRangeException(),
                };
            }
        }
    }
}
