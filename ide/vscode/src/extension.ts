import * as path from 'node:path';
import * as vscode from 'vscode';
import { MsixDebugConfigurationProvider } from './debugProvider';
import { loadMetadata, type MsixSchemaMetadata } from './metadata';
import { openPropertyEditorPanel } from './propertyEditorPanel';
import { registerLanguageProviders } from './providers';
import { createMsixTask, MsixTaskProvider } from './taskProvider';
import {
  buildBundledFileAssociations,
  mergeCatalogs,
  mergeFileAssociations,
  type XmlFileAssociation
} from './xmlSchemaRegistrar';

export async function activate(context: vscode.ExtensionContext): Promise<void> {
  const metadata = loadMetadata(context.extensionPath);
  registerLanguageProviders(context, metadata);

  context.subscriptions.push(
    vscode.tasks.registerTaskProvider(MsixTaskProvider.TaskType, new MsixTaskProvider(metadata)),
    vscode.debug.registerDebugConfigurationProvider('msixPackaging', new MsixDebugConfigurationProvider())
  );

  const resolveProjectPath = async (uri?: vscode.Uri): Promise<string | undefined> => {
    if (uri?.fsPath) {
      return uri.fsPath;
    }
    const active = vscode.window.activeTextEditor?.document.fileName;
    if (active && active.toLowerCase().endsWith('.msbuildproj')) {
      return active;
    }
    const matches = await vscode.workspace.findFiles('**/*.msbuildproj', '**/node_modules/**', 20);
    if (matches.length === 0) {
      vscode.window.showWarningMessage('No .msbuildproj MSIX packaging project was found in the workspace.');
      return undefined;
    }
    if (matches.length === 1) {
      return matches[0].fsPath;
    }
    const picked = await vscode.window.showQuickPick(
      matches.map((m) => ({ label: path.basename(m.fsPath), description: vscode.workspace.asRelativePath(m), fsPath: m.fsPath })),
      { placeHolder: 'Select an MSIX packaging project' }
    );
    return picked?.fsPath;
  };

  const runTargetCommand = async (targetName: string, uri?: vscode.Uri): Promise<void> => {
    const projectPath = await resolveProjectPath(uri);
    if (!projectPath) {
      return;
    }
    const targetMeta = metadata.targets.find((t) => t.name === targetName);
    if (!targetMeta) {
      return;
    }
    const configuration = vscode.workspace
      .getConfiguration('msixPackaging')
      .get<string>('defaultConfiguration', 'Debug');
    const task = createMsixTask(projectPath, path.basename(projectPath, '.msbuildproj'), targetMeta, configuration);
    await vscode.tasks.executeTask(task);
  };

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

  registerActionCommands(context, metadata, resolveProjectPath, runTargetCommand, configureSchemas);

  const extConfig = vscode.workspace.getConfiguration('msixPackaging');
  if (extConfig.get<boolean>('autoConfigureXmlExtension', true) && vscode.extensions.getExtension('redhat.vscode-xml')) {
    await configureSchemas(false);
  }
}

function registerActionCommands(
  context: vscode.ExtensionContext,
  metadata: MsixSchemaMetadata,
  resolveProjectPath: (uri?: vscode.Uri) => Promise<string | undefined>,
  runTargetCommand: (targetName: string, uri?: vscode.Uri) => Promise<void>,
  configureSchemas: (interactive: boolean) => Promise<void>
): void {
  context.subscriptions.push(
    vscode.commands.registerCommand('msixPackaging.openPropertyEditor', async (uri?: vscode.Uri) => {
      const projectPath = await resolveProjectPath(uri);
      if (projectPath) {
        openPropertyEditorPanel(projectPath, metadata);
      }
    }),
    vscode.commands.registerCommand('msixPackaging.build', (uri?: vscode.Uri) => runTargetCommand('Build', uri)),
    vscode.commands.registerCommand('msixPackaging.deploy', (uri?: vscode.Uri) => runTargetCommand('Deploy', uri)),
    vscode.commands.registerCommand('msixPackaging.registerLayout', (uri?: vscode.Uri) => runTargetCommand('RegisterMsixLayout', uri)),
    vscode.commands.registerCommand('msixPackaging.install', (uri?: vscode.Uri) => runTargetCommand('InstallMsix', uri)),
    vscode.commands.registerCommand('msixPackaging.uninstall', (uri?: vscode.Uri) => runTargetCommand('UninstallMsix', uri)),
    vscode.commands.registerCommand('msixPackaging.launch', (uri?: vscode.Uri) => runTargetCommand('LaunchMsix', uri)),
    vscode.commands.registerCommand('msixPackaging.bundle', (uri?: vscode.Uri) => runTargetCommand('BundleMsix', uri)),
    vscode.commands.registerCommand('msixPackaging.clean', (uri?: vscode.Uri) => runTargetCommand('Clean', uri)),
    vscode.commands.registerCommand('msixPackaging.configureXmlSchemas', () => configureSchemas(true))
  );
}

export function deactivate(): void {
  // No-op; VS Code disposes registered subscriptions automatically.
}
