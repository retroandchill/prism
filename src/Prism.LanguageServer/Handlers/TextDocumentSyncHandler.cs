// @file TextDocumentSyncHandlers.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using MediatR;
using Microsoft.Extensions.Logging;
using OmniSharp.Extensions.LanguageServer.Protocol;
using OmniSharp.Extensions.LanguageServer.Protocol.Client.Capabilities;
using OmniSharp.Extensions.LanguageServer.Protocol.Document;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using OmniSharp.Extensions.LanguageServer.Protocol.Server;
using OmniSharp.Extensions.LanguageServer.Protocol.Server.Capabilities;
using Prism.LanguageServer.Mappers;
using Prism.LanguageServer.Services;
using Prism.Syntax;
using PrismDiagnostic = Prism.Diagnostics.Diagnostic;

namespace Prism.LanguageServer.Handlers;

public class TextDocumentSyncHandler(
    ILanguageServerFacade languageServer,
    SyntaxTreeManager syntaxTreeManager,
    WorkspaceManager workspaceManager,
    ILogger<TextDocumentSyncHandler> logger
) : TextDocumentSyncHandlerBase
{
    private readonly TextDocumentSelector _documentSelector = new(new TextDocumentFilter { Pattern = "**/*.pr" });

    protected override TextDocumentSyncRegistrationOptions CreateRegistrationOptions(
        TextSynchronizationCapability capability,
        ClientCapabilities clientCapabilities
    )
    {
        return new TextDocumentSyncRegistrationOptions
        {
            DocumentSelector = _documentSelector,
            Change = TextDocumentSyncKind.Full,
        };
    }

    public override TextDocumentAttributes GetTextDocumentAttributes(DocumentUri uri)
    {
        return new TextDocumentAttributes(uri, "prism");
    }

    private ImmutableArray<PrismDiagnostic> GetDiagnostics(
        DocumentUri uri,
        SyntaxTree tree,
        CancellationToken cancellationToken
    )
    {
        var project = workspaceManager.GetAssociatedProject(uri);
        if (project is null)
            return [.. tree.GetDiagnostics()];

        var compilation = project.GetCompilation(cancellationToken);
        var semanticModel = compilation.GetSemanticModel(tree);
        return semanticModel.GetDiagnostics(cancellationToken: cancellationToken);
    }

    public override Task<Unit> Handle(DidOpenTextDocumentParams request, CancellationToken cancellationToken)
    {
        var uri = request.TextDocument.Uri;

        logger.LogDebug("Received DidOpenTextDocumentParams for {Uri}", uri);

        var tree = syntaxTreeManager.UpdateSyntaxTree(uri, request.TextDocument.Text);
        var diagnostics = GetDiagnostics(uri, tree, cancellationToken);
        PublishSyntaxDiagnostics(uri, diagnostics);
        return Unit.Task;
    }

    public override Task<Unit> Handle(DidChangeTextDocumentParams request, CancellationToken cancellationToken)
    {
        var uri = request.TextDocument.Uri;

        logger.LogDebug("Received DidChangeTextDocumentParams for {Uri}", uri);

        var text = request.ContentChanges.First().Text;

        var tree = syntaxTreeManager.UpdateSyntaxTree(uri, text);

        var diagnostics = GetDiagnostics(uri, tree, cancellationToken);
        PublishSyntaxDiagnostics(uri, diagnostics);

        return Unit.Task;
    }

    public override Task<Unit> Handle(DidSaveTextDocumentParams request, CancellationToken cancellationToken)
    {
        // Saving doesn't need to update the syntax tree
        return Unit.Task;
    }

    public override Task<Unit> Handle(DidCloseTextDocumentParams request, CancellationToken cancellationToken)
    {
        syntaxTreeManager.RemoveSyntaxTree(request.TextDocument.Uri);
        return Unit.Task;
    }

    private void PublishSyntaxDiagnostics(DocumentUri uri, ImmutableArray<PrismDiagnostic> diagnostics)
    {
        var lspDiagnostics = diagnostics.Select(DiagnosticMapper.Map).OfType<Diagnostic>().ToImmutableArray();

        languageServer.TextDocument.PublishDiagnostics(
            new PublishDiagnosticsParams { Uri = uri, Diagnostics = new Container<Diagnostic>(lspDiagnostics) }
        );
    }
}
