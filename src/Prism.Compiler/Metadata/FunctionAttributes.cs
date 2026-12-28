// @file FunctionAttributes.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MagicArchive;

namespace Prism.Metadata;

[Archivable]
internal readonly partial record struct FunctionAttributes
{
    private const uint VisibilityMask = 0x7;

    private const uint ExternBit = 0x8;

    // Reserve 64 bits for special function kinds
    private const int KindShift = 4;
    private const uint KindMask = 0x3F << KindShift;

    private const uint DefaultDefinedBit = 0x1 << (KindShift + 1);

    private const uint FileLocalBit = 0x1 << (KindShift + 2);

    private const int ReceiverQualifierShift = KindShift + 3;
    private const uint ReceiverQualifierMask = 0x3 << ReceiverQualifierShift;

    [ArchiveInclude]
    private readonly uint _value;

    private FunctionAttributes(uint value)
    {
        _value = value;
    }

    [ArchiveIgnore]
    public DeclaredVisibility Visibility
    {
        get => (DeclaredVisibility)(_value & VisibilityMask);
        init => _value = (_value & ~VisibilityMask) | (uint)value;
    }

    [ArchiveIgnore]
    public bool IsExtern
    {
        get => (_value & ExternBit) != 0;
        init => _value = (_value & ~ExternBit) & (value ? ExternBit : 0);
    }

    [ArchiveIgnore]
    public FunctionKind Kind
    {
        get => (FunctionKind)((_value & KindMask) >> KindShift);
        init => _value = (_value & ~KindMask) | ((uint)value << KindShift);
    }

    [ArchiveIgnore]
    public bool IsDefaultDefined
    {
        get => (_value & DefaultDefinedBit) != 0;
        init => _value = (_value & ~DefaultDefinedBit) & (value ? DefaultDefinedBit : 0);
    }

    [ArchiveIgnore]
    public bool IsFileLocal
    {
        get => (_value & FileLocalBit) != 0;
        init => _value = (_value & ~FileLocalBit) | (value ? FileLocalBit : 0);
    }

    [ArchiveIgnore]
    public ReceiverQualifier ReceiverQualifier
    {
        get => (ReceiverQualifier)((_value & ReceiverQualifierMask) >> ReceiverQualifierShift);
        init => _value = (_value & ~ReceiverQualifierMask) | ((uint)value << ReceiverQualifierShift);
    }
}
