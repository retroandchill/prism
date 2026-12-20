// @file IGenericSyntaxDeclaration.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Syntax;

public interface IGenericSyntaxDeclaration : ISyntaxItem
{
    GenericParameterListSyntax? GenericParameters { get; }

    ConstraintListSyntax? Constraints { get; }
}

public partial class FunctionDeclarationSyntax : IGenericSyntaxDeclaration;

public partial class ClassDeclarationSyntax : IGenericSyntaxDeclaration;

public partial class ConceptDeclarationSyntax : IGenericSyntaxDeclaration;
