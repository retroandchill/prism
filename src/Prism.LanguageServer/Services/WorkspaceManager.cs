// @file WorkspaceManager.cs
//
// @copyright Copyright (c) 2027 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using OmniSharp.Extensions.LanguageServer.Protocol;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using OmniSharp.Extensions.LanguageServer.Protocol.Server;
using Prism.Build.Workspaces;
using Prism.LanguageServer.Models;

namespace Prism.LanguageServer.Services;

public sealed class WorkspaceManager(
    CompilationContext compilationContext,
    WorkspaceProjectLoader projectLoader,
    ILogger<WorkspaceManager> logger
) : IOnLanguageServerInitialized
{
    private ImmutableDictionary<DocumentUri, LoadedProject> _projects = [];

    public Task OnInitialized(
        ILanguageServer server,
        InitializeParams request,
        InitializeResult result,
        CancellationToken cancellationToken
    )
    {
        logger.LogInformation("Initializing workspace manager");
        var builder = ImmutableDictionary.CreateBuilder<DocumentUri, LoadedProject>();
        if (request.WorkspaceFolders is not null)
        {
            foreach (var folder in request.WorkspaceFolders)
            {
                HandleWorkspaceFolder(builder, folder.Uri, cancellationToken);
            }
        }
        else if (request.RootUri is not null)
        {
            HandleWorkspaceFolder(builder, request.RootUri, cancellationToken);
        }

        _projects = builder.ToImmutable();

        return Task.CompletedTask;
    }

    private void HandleWorkspaceFolder(
        ImmutableDictionary<DocumentUri, LoadedProject>.Builder builder,
        DocumentUri folder,
        CancellationToken cancellationToken
    )
    {
        var filePath = folder.GetFileSystemPath();
        var files = Directory.EnumerateFiles(filePath, "facet.toml", SearchOption.AllDirectories);
        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var owningDirectory = Directory.GetParent(file)?.FullName!;
            var result = projectLoader.Load(compilationContext, owningDirectory);
            switch (result)
            {
                case Project proj:
                    if (builder.TryAdd(folder, new LoadedProject { RootPath = owningDirectory, Project = proj }))
                    {
                        logger.LogInformation("Project loaded: {Project}", proj.Name);
                    }
                    break;
                case string error:
                    logger.LogError("An error occurred while loading project: {Error}", error);
                    break;
            }
        }
    }

    public Project? GetAssociatedProject(DocumentUri uri)
    {
        var filePath = Path.GetFullPath(uri.GetFileSystemPath());

        return _projects
            .Values.Where(project => filePath.StartsWith(project.RootPath))
            .Select(project => project.Project)
            .FirstOrDefault();
    }
}
