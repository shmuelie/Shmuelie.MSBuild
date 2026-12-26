import * as path from 'node:path';
import type {
  MsixItemMetadata,
  MsixItemMetadataField,
  MsixPropertyMetadata,
  MsixSchemaMetadata
} from './metadata';

export type MsixDocumentKind = 'msbuildproj' | 'appxfragment' | 'base-manifest' | 'unknown';

export interface CompletionCandidate {
  label: string;
  kind: 'property' | 'element' | 'attribute' | 'value';
  detail?: string;
  documentation?: string;
  insertText?: string;
}

export interface HoverResult {
  markdown: string;
}

export interface ValidationIssue {
  code: string;
  message: string;
  line: number;
  startChar: number;
  endChar: number;
  severity: 'error' | 'warning';
}

const FRAGMENT_ELEMENTS: Array<{ name: string; description: string; snippet?: string }> = [
  {
    name: 'AppxFragment',
    description: 'Structured multi-section AppxFragment root element routed by MergeAppxFragments.'
  },
  {
    name: 'Application',
    description: 'Packaged application entry merged at <!-- APPX_FRAGMENTS_INSERTED_HERE -->.',
    snippet: 'Application Id="${1:MyApp}" Executable="${2:MyApp\\\\MyApp.exe}" EntryPoint="Windows.FullTrustApplication">\n  $0\n</Application>'
  },
  {
    name: 'Capability',
    description: 'General MSIX package capability merged at <!-- APPX_CAPABILITIES_INSERTED_HERE -->.',
    snippet: 'Capability Name="${1:internetClient}" />'
  },
  {
    name: 'rescap:Capability',
    description: 'Restricted MSIX capability (for example runFullTrust, broadFileSystemAccess).',
    snippet: 'rescap:Capability Name="${1:runFullTrust}" />'
  },
  {
    name: 'DeviceCapability',
    description: 'Device capability (for example webcam, microphone, location) merged into <Capabilities>.',
    snippet: 'DeviceCapability Name="${1:webcam}" />'
  },
  {
    name: 'Extension',
    description: 'Application or package extension merged at <!-- APPX_EXTENSIONS_INSERTED_HERE -->.',
    snippet: 'Extension Category="${1:windows.appExecutionAlias}" />'
  },
  {
    name: 'uap5:Extension',
    description: 'UAP5 extension (for example windows.appExecutionAlias or windows.appExtensionHost).',
    snippet: 'uap5:Extension Category="${1:windows.appExecutionAlias}">\n  $0\n</uap5:Extension>'
  },
  {
    name: 'desktop:Extension',
    description: 'Desktop extension (for example windows.startupTask or windows.fullTrustProcess).',
    snippet: 'desktop:Extension Category="${1:windows.startupTask}" />'
  },
  {
    name: 'TargetDeviceFamily',
    description: 'Target Windows device family merged at <!-- APPX_DEPENDENCIES_INSERTED_HERE -->.',
    snippet: 'TargetDeviceFamily Name="${1:Windows.Desktop}" MinVersion="${2:10.0.17763.0}" MaxVersionTested="${3:10.0.26100.0}" />'
  },
  {
    name: 'PackageDependency',
    description: 'MSIX framework package dependency merged at <!-- APPX_DEPENDENCIES_INSERTED_HERE -->.',
    snippet: 'PackageDependency Name="${1:Microsoft.VCLibs.140.00.UWPDesktop}" MinVersion="${2:14.0.30704.0}" Publisher="${3:CN=Microsoft Corporation}" />'
  }
];

const FOUR_PART_VERSION_REGEX = /^\d{1,5}\.\d{1,5}\.\d{1,5}\.\d{1,5}$/;

export function detectDocumentKind(filePath: string, text: string): MsixDocumentKind {
  const fileName = path.basename(filePath).toLowerCase();
  if (fileName === 'appxfragment.xml' || fileName.endsWith('.appxfragment.xml')) {
    return 'appxfragment';
  }
  if (fileName === 'package.base.appxmanifest' || fileName.endsWith('.base.appxmanifest')) {
    return 'base-manifest';
  }
  if (fileName.endsWith('.msbuildproj') || fileName.endsWith('.msbuildproj.user')) {
    return 'msbuildproj';
  }
  if (fileName.endsWith('.csproj') && text.includes('Shmuelie.MSBuild.MsixPackaging')) {
    return 'msbuildproj';
  }
  return 'unknown';
}

