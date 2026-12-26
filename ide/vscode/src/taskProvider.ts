import * as path from 'node:path';
import * as vscode from 'vscode';
import type { MsixSchemaMetadata, MsixTargetMetadata } from './metadata';
import { buildMsBuildArgs } from './projectModel';

export interface MsixTaskDefinition extends vscode.TaskDefinition {
  type: 'msixPackaging';
  target: string;
  project?: string;
  configuration?: string;
  properties?: Record<string, string>;
}

export class MsixTaskProvider implements vscode.TaskProvider {
  public static readonly TaskType = 'msixPackaging';

  constructor(private readonly metadata: MsixSchemaMetadata) {}

  public async provideTasks(): Promise<vscode.Task[]> {
    const projects = await vscode.workspace.findFiles('**/*.msbuildproj', '**/node_modules/**');
    const configuration = vscode.workspace
      .getConfiguration('msixPackaging')
      .get<string>('defaultConfiguration', 'Debug');

    const tasks: vscode.Task[] = [];
    for (const uri of projects) {
      const projectName = path.basename(uri.fsPath, '.msbuildproj');
      for (const targetMeta of this.metadata.targets) {
        tasks.push(createMsixTask(uri.fsPath, projectName, targetMeta, configuration));
      }
    }
    return tasks;
  }

  public resolveTask(task: vscode.Task): vscode.Task | undefined {
    const definition = task.definition as MsixTaskDefinition;
    if (definition.type !== MsixTaskProvider.TaskType || !definition.target) {
      return undefined;
    }

    const projectPath = definition.project;
    if (!projectPath) {
      return undefined;
    }

    const configuration = definition.configuration ?? 'Debug';
    const args = buildMsBuildArgs(projectPath, definition.target, configuration, definition.properties);
    const execution = new vscode.ProcessExecution('dotnet', args, {
      cwd: path.dirname(projectPath)
    });

    const resolved = new vscode.Task(
      definition,
      task.scope ?? vscode.TaskScope.Workspace,
      task.name,
      'msixPackaging',
      execution,
      '$msix-msbuild'
    );
    resolved.group = definition.target === 'Build' ? vscode.TaskGroup.Build : undefined;
    return resolved;
  }
}

export function createMsixTask(
  projectPath: string,
  projectName: string,
  targetMeta: MsixTargetMetadata,
  configuration: string
): vscode.Task {
  const definition: MsixTaskDefinition = {
    type: MsixTaskProvider.TaskType,
    target: targetMeta.name,
    project: projectPath,
    configuration,
    properties: targetMeta.properties
  };

  const args = buildMsBuildArgs(projectPath, targetMeta.name, configuration, targetMeta.properties);
  const execution = new vscode.ProcessExecution('dotnet', args, {
    cwd: path.dirname(projectPath)
  });

  const task = new vscode.Task(
    definition,
    vscode.TaskScope.Workspace,
    `${targetMeta.displayName} (${projectName})`,
    'msixPackaging',
    execution,
    '$msix-msbuild'
  );
  if (targetMeta.name === 'Build') {
    task.group = vscode.TaskGroup.Build;
  } else if (targetMeta.name === 'Clean') {
    task.group = vscode.TaskGroup.Clean;
  }
  return task;
}
