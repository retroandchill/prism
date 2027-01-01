// @file IProjectLoader.cs
//
// @copyright Copyright (c) 2027 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using Prism.Build.Manifest;
using Tomlyn;

namespace Prism.Build.Workspaces;

public interface IProjectLoader
{
    public static readonly IProjectLoader Default = new DefaultProjectLoader();

    ProjectResult Load(CompilationContext context, string projectDirectory);
}

public abstract class ProjectLoaderBase : IProjectLoader
{
    protected readonly union SourceProviderResult(IProjectSourceProvider, string);

    public ProjectResult Load(CompilationContext context, string projectDirectory)
    {
        var directory = new DirectoryInfo(projectDirectory);
        var file = new FileInfo(Path.Combine(directory.FullName, "facet.toml"));
        if (!file.Exists)
        {
            return "No facet.toml file found";
        }

        ProjectManifest manifest;
        using (var reader = file.OpenText())
        {
            manifest = TomlSerializer.Deserialize<ProjectManifest>(reader, PrismTomlContext.Default)
                ?? throw new TomlException("Failed to deserialize facet.toml");
        }

        var srcDir = new DirectoryInfo(Path.Combine(directory.FullName, "src"));
        if (!srcDir.Exists)
        {
            return "No src directory found";
        }

        var buildDir = new DirectoryInfo(Path.Combine(directory.FullName, "build"));
        return CreateSourceProvider(context, srcDir.FullName) switch
        {
            IProjectSourceProvider p => new Project(context, manifest, p, buildDir),
            string s => s,
        };
    }

    protected abstract SourceProviderResult CreateSourceProvider(CompilationContext context, string sourceDirectory);
}
