// @file SyntaxTreeManager.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using OmniSharp.Extensions.LanguageServer.Protocol;
using Prism.Syntax;

namespace Prism.LanguageServer.Services;

public sealed class SyntaxTreeManager
{
    private readonly ConcurrentDictionary<DocumentUri, SyntaxTree> _syntaxTrees = new();

    public SyntaxTree? GetSyntaxTree(DocumentUri path)
    {
        return _syntaxTrees.GetValueOrDefault(path);
    }

    public SyntaxTree GetOrLoadSyntaxTree(DocumentUri path)
    {
        return _syntaxTrees.GetOrAdd(path, LoadSyntaxTree);
    }

    private static SyntaxTree LoadSyntaxTree(DocumentUri path)
    {
        var filePath = path.GetFileSystemPath();
        string text;
        using (var file = File.OpenRead(filePath))
        {
            text = new StreamReader(file).ReadToEnd();
        }

        return SyntaxTree.Parse(filePath, text);
    }

    public SyntaxTree UpdateSyntaxTree(DocumentUri path, string text)
    {
        return _syntaxTrees.AddOrUpdate(
            path,
            static (path, text) => SyntaxTree.Parse(path.ToString(), text),
            static (_, existing, text) => existing.WithNewText(text),
            text
        );
    }

    public bool RemoveSyntaxTree(DocumentUri path)
    {
        return _syntaxTrees.TryRemove(path, out _);
    }
}
