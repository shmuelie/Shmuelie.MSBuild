import * as fs from 'node:fs';
import type { MsixSchemaMetadata } from './metadata';

export interface ProjectReferenceEntry {
  include: string;
  layoutDir: string;
  publishTarget?: string;
  selfContained?: string;
  publishAot?: string;
  runtimeIdentifier?: string;
}

export interface MsixContentEntry {
  include: string;
  packagePath: string;
}

export interface MsixProjectState {
  projectPath: string;
  userFilePath: string;
  properties: Record<string, string>;
  projectReferences: ProjectReferenceEntry[];
  msixContents: MsixContentEntry[];
}

export function isMsixPackagingProjectXml(xml: string): boolean {
  return /Shmuelie\.MSBuild\.MsixPackaging/i.test(xml);
}

export function getUserFilePath(projectPath: string): string {
  return `${projectPath}.user`;
}

export function readPropertyValues(xml: string, propertyNames: readonly string[]): Record<string, string> {
  const values: Record<string, string> = {};
  for (const name of propertyNames) {
    const regex = new RegExp(`<${escapeRegex(name)}(?:\\s[^>]*)?>([^<]*)</${escapeRegex(name)}>`, 'g');
    let match: RegExpExecArray | null;
    while ((match = regex.exec(xml)) !== null) {
      values[name] = unescapeXml(match[1].trim());
    }
  }
  return values;
}

export function parseProjectReferences(xml: string): ProjectReferenceEntry[] {
  const results: ProjectReferenceEntry[] = [];
  const regex = /<ProjectReference\b([^>]*?)(?:\/>|>([\s\S]*?)<\/ProjectReference>)/g;
  let match: RegExpExecArray | null;
  while ((match = regex.exec(xml)) !== null) {
    const attrs = parseAttributes(match[1]);
    const body = match[2] ?? '';
    const include = attrs.Include ?? '';
    if (!include) {
      continue;
    }
    results.push({
      include,
      layoutDir: attrs.LayoutDir ?? readChildElement(body, 'LayoutDir') ?? '',
      publishTarget: attrs.PublishTarget ?? readChildElement(body, 'PublishTarget'),
      selfContained: attrs.SelfContained ?? readChildElement(body, 'SelfContained'),
      publishAot: attrs.PublishAot ?? readChildElement(body, 'PublishAot'),
      runtimeIdentifier: attrs.RuntimeIdentifier ?? readChildElement(body, 'RuntimeIdentifier')
    });
  }
  return results;
}

export function parseMsixContents(xml: string): MsixContentEntry[] {
  const results: MsixContentEntry[] = [];
  const regex = /<MsixContent\b([^>]*?)(?:\/>|>([\s\S]*?)<\/MsixContent>)/g;
  let match: RegExpExecArray | null;
  while ((match = regex.exec(xml)) !== null) {
    const attrs = parseAttributes(match[1]);
    const body = match[2] ?? '';
    const include = attrs.Include ?? '';
    if (!include) {
      continue;
    }
    results.push({
      include,
      packagePath: attrs.PackagePath ?? readChildElement(body, 'PackagePath') ?? ''
    });
  }
  return results;
}

export function loadProjectState(projectPath: string, metadata: MsixSchemaMetadata): MsixProjectState {
  const userFilePath = getUserFilePath(projectPath);
  const projectXml = fs.existsSync(projectPath) ? fs.readFileSync(projectPath, 'utf8') : '';
  const userXml = fs.existsSync(userFilePath) ? fs.readFileSync(userFilePath, 'utf8') : '';

  const allPropNames = metadata.properties.map((p) => p.name);
  const projectProps = readPropertyValues(projectXml, allPropNames);
  const userProps = readPropertyValues(userXml, allPropNames);

  return {
    projectPath,
    userFilePath,
    properties: { ...projectProps, ...userProps },
    projectReferences: parseProjectReferences(projectXml),
    msixContents: parseMsixContents(projectXml)
  };
}

export function setPropertyInXml(xml: string, propertyName: string, value: string | undefined): string {
  const eol = xml.includes('\r\n') ? '\r\n' : '\n';
  const trimmed = value?.trim() ?? '';
  const tagRegex = new RegExp(
    `([ \\t]*)<${escapeRegex(propertyName)}(?:\\s[^>]*)?>[^<]*</${escapeRegex(propertyName)}>[ \\t]*(?:\\r?\\n)?`
  );

  if (trimmed.length === 0) {
    return xml.replace(tagRegex, '');
  }

  const escapedValue = escapeXml(trimmed);
  if (tagRegex.test(xml)) {
    return xml.replace(tagRegex, `$1<${propertyName}>${escapedValue}</${propertyName}>${eol}`);
  }

  const propGroupClose = xml.indexOf('</PropertyGroup>');
  if (propGroupClose >= 0) {
    const before = xml.slice(0, propGroupClose);
    const after = xml.slice(propGroupClose);
    const needsLeadingNewline = before.length > 0 && !before.endsWith('\n');
    return `${before}${needsLeadingNewline ? eol : ''}    <${propertyName}>${escapedValue}</${propertyName}>${eol}  ${after.trimStart()}`;
  }

  const projectClose = xml.lastIndexOf('</Project>');
  const newBlock = `  <PropertyGroup>${eol}    <${propertyName}>${escapedValue}</${propertyName}>${eol}  </PropertyGroup>${eol}`;
  if (projectClose >= 0) {
    return `${xml.slice(0, projectClose)}${newBlock}${xml.slice(projectClose)}`;
  }

  return `<Project>${eol}${newBlock}</Project>${eol}`;
}

