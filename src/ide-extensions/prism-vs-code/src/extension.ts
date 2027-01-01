// The module 'vscode' contains the VS Code extensibility API
// Import the module and reference it with the alias vscode in your code below
import * as path from 'node:path';
import * as vscode from 'vscode';
import {LanguageClient, LanguageClientOptions, ServerOptions, TransportKind} from 'vscode-languageclient/node';

let client: LanguageClient | undefined;

// This method is called when your extension is activated
// Your extension is activated the very first time the command is executed
export async function activate(context: vscode.ExtensionContext) {
    const serverDll = path.join(
        context.extensionPath,
        '.server',
        'Prism.LanguageServer',
        'Prism.LanguageServer.dll'
    );

    const serverOptions: ServerOptions = {
        run: {
            command: 'dotnet',
            args: [serverDll],
            transport: TransportKind.stdio
        },
        debug: {
            command: 'dotnet',
            args: [serverDll],
            transport: TransportKind.stdio
        }
    };

    const clientOptions: LanguageClientOptions = {
        documentSelector: [{ scheme: 'file', language: 'prism' }]
    }

    client = new LanguageClient(
        'prismLanguageServer',
        'Prism Language Server',
        serverOptions,
        clientOptions
    );

    await client.start();

    context.subscriptions.push({
        dispose: () => {
            void client?.stop();
        }
    });
}

// This method is called when your extension is deactivated
export async function deactivate() {
    await client?.stop();
}
