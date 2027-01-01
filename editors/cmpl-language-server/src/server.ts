import {
  createConnection,
  DidChangeConfigurationNotification,
  ProposedFeatures,
  TextDocuments,
  TextDocumentSyncKind,
  type ServerCapabilities,
} from 'vscode-languageserver/node.js';
import { TextDocument } from 'vscode-languageserver-textdocument';
import { provideCompletion } from './completion.js';
import { provideDiagnostics } from './diagnostics.js';
import { provideHover } from './hover.js';
import { analyzeDocument, type AnalyzedDocument } from './model.js';
import {
  provideDefinition,
  provideDocumentHighlights,
  provideDocumentSymbols,
  provideReferences,
} from './navigation.js';

const SETTINGS_SECTION = 'cmpl';

const CAPABILITIES: ServerCapabilities = {
  textDocumentSync: TextDocumentSyncKind.Incremental,
  hoverProvider: true,
  completionProvider: {
    triggerCharacters: [':', '"', "'", '{', ' ', '-'],
  },
  definitionProvider: true,
  referencesProvider: true,
  documentHighlightProvider: true,
  documentSymbolProvider: true,
};

const isRecord = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null;

function diagnosticsEnabled(settings: unknown): boolean | undefined {
  const root = isRecord(settings) && SETTINGS_SECTION in settings ? settings[SETTINGS_SECTION] : settings;
  const diagnostics = isRecord(root) ? root['diagnostics'] : undefined;
  const enable = isRecord(diagnostics) ? diagnostics['enable'] : undefined;
  return typeof enable === 'boolean' ? enable : undefined;
}

const connection = createConnection(ProposedFeatures.all);
const documents = new TextDocuments(TextDocument);
const cache = new Map<string, { version: number; analyzed: AnalyzedDocument }>();

let showDiagnostics = true;
let supportsSnippets = false;
let canPullSettings = false;
let canRegisterSettings = false;

function getAnalyzed(uri: string): AnalyzedDocument | undefined {
  const doc = documents.get(uri);
  if (!doc) return undefined;
  const cached = cache.get(uri);
  if (cached && cached.version === doc.version) return cached.analyzed;
  const analyzed = analyzeDocument(doc);
  cache.set(uri, { version: doc.version, analyzed });
  return analyzed;
}

function publish(doc: TextDocument): void {
  const analyzed = getAnalyzed(doc.uri);
  const diagnostics = showDiagnostics && analyzed ? provideDiagnostics(analyzed) : [];
  void connection.sendDiagnostics({ uri: doc.uri, version: doc.version, diagnostics });
}

function updateSettings(settings: unknown): void {
  const enabled = diagnosticsEnabled(settings);
  if (enabled === undefined || enabled === showDiagnostics) return;
  showDiagnostics = enabled;
  for (const doc of documents.all()) publish(doc);
}

connection.onInitialize(({ capabilities, initializationOptions }) => {
  supportsSnippets = capabilities.textDocument?.completion?.completionItem?.snippetSupport === true;
  canPullSettings = capabilities.workspace?.configuration === true;
  canRegisterSettings = capabilities.workspace?.didChangeConfiguration?.dynamicRegistration === true;
  updateSettings(initializationOptions);
  return {
    capabilities: CAPABILITIES,
    serverInfo: {
      name: 'cmpl-language-server',
      version: process.env['SERVER_VERSION'] ?? 'dev',
    },
  };
});

connection.onInitialized(async () => {
  if (canRegisterSettings) {
    try {
      await connection.client.register(DidChangeConfigurationNotification.type, {
        section: SETTINGS_SECTION,
      });
    } catch {
      // Ignore clients that reject dynamic registration.
    }
  }
  if (canPullSettings) {
    try {
      const settings: unknown = await connection.workspace.getConfiguration(SETTINGS_SECTION);
      updateSettings(settings);
    } catch {
      // Ignore clients that do not answer workspace/configuration.
    }
  }
});

connection.onDidChangeConfiguration(({ settings }) => {
  updateSettings(settings);
});

documents.onDidChangeContent(({ document }) => publish(document));
documents.onDidClose(({ document }) => {
  cache.delete(document.uri);
  void connection.sendDiagnostics({ uri: document.uri, diagnostics: [] });
});

connection.onHover(({ textDocument, position }) => {
  const analyzed = getAnalyzed(textDocument.uri);
  return analyzed ? provideHover(analyzed, position) : null;
});

connection.onCompletion(({ textDocument, position }) => {
  const analyzed = getAnalyzed(textDocument.uri);
  return analyzed ? provideCompletion(analyzed, position, supportsSnippets) : [];
});

connection.onDefinition(({ textDocument, position }) => {
  const analyzed = getAnalyzed(textDocument.uri);
  return analyzed ? provideDefinition(analyzed, position) : [];
});

connection.onReferences(({ textDocument, position, context }) => {
  const analyzed = getAnalyzed(textDocument.uri);
  return analyzed ? provideReferences(analyzed, position, context.includeDeclaration) : [];
});

connection.onDocumentHighlight(({ textDocument, position }) => {
  const analyzed = getAnalyzed(textDocument.uri);
  return analyzed ? provideDocumentHighlights(analyzed, position) : [];
});

connection.onDocumentSymbol(({ textDocument }) => {
  const analyzed = getAnalyzed(textDocument.uri);
  return analyzed ? provideDocumentSymbols(analyzed) : [];
});

documents.listen(connection);
connection.listen();