export function getCompletions(
  kind: MsixDocumentKind,
  text: string,
  offset: number,
  metadata: MsixSchemaMetadata
): CompletionCandidate[] {
  const before = text.slice(0, offset);

  if (kind === 'appxfragment') {
    return getFragmentCompletions(before);
  }

  if (kind === 'base-manifest') {
    return getBaseManifestCompletions(before, metadata);
  }

  if (kind !== 'msbuildproj') {
    return [];
  }

  // Inside an open attribute value: <ProjectReference PublishTarget="...
  const attrValueMatch = before.match(/<([A-Za-z0-9_.:-]+)\b[^>]*\s([A-Za-z0-9_.:-]+)\s*=\s*"([^"]*)$/);
  if (attrValueMatch) {
    const [, elementName, attrName] = attrValueMatch;
    const item = findItem(metadata, elementName);
    const field = item?.metadata.find((m) => m.name === attrName);
    if (field) {
      return getFieldValueCompletions(field);
    }
    return [];
  }

  // Inside an open start tag for an item: <ProjectReference ...
  const openTagMatch = before.match(/<([A-Za-z0-9_.:-]+)\b([^>]*)$/);
  if (openTagMatch && !openTagMatch[1].startsWith('/')) {
    const elementName = openTagMatch[1];
    const tagTail = openTagMatch[2];
    if (/\s+$/.test(tagTail) || /\s+[A-Za-z0-9_.:-]*$/.test(tagTail)) {
      const item = findItem(metadata, elementName);
      if (item) {
        return item.metadata.map((m) => ({
          label: m.name,
          kind: 'attribute',
          detail: `${item.name} metadata (${m.type})`,
          documentation: m.description,
          insertText: `${m.name}="$1"`
        }));
      }
    }
  }

  // Inside a property value: <MsixDeployMode>|
  const propValueMatch = before.match(/<([A-Za-z0-9_]+)(?:\s[^>]*)?>([^<]*)$/);
  if (propValueMatch) {
    const propName = propValueMatch[1];
    const prop = metadata.properties.find((p) => p.name === propName);
    if (prop) {
      return getPropertyValueCompletions(prop);
    }
  }

  const enclosingGroup = findEnclosingContainer(before, ['PropertyGroup', 'ItemGroup']);
  if (enclosingGroup === 'PropertyGroup') {
    return metadata.properties.map((p) => ({
      label: p.name,
      kind: 'property',
      detail: `${p.displayName} (${p.persistence})`,
      documentation: formatPropertyMarkdown(p),
      insertText: `${p.name}>$1</${p.name}>`
    }));
  }

  if (enclosingGroup === 'ItemGroup') {
    return metadata.items.map((item) => ({
      label: item.name,
      kind: 'element',
      detail: 'MSIX Packaging item',
      documentation: item.description,
      insertText: `${item.name} Include="$1" />`
    }));
  }

  return [];
}

export function getHover(
  kind: MsixDocumentKind,
  text: string,
  offset: number,
  metadata: MsixSchemaMetadata
): HoverResult | undefined {
  const token = extractWordAtOffset(text, offset);
  if (!token) {
    return undefined;
  }

  if (kind === 'msbuildproj') {
    const prop = metadata.properties.find((p) => p.name === token);
    if (prop) {
      return { markdown: formatPropertyMarkdown(prop) };
    }

    const item = findItem(metadata, token);
    if (item) {
      const fields = item.metadata.map((m) => `- \`${m.name}\` (*${m.type}*): ${m.description}`).join('\n');
      return {
        markdown: `**\`<${item.name}>\`**\n\n${item.description}\n\n**Metadata:**\n${fields}`
      };
    }

    for (const candidateItem of metadata.items) {
      const field = candidateItem.metadata.find((m) => m.name === token);
      if (field) {
        return {
          markdown: `**\`${candidateItem.name}/@${field.name}\`** (*${field.type}*)\n\n${field.description}`
        };
      }
    }
  }

  if (kind === 'appxfragment') {
    const frag = FRAGMENT_ELEMENTS.find((e) => e.name === token || e.name.endsWith(':' + token));
    if (frag) {
      return { markdown: `**\`<${frag.name}>\`**\n\n${frag.description}` };
    }
  }

  if (kind === 'base-manifest') {
    const marker = metadata.markers.find((m) => m.comment.includes(token));
    if (marker) {
      return {
        markdown: `**\`${marker.comment}\`**\n\nTarget section: \`<${marker.section}>\` (${marker.required ? 'required' : 'optional'}).`
      };
    }
  }

  return undefined;
}

