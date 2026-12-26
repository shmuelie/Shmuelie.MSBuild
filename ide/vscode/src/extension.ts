import * as vscode from 'vscode';
import { loadMetadata } from './metadata';
import { registerLanguageProviders } from './providers';
import {
  buildBundledFileAssociations,
  mergeCatalogs,
  mergeFileAssociations,
  type XmlFileAssociation
} from './xmlSchemaRegistrar';

export async function activate(context: vscode.ExtensionContext): Promise<void> {
  const metadata = loadMetadata(context.extensionPath);
  registerLanguageProviders(context, metadata);

  const configureSchemas = async (interactive: boolean): Promise<void> => {
    const xmlConfig = vscode.workspace.getConfiguration('xml');
    const existingAssociations = xmlConfig.get<XmlFileAssociation[]>('fileAssociations');
    const mergedAssociations = mergeFileAssociations(
      existingAssociations,
      buildBundledFileAssociations(context.extensionPath)
    );
    const existingCatalogs = xmlConfig.get<string[]>('catalogs');
    const mergedCatalogs = mergeCatalogs(existingCatalogs, context.extensionPath);

    await xmlConfig.update('fileAssociations', mergedAssociations, vscode.ConfigurationTarget.Global);
    await xmlConfig.update('catalogs', mergedCatalogs, vscode.ConfigurationTarget.Global);

    if (interactive) {
      vscode.window.showInformationMessage('Configured MSIX Packaging XSD schema associations for redhat.vscode-xml.');
    }
  };

  context.subscriptions.push(
    vscode.commands.registerCommand('msixPackaging.configureXmlSchemas', () => configureSchemas(true))
  );

  const extConfig = vscode.workspace.getConfiguration('msixPackaging');
  if (extConfig.get<boolean>('autoConfigureXmlExtension', true) && vscode.extensions.getExtension('redhat.vscode-xml')) {
    await configureSchemas(false);
  }
}

export function deactivate(): void {
  // No-op; VS Code disposes registered subscriptions automatically.
}
