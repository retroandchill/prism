// @file ParameterAttributes.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MagicArchive;

namespace Prism.Metadata;

[Archivable]
internal readonly partial record struct ParameterAttributes
{
    [ArchiveInclude]
    private readonly uint _value;

    private ParameterAttributes(uint value)
    {
        _value = value;
    }
}
