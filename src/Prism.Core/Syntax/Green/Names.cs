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
        return WithRight(Right.WithGenericArguments(value));
    }
}

internal partial class GreenGloballyQualifiedName
{
    public override GreenGenericArgumentList? GenericArguments => Name.GenericArguments;

    public override GreenGloballyQualifiedName WithGenericArguments(GreenGenericArgumentList? value)
    {
        return WithName(Name.WithGenericArguments(value));
    }
}

internal partial class GreenPrimitiveQualifiedName
{
    public override GreenGenericArgumentList? GenericArguments => Right.GenericArguments;

    public override GreenPrimitiveQualifiedName WithGenericArguments(GreenGenericArgumentList? value)
    {
        return WithRight(Right.WithGenericArguments(value));
    }
}
