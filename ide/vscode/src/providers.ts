import * as vscode from 'vscode';
import type { MsixSchemaMetadata } from './metadata';
import {
  detectDocumentKind,
  getCompletions,
  getHover,
  validateDocument
} from './xmlContext';

const XML_SELECTOR: vscode.DocumentSelector = [
  { language: 'xml', scheme: 'file' },
  { pattern: '**/*.msbuildproj', scheme: 'file' },
  { pattern: '**/*.msbuildproj.user', scheme: 'file' },
  { pattern: '**/AppxFragment.xml', scheme: 'file' },
  { pattern: '**/Package.base.appxmanifest', scheme: 'file' }
];

export function registerLanguageProviders(
  context: vscode.ExtensionContext,
  metadata: MsixSchemaMetadata
): void {
  const diagnostics = vscode.languages.createDiagnosticCollection('msixPackaging');
  context.subscriptions.push(diagnostics);

  const completionProvider: vscode.CompletionItemProvider = {
    provideCompletionItems(document, position) {
      const text = document.getText();
      const kind = detectDocumentKind(document.fileName, text);
      if (kind === 'unknown') {
        return undefined;
      }

      const offset = document.offsetAt(position);
      const candidates = getCompletions(kind, text, offset, metadata);
      return candidates.map((candidate) => {
        const item = new vscode.CompletionItem(candidate.label, mapCompletionKind(candidate.kind));
        item.detail = candidate.detail;
        if (candidate.documentation) {
          item.documentation = new vscode.MarkdownString(candidate.documentation);
        }
        if (candidate.insertText) {
          item.insertText = new vscode.SnippetString(candidate.insertText);
        }
        return item;
      });
    }
  };

  const hoverProvider: vscode.HoverProvider = {
    provideHover(document, position) {
      const text = document.getText();
      const kind = detectDocumentKind(document.fileName, text);
      if (kind === 'unknown') {
        return undefined;
      }

      const offset = document.offsetAt(position);
      const hover = getHover(kind, text, offset, metadata);
      return hover ? new vscode.Hover(new vscode.MarkdownString(hover.markdown)) : undefined;
    }
  };

  const refreshDiagnostics = (document: vscode.TextDocument): void => {
    const text = document.getText();
    const kind = detectDocumentKind(document.fileName, text);
    if (kind === 'unknown') {
      diagnostics.delete(document.uri);
      return;
    }

    const issues = validateDocument(kind, text, metadata);
    const vscodeDiagnostics = issues.map((issue) => {
      const range = new vscode.Range(issue.line, issue.startChar, issue.line, Math.max(issue.endChar, issue.startChar + 1));
      const severity = issue.severity === 'error'
        ? vscode.DiagnosticSeverity.Error
        : vscode.DiagnosticSeverity.Warning;
      const diag = new vscode.Diagnostic(range, issue.message, severity);
      diag.code = issue.code;
      diag.source = 'Shmuelie.MSBuild.MsixPackaging';
      return diag;
    });
    diagnostics.set(document.uri, vscodeDiagnostics);
  };

  context.subscriptions.push(
    vscode.languages.registerCompletionItemProvider(XML_SELECTOR, completionProvider, '<', ' ', '"', '>'),
    vscode.languages.registerHoverProvider(XML_SELECTOR, hoverProvider),
    vscode.workspace.onDidOpenTextDocument(refreshDiagnostics),
    vscode.workspace.onDidChangeTextDocument((e) => refreshDiagnostics(e.document)),
    vscode.workspace.onDidCloseTextDocument((doc) => diagnostics.delete(doc.uri))
  );

  for (const doc of vscode.workspace.textDocuments) {
    refreshDiagnostics(doc);
  }
}

function mapCompletionKind(kind: 'property' | 'element' | 'attribute' | 'value'): vscode.CompletionItemKind {
  switch (kind) {
    case 'property':
      return vscode.CompletionItemKind.Property;
    case 'element':
      return vscode.CompletionItemKind.Class;
    case 'attribute':
      return vscode.CompletionItemKind.Field;
    case 'value':
      return vscode.CompletionItemKind.EnumMember;
  }
}
