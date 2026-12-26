import * as crypto from 'node:crypto';
import * as path from 'node:path';
import * as vscode from 'vscode';
import type { MsixSchemaMetadata } from './metadata';
import {
  loadProjectState,
  saveProjectState,
  type MsixContentEntry,
  type ProjectReferenceEntry
} from './projectModel';
import { createMsixTask } from './taskProvider';
import { buildPropertyEditorHtml } from './webviewHtml';

interface SaveMessagePayload {
  properties: Record<string, string>;
  projectReferences: ProjectReferenceEntry[];
  msixContents: MsixContentEntry[];
}

export function openPropertyEditorPanel(
  projectPath: string,
  metadata: MsixSchemaMetadata
): void {
  const projectName = path.basename(projectPath, '.msbuildproj');
  const panel = vscode.window.createWebviewPanel(
    'msixPackagingProperties',
    `MSIX Properties: ${projectName}`,
    vscode.ViewColumn.Active,
    {
      enableScripts: true,
      retainContextWhenHidden: true
    }
  );

  const state = loadProjectState(projectPath, metadata);
  const nonce = crypto.randomBytes(16).toString('hex');
  panel.webview.html = buildPropertyEditorHtml(state, metadata, nonce);

  panel.webview.onDidReceiveMessage(async (message: { type?: string; payload?: SaveMessagePayload; target?: string }) => {
    if (message.type === 'save' && message.payload) {
      saveProjectState(
        {
          projectPath: state.projectPath,
          userFilePath: state.userFilePath,
          properties: message.payload.properties,
          projectReferences: message.payload.projectReferences,
          msixContents: message.payload.msixContents
        },
        metadata
      );
      await panel.webview.postMessage({
        type: 'saved',
        message: `Saved ${path.basename(state.projectPath)} and ${path.basename(state.userFilePath)}.`
      });
    } else if (message.type === 'runTarget' && message.target) {
      const targetMeta = metadata.targets.find((t) => t.name === message.target);
      if (!targetMeta) {
        return;
      }
      const configuration = vscode.workspace
        .getConfiguration('msixPackaging')
        .get<string>('defaultConfiguration', 'Debug');
      const task = createMsixTask(projectPath, projectName, targetMeta, configuration);
      await vscode.tasks.executeTask(task);
    }
  });
}
