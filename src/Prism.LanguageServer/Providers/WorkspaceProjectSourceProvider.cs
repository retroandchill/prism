// @file WorkspaceProjectSourceProvider.cs
//
// @copyright Copyright (c) 2027 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using OmniSharp.Extensions.LanguageServer.Protocol;
using Prism.Build.Workspaces;
using Prism.LanguageServer.Services;
using Prism.Syntax;
using ZLinq;

namespace Prism.LanguageServer.Providers;

public sealed class WorkspaceProjectSourceProvider(
    ImmutableArray<DocumentUri> documents,
    SyntaxTreeManager syntaxManager
) : IProjectSourceProvider
{
    public ImmutableArray<SyntaxTree> GetDocuments(CancellationToken cancellationToken = default)
    {
        var trees = new SyntaxTree[documents.Length];

        foreach (var (i, documentUri) in documents.AsValueEnumerable().Index())
        {
            cancellationToken.ThrowIfCancellationRequested();
            trees[i] = syntaxManager.GetOrLoadSyntaxTree(documentUri);
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(trees);
    }
}
