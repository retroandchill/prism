// @file UnionMarshal.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Prism.Utils;

public static class UnionMarshal
{
    public static T AsUnion<T>(object obj)
        where T : struct, IUnion
    {
        return Unsafe.As<object, T>(ref obj);
    }
}
