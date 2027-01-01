// @file DefaultProjectLoader.cs
//
// @copyright Copyright (c) 2027 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;

namespace Prism.Build.Workspaces;

public sealed class DefaultProjectLoader : ProjectLoaderBase
{
    protected override SourceProviderResult CreateSourceProvider(CompilationContext context, string sourceDirectory)
    {
        var srcDir = new DirectoryInfo(sourceDirectory);
        var srcFiles = srcDir.GetFiles("*.pr", SearchOption.AllDirectories);
        if (srcFiles.Length == 0)
        {
            return "No .pr files found";
        }

        return new FileSystemProjectSourceProvider(ImmutableCollectionsMarshal.AsImmutableArray(srcFiles));
    }
}