export function validateDocument(
  kind: MsixDocumentKind,
  text: string,
  metadata: MsixSchemaMetadata
): ValidationIssue[] {
  const issues: ValidationIssue[] = [];
  const lines = text.split(/\r?\n/);

  if (kind === 'msbuildproj') {
    for (let i = 0; i < lines.length; i++) {
      const lineText = lines[i];
      const propMatches = lineText.matchAll(/<([A-Za-z0-9_]+)(?:\s[^>]*)?>([^<]*)<\/\1>/g);
      for (const match of propMatches) {
        const propName = match[1];
        const value = match[2].trim();
        if (!value || value.includes('$(')) {
          continue;
        }
        const prop = metadata.properties.find((p) => p.name === propName);
        if (!prop) {
          continue;
        }

        const startChar = (match.index ?? 0) + match[0].indexOf('>') + 1;
        const endChar = startChar + match[2].length;

        if (prop.type === 'bool' && value !== 'true' && value !== 'false') {
          issues.push({
            code: 'MSIX001',
            message: `Property '${propName}' expects 'true' or 'false', got '${value}'.`,
            line: i,
            startChar,
            endChar,
            severity: 'error'
          });
        } else if (prop.type === 'enum' && prop.enumValues) {
          const allowed = prop.enumValues.map((v) => v.name);
          if (!allowed.includes(value)) {
            issues.push({
              code: 'MSIX002',
              message: `Property '${propName}' has invalid value '${value}'. Allowed values: ${allowed.filter(Boolean).join(', ')}.`,
              line: i,
              startChar,
              endChar,
              severity: 'error'
            });
          }
        } else if (propName === 'MsixPackageVersion' && !FOUR_PART_VERSION_REGEX.test(value)) {
          issues.push({
            code: 'MSIX003',
            message: `MsixPackageVersion '${value}' must be a four-part numeric version (e.g. 1.0.0.0).`,
            line: i,
            startChar,
            endChar,
            severity: 'error'
          });
        }
      }
    }
  } else if (kind === 'base-manifest') {
    const requiredMarker = metadata.markers.find((m) => m.required);
    if (requiredMarker && !text.includes(requiredMarker.comment)) {
      issues.push({
        code: 'MSIX010',
        message: `Base manifest is missing required marker ${requiredMarker.comment} inside <${requiredMarker.section}>.`,
        line: 0,
        startChar: 0,
        endChar: lines[0]?.length ?? 0,
        severity: 'error'
      });
    }
  } else if (kind === 'appxfragment') {
    const seenIds = new Set<string>();
    const appTagRegex = /<Application\b([^>]*)>/g;
    let match: RegExpExecArray | null;
    while ((match = appTagRegex.exec(text)) !== null) {
      const attrs = match[1];
      const pos = offsetToLineCol(text, match.index);
      const idMatch = attrs.match(/\bId\s*=\s*"([^"]*)"/);
      const exeMatch = attrs.match(/\bExecutable\s*=\s*"([^"]*)"/);
      const entryMatch = attrs.match(/\bEntryPoint\s*=\s*"([^"]*)"/);

      if (!idMatch || !idMatch[1].trim()) {
        issues.push({
          code: 'SHMX1004',
          message: "Application element is missing required 'Id' attribute.",
          line: pos.line,
          startChar: pos.col,
          endChar: pos.col + '<Application'.length,
          severity: 'error'
        });
      } else {
        const lowerId = idMatch[1].toLowerCase();
        if (seenIds.has(lowerId)) {
          issues.push({
            code: 'SHMX1009',
            message: `Duplicate Application Id '${idMatch[1]}' in fragment.`,
            line: pos.line,
            startChar: pos.col,
            endChar: pos.col + '<Application'.length,
            severity: 'error'
          });
        }
        seenIds.add(lowerId);
      }

      if (!exeMatch || !exeMatch[1].trim()) {
        issues.push({
          code: 'SHMX1004',
          message: "Application element is missing required 'Executable' attribute.",
          line: pos.line,
          startChar: pos.col,
          endChar: pos.col + '<Application'.length,
          severity: 'error'
        });
      }

      if (!entryMatch || !entryMatch[1].trim()) {
        issues.push({
          code: 'SHMX1004',
          message: "Application element is missing required 'EntryPoint' attribute.",
          line: pos.line,
          startChar: pos.col,
          endChar: pos.col + '<Application'.length,
          severity: 'error'
        });
      }
    }
  }

  return issues;
}

function getFragmentCompletions(before: string): CompletionCandidate[] {
  const openTagMatch = before.match(/<Application\b([^>]*)$/);
  if (openTagMatch) {
    return [
      { label: 'Id', kind: 'attribute', detail: 'Required', documentation: 'Unique Application identifier.', insertText: 'Id="$1"' },
      { label: 'Executable', kind: 'attribute', detail: 'Required', documentation: 'Relative path to the executable in the MSIX layout.', insertText: 'Executable="$1"' },
      { label: 'EntryPoint', kind: 'attribute', detail: 'Required', documentation: 'Activation entry point (Windows.FullTrustApplication).', insertText: 'EntryPoint="${1:Windows.FullTrustApplication}"' }
    ];
  }

  return FRAGMENT_ELEMENTS.map((e) => ({
    label: e.name,
    kind: 'element',
    detail: 'AppxFragment element',
    documentation: e.description,
    insertText: e.snippet
  }));
}

