// @file Names.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Syntax;

public partial class QualifiedNameSyntax
{
    public override GenericArgumentListSyntax? GenericArguments => Right.GenericArguments;
}

public partial class GloballyQualifiedNameSyntax
{
    public override GenericArgumentListSyntax? GenericArguments => Name.GenericArguments;
}

public partial class PrimitiveQualifiedNameSyntax
{
    public override GenericArgumentListSyntax? GenericArguments => Right.GenericArguments;
}
