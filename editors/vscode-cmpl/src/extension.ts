import { existsSync } from 'node:fs';
import * as vscode from 'vscode';
import {
  LanguageClient,
  TransportKind,
  type LanguageClientOptions,
  type ServerOptions,
} from 'vscode-languageclient/node.js';

let client: LanguageClient | undefined;

function createClient(context: vscode.ExtensionContext): LanguageClient {
  const serverModule = context.asAbsolutePath('dist/server/server.cjs');
  if (!existsSync(serverModule)) {
    throw new Error(`CMPL language server bundle not found: ${serverModule}`);
  }

  const serverOptions: ServerOptions = {
    run: { module: serverModule, transport: TransportKind.stdio },
    debug: {
      module: serverModule,
      transport: TransportKind.stdio,
      options: { execArgv: ['--nolazy', '--inspect=6029'] },
    },
  };

  const clientOptions: LanguageClientOptions = {
    documentSelector: [{ language: 'cmpl' }],
    initializationOptions: {
      diagnostics: {
        enable: vscode.workspace.getConfiguration('cmpl').get<boolean>('diagnostics.enable', true),
      },
    },
    synchronize: {
      configurationSection: 'cmpl',
    },
  };

  return new LanguageClient('cmpl', 'CMPL Language Server', serverOptions, clientOptions);
}

export async function activate(context: vscode.ExtensionContext): Promise<void> {
  client = createClient(context);
  await client.start();

  context.subscriptions.push(
    vscode.commands.registerCommand('cmpl.restartServer', async () => {
      if (!client) return;
      await client.restart();
      void vscode.window.showInformationMessage('CMPL Language Server restarted.');
    }),
  );
}

export async function deactivate(): Promise<void> {
  if (client) {
    await client.stop();
    client = undefined;
  }
}
