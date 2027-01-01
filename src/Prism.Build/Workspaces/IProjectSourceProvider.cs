// @file IProjectSourceProvider.cs
//
// @copyright Copyright (c) 2027 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Syntax;

namespace Prism.Build.Workspaces;

public interface IProjectSourceProvider
{
    ImmutableArray<SyntaxTree> GetDocuments(CancellationToken cancellationToken = default);
}
