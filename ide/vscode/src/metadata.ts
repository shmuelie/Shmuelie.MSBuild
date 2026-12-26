import * as fs from 'node:fs';
import * as path from 'node:path';

export interface MsixEnumValue {
  name: string;
  displayName: string;
  description?: string;
}

export interface MsixCategory {
  name: string;
  displayName: string;
}

export interface MsixPropertyMetadata {
  name: string;
  category: string;
  displayName: string;
  description: string;
  type: 'string' | 'bool' | 'enum';
  defaultValue?: string | boolean;
  subtype?: string;
  persistence: 'ProjectFile' | 'UserFile';
  inPropertyPage: boolean;
  enumValues?: MsixEnumValue[];
}

export interface MsixItemMetadataField {
  name: string;
  type: 'string' | 'bool' | 'enum';
  description: string;
  enumValues?: string[];
}

export interface MsixItemMetadata {
  name: string;
  description: string;
  metadata: MsixItemMetadataField[];
}

export interface MsixTargetMetadata {
  name: string;
  displayName: string;
  description: string;
  properties?: Record<string, string>;
}

export interface MsixMarkerMetadata {
  comment: string;
  section: string;
  required: boolean;
}

export interface MsixDiagnosticMetadata {
  code: string;
  summary: string;
}

export interface MsixSchemaMetadata {
  schemaVersion: string;
  sdkId: string;
  categories: MsixCategory[];
  properties: MsixPropertyMetadata[];
  items: MsixItemMetadata[];
  targets: MsixTargetMetadata[];
  markers: MsixMarkerMetadata[];
  diagnostics: MsixDiagnosticMetadata[];
}

export function loadMetadata(extensionRoot: string): MsixSchemaMetadata {
  const metadataPath = path.join(extensionRoot, 'schemas', 'msix-metadata.json');
  const raw = fs.readFileSync(metadataPath, 'utf8');
  return JSON.parse(raw) as MsixSchemaMetadata;
}
