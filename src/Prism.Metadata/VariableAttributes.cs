// @file TypeFlags.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MagicArchive;

namespace Prism.Metadata;

[Archivable]
internal readonly partial record struct VariableAttributes
{
    private const int KindShift = 0;
    private const uint KindMask = 0x3;

    private const int VisibilityShift = 2;
    private const uint VisibilityMask = 0x7 << VisibilityShift;

    private const int FileLocalShift = VisibilityShift + 3;
    private const uint FileLocalBit = 0x1 << FileLocalShift;

    [ArchiveInclude]
    private readonly uint _value;

    private VariableAttributes(uint value)
    {
        _value = value;
    }

    public static VariableAttributes Create(VariableKind kind, DeclaredVisibility visibility)
    {
        return new VariableAttributes((uint)kind << KindShift | (uint)visibility << VisibilityShift);
    }

    [ArchiveIgnore]
    public VariableKind Kind
    {
        get => (VariableKind)((_value & KindMask) >> KindShift);
        init => _value = (_value & ~KindMask) | (uint)value << KindShift;
    }

    [ArchiveIgnore]
    public DeclaredVisibility Visibility
    {
        get => (DeclaredVisibility)((_value & VisibilityMask) >> VisibilityShift);
        init => _value = (_value & ~VisibilityMask) | (uint)value << VisibilityShift;
    }

    [ArchiveIgnore]
    public bool IsFileLocal
    {
        get => (_value & FileLocalBit) != 0;
        init => _value = (_value & ~FileLocalBit) | (value ? FileLocalBit : 0);
    }
}
