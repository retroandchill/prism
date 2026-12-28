// @file TypeFlags.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MagicArchive;

namespace Prism.Metadata;

[Archivable]
internal readonly partial record struct PropertyAttributes
{
    private const uint VisibilityMask = 0x7;

    private const int FileLocalShift = 3;
    private const uint FileLocalBit = 0x1 << FileLocalShift;

    private const int StaticShift = FileLocalShift + 1;
    private const uint StaticBit = 0x1 << StaticShift;

    private const int IndexerShift = FileLocalShift + 1;
    private const uint IndexerBit = 0x1 << IndexerShift;

    [ArchiveInclude]
    private readonly uint _value;

    private PropertyAttributes(uint value)
    {
        _value = value;
    }

    [ArchiveIgnore]
    public DeclaredVisibility Visibility
    {
        get => (DeclaredVisibility)((_value & VisibilityMask));
        init => _value = (_value & ~VisibilityMask) | (uint)value;
    }

    [ArchiveIgnore]
    public bool IsFileLocal
    {
        get => (_value & FileLocalBit) != 0;
        init => _value = (_value & ~FileLocalBit) | (value ? FileLocalBit : 0);
    }

    [ArchiveIgnore]
    public bool IsStatic
    {
        get => (_value & StaticBit) != 0;
        init => _value = (_value & ~StaticBit) | (value ? StaticBit : 0);
    }

    [ArchiveIgnore]
    public bool IsIndexer
    {
        get => (_value & IndexerBit) != 0;
        init => _value = (_value & ~IndexerBit) | (value ? IndexerBit : 0);
    }
}
