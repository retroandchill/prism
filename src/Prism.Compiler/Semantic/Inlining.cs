// @file Inlining.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using NetEscapades.EnumGenerators;

namespace Prism.Compiler.Semantic;

[EnumExtensions]
public enum Inlining : byte
{
    Default = 0,
    Aggressive = 1,
    Never = 2,
}
