// @file WorkspaceProjectLoader.cs
//
// @copyright Copyright (c) 2027 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using OmniSharp.Extensions.LanguageServer.Protocol;
using Prism.Build.Workspaces;
using Prism.LanguageServer.Providers;

namespace Prism.LanguageServer.Services;

public sealed class WorkspaceProjectLoader(SyntaxTreeManager syntaxManager) : ProjectLoaderBase
{
    protected override SourceProviderResult CreateSourceProvider(CompilationContext context, string sourceDirectory)
    {
        var files = Directory
            .EnumerateFiles(sourceDirectory, "*.pr", SearchOption.AllDirectories)
            .Select(path => DocumentUri.FromFileSystemPath(Path.GetFullPath(path)))
            .ToImmutableArray();

        if (files.IsEmpty)
            return "Did not find any source files in the project";

        return new WorkspaceProjectSourceProvider(files, syntaxManager);
    }
}
