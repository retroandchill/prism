// @file ArrayTypeSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Semantic.Layout;

namespace Prism.Symbols;

public sealed class ArrayTypeSymbol : TypeSymbol
{
    internal ArrayTypeSymbol(TypeSymbol elementType, ArraySize size = default)
    {
        ElementType = elementType;
        Size = size;
    }

    public override string Name => $"{ElementType.Name}[{Size}]";

    public override Symbol? ContainingSymbol => null;

    public TypeSymbol ElementType { get; }

    [MemberNotNullWhen(false, nameof(Size))]
    public new bool IsDynamicallySized => base.IsDynamicallySized;

    public ArraySize Size { get; }

    public override bool IsOrContainsGenericParameters =>
        ElementType.IsOrContainsGenericParameters || Size.ContainsGenericParameters;

    public override TypeSizeKind SizeKind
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

    public override bool IsDefaultConstructible => Size is ulong s && (s == 0 || ElementType.IsDefaultConstructible);

    public override SpecialOperationKind DestructorKind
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

    public new ArrayTypeSymbol OriginalDefinition => this;

    protected override ArrayTypeSymbol GetOriginalDefinition() => OriginalDefinition;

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

    public override int GetHashCode(SymbolCompareKind kind)
    {
        return HashCode.Combine(ElementType.GetHashCode(kind), Size);
    }
}
