import * as path from 'node:path';
import * as vscode from 'vscode';
import { buildMsBuildArgs } from './projectModel';

export interface MsixDebugConfiguration extends vscode.DebugConfiguration {
  type: 'msixPackaging';
  project?: string;
  configuration?: string;
  applicationId?: string;
  deployMode?: 'layout' | 'msix';
  attachTarget?: string;
}

export class MsixDebugConfigurationProvider implements vscode.DebugConfigurationProvider {
  public async resolveDebugConfiguration(
    folder: vscode.WorkspaceFolder | undefined,
    config: MsixDebugConfiguration
  ): Promise<vscode.DebugConfiguration | undefined> {
    if (!config.project) {
      const candidates = await vscode.workspace.findFiles('**/*.msbuildproj', '**/node_modules/**', 5);
      if (candidates.length === 0) {
        vscode.window.showErrorMessage('No .msbuildproj MSIX packaging project was found in the workspace.');
        return undefined;
      }
      config.project = candidates[0].fsPath;
    }

    const configuration = config.configuration ?? 'Debug';
    const deployMode = config.deployMode ?? 'layout';
    const projectPath = resolveWorkspacePath(config.project, folder);

    const deployProps: Record<string, string> = {
      MsixDeployOnBuild: 'true',
      MsixDeployMode: deployMode
    };
    if (config.applicationId) {
      deployProps.MsixLaunchApplicationId = config.applicationId;
    }

    // Deploy layout/MSIX, then invoke LaunchMsix so the app runs with package identity (#14).
    const deployArgs = buildMsBuildArgs(projectPath, 'Deploy', configuration, deployProps);
    const launchArgs = buildMsBuildArgs(projectPath, 'LaunchMsix', configuration, config.applicationId ? { MsixLaunchApplicationId: config.applicationId } : undefined);

    const deployTask = new vscode.Task(
      { type: 'msixPackaging', target: 'Deploy', project: projectPath, configuration },
      folder ?? vscode.TaskScope.Workspace,
      `Deploy & Launch (${path.basename(projectPath, '.msbuildproj')})`,
      'msixPackaging',
      new vscode.ShellExecution(`dotnet ${quoteArgs(deployArgs)} && dotnet ${quoteArgs(launchArgs)}`, {
        cwd: path.dirname(projectPath)
      }),
      '$msix-msbuild'
    );

    await vscode.tasks.executeTask(deployTask);

    if (config.attachTarget) {
      return {
        name: `Attach to ${config.attachTarget}`,
        type: 'coreclr',
        request: 'attach',
        processName: config.attachTarget
      };
    }

    return undefined;
  }
}

function resolveWorkspacePath(raw: string, folder: vscode.WorkspaceFolder | undefined): string {
  if (folder) {
    return raw.replace(/\$\{workspaceFolder\}/g, folder.uri.fsPath);
  }
  return raw;
}

function quoteArgs(args: readonly string[]): string {
  return args.map((arg) => (arg.includes(' ') ? `"${arg}"` : arg)).join(' ');
}