function getBaseManifestCompletions(before: string, metadata: MsixSchemaMetadata): CompletionCandidate[] {
  if (before.endsWith('<!--') || before.endsWith('<!-- ')) {
    return metadata.markers.map((m) => ({
      label: m.comment,
      kind: 'value',
      detail: `<${m.section}> marker (${m.required ? 'required' : 'optional'})`,
      documentation: `Replaced by MergeAppxFragments with merged <${m.section}> fragment elements.`,
      insertText: m.comment.replace(/^<!--\s*/, '')
    }));
  }
  return [];
}

function getPropertyValueCompletions(prop: MsixPropertyMetadata): CompletionCandidate[] {
  if (prop.type === 'bool') {
    return [
      { label: 'true', kind: 'value', detail: prop.displayName },
      { label: 'false', kind: 'value', detail: prop.displayName }
    ];
  }
  if (prop.type === 'enum' && prop.enumValues) {
    return prop.enumValues
      .filter((v) => v.name.length > 0)
      .map((v) => ({
        label: v.name,
        kind: 'value',
        detail: v.displayName,
        documentation: v.description
      }));
  }
  return [];
}

function getFieldValueCompletions(field: MsixItemMetadataField): CompletionCandidate[] {
  if (field.type === 'bool') {
    return [
      { label: 'true', kind: 'value', detail: field.name },
      { label: 'false', kind: 'value', detail: field.name }
    ];
  }
  if (field.type === 'enum' && field.enumValues) {
    return field.enumValues.map((v) => ({
      label: v,
      kind: 'value',
      detail: field.name
    }));
  }
  return [];
}

function findItem(metadata: MsixSchemaMetadata, name: string): MsixItemMetadata | undefined {
  return metadata.items.find((i) => i.name === name);
}

function findEnclosingContainer(before: string, containerNames: string[]): string | undefined {
  let latestName: string | undefined;
  let latestIndex = -1;

  for (const name of containerNames) {
    const openRegex = new RegExp(`<${name}\\b[^>]*>`, 'g');
    const closeRegex = new RegExp(`</${name}\\s*>`, 'g');

    let lastOpen = -1;
    let m: RegExpExecArray | null;
    while ((m = openRegex.exec(before)) !== null) {
      lastOpen = m.index;
    }

    let lastClose = -1;
    while ((m = closeRegex.exec(before)) !== null) {
      lastClose = m.index;
    }

    if (lastOpen > lastClose && lastOpen > latestIndex) {
      latestIndex = lastOpen;
      latestName = name;
    }
  }

  return latestName;
}

function formatPropertyMarkdown(prop: MsixPropertyMetadata): string {
  const lines = [
    `**\`<${prop.name}>\`** — *${prop.displayName}*`,
    '',
    prop.description,
    '',
    `- **Category**: ${prop.category}`,
    `- **Type**: \`${prop.type}\``,
    `- **Persistence**: \`${prop.persistence}\``
  ];
  if (prop.defaultValue !== undefined) {
    lines.push(`- **Default**: \`${String(prop.defaultValue)}\``);
  }
  if (prop.enumValues && prop.enumValues.length > 0) {
    const values = prop.enumValues
      .filter((v) => v.name.length > 0)
      .map((v) => `\`${v.name}\``)
      .join(', ');
    if (values) {
      lines.push(`- **Allowed values**: ${values}`);
    }
  }
  return lines.join('\n');
}

function extractWordAtOffset(text: string, offset: number): string | undefined {
  const isWordChar = (ch: string): boolean => /[A-Za-z0-9_:-]/.test(ch);
  let start = offset;
  let end = offset;
  while (start > 0 && isWordChar(text[start - 1])) {
    start--;
  }
  while (end < text.length && isWordChar(text[end])) {
    end++;
  }
  const word = text.slice(start, end);
  return word.length > 0 ? word : undefined;
}

function offsetToLineCol(text: string, offset: number): { line: number; col: number } {
  let line = 0;
  let lastNewline = -1;
  for (let i = 0; i < offset && i < text.length; i++) {
    if (text[i] === '\n') {
      line++;
      lastNewline = i;
    }
  }
  return { line, col: offset - lastNewline - 1 };
}
