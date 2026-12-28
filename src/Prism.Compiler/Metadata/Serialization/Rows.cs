// @file Rows.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using MagicArchive;

namespace Prism.Metadata.Serialization;

internal interface INestedContainerRow<out THandle>
    where THandle : unmanaged
{
    THandle Container { get; }
}

internal interface IOrderedRow
{
    int Ordinal { get; }
}

[Archivable]
internal readonly partial record struct VersionData(int Major, int Minor, int Build, int Revision)
{
    public VersionData(Version version)
        : this(version.Major, version.Minor, version.Build, version.Revision) { }

    public static implicit operator VersionData(Version version) => new(version);

    public Version ToVersion() => new(Major, Minor, Build, Revision);
}

[Archivable]
internal readonly partial record struct AssemblyIdentityData(StringHandle Name, VersionData Version);

[Archivable]
internal readonly partial record struct AssemblyReferenceRow(AssemblyIdentityData Identity);

[Archivable]
internal readonly partial record struct NamespaceDefRow(StringHandle Name, NamespaceDefHandle Parent)
    : INestedContainerRow<NamespaceDefHandle>
{
    NamespaceDefHandle INestedContainerRow<NamespaceDefHandle>.Container => Parent;
}

[Archivable]
internal readonly partial record struct NamespaceRefRow(StringHandle Name, NamespaceOrAssemblyRefHandle Parent);

[Archivable]
internal readonly partial record struct TypeDefinitionRow(
    NamedTypeAttributes Attributes,
    StringHandle Name,
    MemberContainerDefHandle Container,
    TypeHandle Base = default
) : INestedContainerRow<MemberContainerDefHandle>;

[Archivable]
internal readonly partial record struct TypeReferenceRow(StringHandle Name, MemberContainerRefHandle Container);

[Archivable]
[ArchivableUnion(0, typeof(ArrayTypeRow))]
[ArchivableUnion(1, typeof(ReferenceTypeRow))]
[ArchivableUnion(2, typeof(NullableTypeRow))]
internal closed partial record TypeSpecRow;

[Union]
[Archivable]
internal readonly partial struct ArraySizeData : IUnion, IEquatable<ArraySizeData>
{
    private enum Kind : byte
    {
        Unsized,
        Resolved,
        Unresolved,
    }

    [ExtendedLayout(ExtendedLayoutKind.CStruct)]
    private struct Storage
    {
        public ulong Resolved;
        public UnevaluatedConstantExpressionHandle Unresolved;
    }

    private readonly Kind _kind;
    private readonly Storage _storage;

    public ArraySizeData(ulong size)
    {
        _kind = Kind.Resolved;
        _storage.Resolved = size;
    }

    public ArraySizeData(UnevaluatedConstantExpressionHandle handle)
    {
        _kind = Kind.Unresolved;
        _storage.Unresolved = handle;
    }

    public bool HasValue => _kind != Kind.Unresolved;

    public object? Value =>
        _kind switch
        {
            Kind.Resolved => _storage.Resolved,
            Kind.Unresolved => _storage.Unresolved,
            _ => null,
        };

    public bool TryGetValue(out ulong value)
    {
        if (_kind == Kind.Resolved)
        {
            value = _storage.Resolved;
            return true;
        }

        value = 0;
        return false;
    }

    public bool TryGetValue(out UnevaluatedConstantExpressionHandle handle)
    {
        if (_kind == Kind.Unresolved)
        {
            handle = _storage.Unresolved;
            return true;
        }

        handle = default;
        return false;
    }

    public override bool Equals(object? obj)
    {
        return obj is ArraySizeData other && Equals(other);
    }

    public bool Equals(ArraySizeData other)
    {
        return _kind == other._kind
            && _kind switch
            {
                Kind.Resolved => _storage.Resolved == other._storage.Resolved,
                Kind.Unresolved => _storage.Unresolved == other._storage.Unresolved,
                _ => true,
            };
    }

    public override int GetHashCode()
    {
        var hashCode = new HashCode();
        hashCode.Add(_kind);
        switch (_kind)
        {
            case Kind.Unsized:
                // Do nothing
                break;
            case Kind.Resolved:
                hashCode.Add(_storage.Resolved);
                break;
            case Kind.Unresolved:
                hashCode.Add(_storage.Unresolved);
                break;
            default:
                throw new InvalidOperationException("Unknown kind");
        }

        return hashCode.ToHashCode();
    }
}

[Archivable]
internal sealed partial record ArrayTypeRow(TypeHandle ElementType, ArraySizeData Size) : TypeSpecRow;

[Archivable]
internal sealed partial record ReferenceTypeRow(TypeHandle ElementType, bool IsMutable) : TypeSpecRow;

[Archivable]
internal sealed partial record NullableTypeRow(TypeHandle ElementType) : TypeSpecRow;

