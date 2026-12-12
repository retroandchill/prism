// @file UnionEqualityComparer.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Prism.Utils;

public sealed class UnionEqualityComparer<T> : IEqualityComparer<T>
    where T : struct, IUnion
{
    public static UnionEqualityComparer<T> Default { get; } = new();

    public bool Equals(T x, T y)
    {
        return ReferenceEquals(x.Value, y.Value);
    }

    public int GetHashCode(T obj)
    {
        return RuntimeHelpers.GetHashCode(obj.Value);
    }
}
