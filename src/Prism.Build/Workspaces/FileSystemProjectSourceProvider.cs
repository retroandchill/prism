// @file FileSystemProjectSourceProvider.cs
//
// @copyright Copyright (c) 2027 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Prism.Syntax;
using ZLinq;

namespace Prism.Build.Workspaces;

public sealed class FileSystemProjectSourceProvider(ImmutableArray<FileInfo> sourceFiles) : IProjectSourceProvider
{
    private ImmutableArray<SyntaxTree> _documents;

    public ImmutableArray<SyntaxTree> GetDocuments(CancellationToken cancellationToken = default)
    {
        if (!_documents.IsDefault)
            return _documents;

        ImmutableInterlocked.InterlockedInitialize(ref _documents, ComputeSyntaxTrees(cancellationToken));
        return _documents;
    }

    private ImmutableArray<SyntaxTree> ComputeSyntaxTrees(CancellationToken cancellationToken)
    {
        var trees = new SyntaxTree[sourceFiles.Length];
        foreach (var (i, file) in sourceFiles.AsValueEnumerable().Index())
        {
            cancellationToken.ThrowIfCancellationRequested();
            string fileText;
            using (var reader = file.OpenText())
            {
                fileText = reader.ReadToEnd();
            }

            trees[i] = SyntaxTree.Parse(file.Name, fileText);
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(trees);
    }
}
