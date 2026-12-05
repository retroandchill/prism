// @file Names.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Syntax.Green;

internal partial class GreenQualifiedName
{
    public override GreenGenericArgumentList? GenericArguments => Right.GenericArguments;

    public override GreenQualifiedName WithGenericArguments(GreenGenericArgumentList? value)
    {
        var right = Right.WithGenericArguments(value);
        return ReferenceEquals(Right, right) ? this : new GreenQualifiedName(Left, Separator, right);
    }
}

internal partial class GreenGloballyQualifiedName
{
    public override GreenGenericArgumentList? GenericArguments => Right.GenericArguments;

    public override GreenGloballyQualifiedName WithGenericArguments(GreenGenericArgumentList? value)
    {
        var right = Right.WithGenericArguments(value);
        return ReferenceEquals(Right, right) ? this : new GreenGloballyQualifiedName(Specifier, right);
    }
}