[Archivable]
internal readonly partial record struct TypeParameterRow(
    TypeParameterAttributes Attributes,
    StringHandle Name,
    GenericContainerDefHandle Container,
    int Ordinal
) : INestedContainerRow<GenericContainerDefHandle>, IOrderedRow;

[Archivable]
internal readonly partial record struct TypeParameterConstraintRow(
    TypeParameterHandle TypeParameter,
    TypeHandle ConstraintType
);

[Archivable]
internal readonly partial record struct ConstantParameterRow(
    StringHandle Name,
    GenericContainerDefHandle Container,
    int Ordinal,
    TypeHandle Type
) : INestedContainerRow<GenericContainerDefHandle>, IOrderedRow;

[Archivable]
internal readonly partial record struct TypeAliasRow(
    StringHandle Name,
    TypeAliasAttributes Attributes,
    TypeHandle AliasedType,
    MemberContainerDefHandle Container
) : INestedContainerRow<MemberContainerDefHandle>;

[Archivable]
internal readonly partial record struct VariableRow(
    VariableAttributes Attributes,
    StringHandle Name,
    TypeHandle Type,
    MemberContainerDefHandle Container,
    int Ordinal,
    ConstantHandle ConstantValue
) : INestedContainerRow<MemberContainerDefHandle>, IOrderedRow;

[Archivable]
internal readonly partial record struct FunctionRow(
    FunctionAttributes Attributes,
    StringHandle Name,
    TypeHandle ReturnType,
    TypeHandle ReceiverType,
    TypeHandle LoweredReceiverType,
    MemberContainerDefHandle Container
) : INestedContainerRow<MemberContainerDefHandle>;

[Archivable]
internal readonly partial record struct ParameterRow(
    ParameterAttributes Attributes,
    StringHandle Name,
    TypeHandle Type,
    ParameterOwnerHandle Container,
    int Ordinal,
    ParameterDefaultHandle DefaultValue
) : INestedContainerRow<ParameterOwnerHandle>, IOrderedRow;

[Archivable]
internal readonly partial record struct PropertyRow(
    PropertyAttributes Attributes,
    StringHandle Name,
    TypeHandle Type,
    MemberContainerDefHandle Container
) : INestedContainerRow<MemberContainerDefHandle>;

[Archivable]
internal readonly partial record struct PropertyAssociationRow(
    PropertyHandle Property,
    AssociatedSymbolHandle AssociatedSymbol
);

[Archivable]
internal readonly partial record struct CustomAttributeRow(
    TypeHandle Type,
    AttributeHolderHandle Holder,
    BlobHandle Arguments
) : INestedContainerRow<AttributeHolderHandle>
{
    AttributeHolderHandle INestedContainerRow<AttributeHolderHandle>.Container => Holder;
}

[Archivable]
internal readonly partial record struct LabelRow(StringHandle Name, FunctionHandle Function);

[Archivable]
internal readonly partial record struct LocalVariableRow(StringHandle Name, TypeHandle Type, FunctionHandle Function);

[Archivable]
internal readonly partial record struct EnumOrdinalRow(
    TypeDefHandle Parent,
    StringHandle Name,
    uint BitsHigh,
    uint BitsLow,
    int Ordinal
) : INestedContainerRow<TypeDefHandle>, IOrderedRow
{
    TypeDefHandle INestedContainerRow<TypeDefHandle>.Container => Parent;

    [ArchiveIgnore]
    public ulong Bits => ((ulong)BitsHigh << 32) | BitsLow;
}

[Archivable]
internal readonly partial record struct ConceptSatisfactionRow(TypeDefHandle Type, TypeHandle Concept);

[Archivable]
internal readonly partial record struct MethodImplementationRow(
    TypeDefHandle Owner,
    FunctionDescriptorHandle Original,
    FunctionHandle Implementation
);

[Archivable]
internal readonly partial record struct PropertyImplementationRow(
    TypeDefHandle Owner,
    PropertyDescriptorHandle Original,
    PropertyHandle Implementation
);

[Archivable]
internal readonly partial record struct VariableReferenceRow(StringHandle Name, MemberContainerRefHandle Container)
    : INestedContainerRow<MemberContainerRefHandle>;

[Archivable]
internal readonly partial record struct FunctionReferenceRow(
    StringHandle Name,
    MemberContainerRefHandle Container,
    BlobHandle Parameters,
    ReceiverQualifier ReceiverQualifier
) : INestedContainerRow<MemberContainerRefHandle>;

[Archivable]
internal readonly partial record struct PropertyReferenceRow(StringHandle Name, MemberContainerRefHandle Container)
    : INestedContainerRow<MemberContainerRefHandle>;

[Archivable]
internal readonly partial record struct VariableInitializerRow(
    VariableHandle Variable,
    LooseExpressionHandle Initializer
);

[Archivable]
internal readonly partial record struct FunctionBodyRow(FunctionHandle Function, StatementBodyHandle Body);