export function updateProjectItemsInXml(
  xml: string,
  projectReferences: readonly ProjectReferenceEntry[],
  msixContents: readonly MsixContentEntry[]
): string {
  const eol = xml.includes('\r\n') ? '\r\n' : '\n';

  let updated = xml
    .replace(/[ \t]*<ProjectReference\b[^>]*?(?:\/>|>[\s\S]*?<\/ProjectReference>)[ \t]*\r?\n?/g, '')
    .replace(/[ \t]*<MsixContent\b[^>]*?(?:\/>|>[\s\S]*?<\/MsixContent>)[ \t]*\r?\n?/g, '');

  const lines: string[] = [];
  for (const ref of projectReferences) {
    if (!ref.include.trim()) {
      continue;
    }
    const attrs: string[] = [`Include="${escapeXml(ref.include.trim())}"`];
    if (ref.layoutDir.trim()) {
      attrs.push(`LayoutDir="${escapeXml(ref.layoutDir.trim())}"`);
    }
    if (ref.publishTarget?.trim()) {
      attrs.push(`PublishTarget="${escapeXml(ref.publishTarget.trim())}"`);
    }
    if (ref.selfContained?.trim()) {
      attrs.push(`SelfContained="${escapeXml(ref.selfContained.trim())}"`);
    }
    if (ref.publishAot?.trim()) {
      attrs.push(`PublishAot="${escapeXml(ref.publishAot.trim())}"`);
    }
    if (ref.runtimeIdentifier?.trim()) {
      attrs.push(`RuntimeIdentifier="${escapeXml(ref.runtimeIdentifier.trim())}"`);
    }
    lines.push(`    <ProjectReference ${attrs.join(' ')} />`);
  }

  for (const content of msixContents) {
    if (!content.include.trim()) {
      continue;
    }
    const attrs: string[] = [`Include="${escapeXml(content.include.trim())}"`];
    if (content.packagePath.trim()) {
      attrs.push(`PackagePath="${escapeXml(content.packagePath.trim())}"`);
    }
    lines.push(`    <MsixContent ${attrs.join(' ')} />`);
  }

  if (lines.length === 0) {
    return updated;
  }

  const block = `${lines.join(eol)}${eol}`;
  const itemGroupClose = updated.indexOf('</ItemGroup>');
  if (itemGroupClose >= 0) {
    const before = updated.slice(0, itemGroupClose);
    const after = updated.slice(itemGroupClose);
    const prefix = before.endsWith('\n') ? '' : eol;
    return `${before}${prefix}${block}  ${after.trimStart()}`;
  }

  const projectClose = updated.lastIndexOf('</Project>');
  const newItemGroup = `  <ItemGroup>${eol}${block}  </ItemGroup>${eol}`;
  if (projectClose >= 0) {
    return `${updated.slice(0, projectClose)}${newItemGroup}${updated.slice(projectClose)}`;
  }
  return `${updated}${eol}${newItemGroup}`;
}

export function saveProjectState(
  state: MsixProjectState,
  metadata: MsixSchemaMetadata
): void {
  let projectXml = fs.existsSync(state.projectPath)
    ? fs.readFileSync(state.projectPath, 'utf8')
    : '<Project Sdk="Shmuelie.MSBuild.MsixPackaging">\n</Project>\n';

  let userXml = fs.existsSync(state.userFilePath)
    ? fs.readFileSync(state.userFilePath, 'utf8')
    : '';
  let userDirty = false;

  for (const prop of metadata.properties) {
    if (!(prop.name in state.properties)) {
      continue;
    }
    const value = state.properties[prop.name];
    if (prop.persistence === 'UserFile') {
      const next = setPropertyInXml(userXml || '<Project>\n</Project>\n', prop.name, value);
      if (next !== userXml) {
        userXml = next;
        userDirty = true;
      }
    } else {
      projectXml = setPropertyInXml(projectXml, prop.name, value);
    }
  }

  projectXml = updateProjectItemsInXml(projectXml, state.projectReferences, state.msixContents);
  fs.writeFileSync(state.projectPath, projectXml, 'utf8');

  if (userDirty || fs.existsSync(state.userFilePath)) {
    fs.writeFileSync(state.userFilePath, userXml, 'utf8');
  }
}

export function buildMsBuildArgs(
  projectPath: string,
  target: string,
  configuration: string,
  extraProperties?: Record<string, string>
): string[] {
  const args = ['msbuild', projectPath, `-p:Configuration=${configuration}`];
  if (target !== 'Build') {
    args.push(`-t:${target}`);
  }
  if (extraProperties) {
    for (const [key, value] of Object.entries(extraProperties)) {
      args.push(`-p:${key}=${value}`);
    }
  }
  return args;
}

function parseAttributes(attrText: string): Record<string, string> {
  const attrs: Record<string, string> = {};
  const regex = /([A-Za-z0-9_.:-]+)\s*=\s*"([^"]*)"/g;
  let match: RegExpExecArray | null;
  while ((match = regex.exec(attrText)) !== null) {
    attrs[match[1]] = unescapeXml(match[2]);
  }
  return attrs;
}

function readChildElement(body: string, elementName: string): string | undefined {
  const regex = new RegExp(`<${escapeRegex(elementName)}(?:\\s[^>]*)?>([^<]*)</${escapeRegex(elementName)}>`);
  const match = regex.exec(body);
  return match ? unescapeXml(match[1].trim()) : undefined;
}

function escapeXml(value: string): string {
  return value
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function unescapeXml(value: string): string {
  return value
    .replace(/&quot;/g, '"')
    .replace(/&gt;/g, '>')
    .replace(/&lt;/g, '<')
    .replace(/&amp;/g, '&');
}

function escapeRegex(value: string): string {
  return value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}
