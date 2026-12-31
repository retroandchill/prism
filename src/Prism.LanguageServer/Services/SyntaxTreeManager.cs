// @file SyntaxTreeManager.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Prism.Syntax;

namespace Prism.LanguageServer.Services;

public sealed class SyntaxTreeManager
{
    private readonly ConcurrentDictionary<string, SyntaxTree> _syntaxTrees = new();

    public SyntaxTree? GetSyntaxTree(string path)
    {
        return _syntaxTrees.GetValueOrDefault(path);
    }

    public SyntaxTree UpdateSyntaxTree(string path, string text)
    {
        return _syntaxTrees.AddOrUpdate(
            path,
            static (path, text) => SyntaxTree.Parse(path, text),
            static (path, _, text) => SyntaxTree.Parse(path, text),
            text
        );
    }

    public bool RemoveSyntaxTree(string path)
    {
        return _syntaxTrees.TryRemove(path, out _);
    }
}
