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
using PrismDiagnostic = Prism.Diagnostics.Diagnostic;

namespace Prism.LanguageServer.Handlers;

public class TextDocumentSyncHandler(
    ILanguageServerFacade languageServer,
    SyntaxTreeManager syntaxTreeManager,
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

    public override Task<Unit> Handle(DidOpenTextDocumentParams request, CancellationToken cancellationToken)
    {
        var uri = request.TextDocument.Uri;
        var tree = syntaxTreeManager.UpdateSyntaxTree(uri.ToString(), request.TextDocument.Text);
        var diagnostics = tree.GetDiagnostics();
        PublishSyntaxDiagnostics(uri, diagnostics);
        return Unit.Task;
    }

    public override Task<Unit> Handle(DidChangeTextDocumentParams request, CancellationToken cancellationToken)
    {
        var uri = request.TextDocument.Uri;
        var documentPath = uri.ToString();
        var text = request.ContentChanges.First().Text;

        var tree = syntaxTreeManager.UpdateSyntaxTree(documentPath, text);

        var diagnostics = tree.GetDiagnostics();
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
        syntaxTreeManager.RemoveSyntaxTree(request.TextDocument.Uri.ToString());
        return Unit.Task;
    }

    private void PublishSyntaxDiagnostics(DocumentUri uri, IEnumerable<PrismDiagnostic> diagnostics)
    {
        var lspDiagnostics = diagnostics.Select(DiagnosticMapper.Map).OfType<Diagnostic>().ToImmutableArray();

        languageServer.TextDocument.PublishDiagnostics(
            new PublishDiagnosticsParams { Uri = uri, Diagnostics = new Container<Diagnostic>(lspDiagnostics) }
        );
    }
}
