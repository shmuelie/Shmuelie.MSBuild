import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const extensionRoot = path.resolve(__dirname, '..');
const sourceSchemasDir = path.resolve(extensionRoot, '..', '..', 'src', 'Shmuelie.MSBuild.MsixPackaging', 'schemas');
const targetSchemasDir = path.join(extensionRoot, 'schemas');
const targetSnippetsDir = path.join(extensionRoot, 'snippets');

if (!fs.existsSync(sourceSchemasDir)) {
  throw new Error(`Canonical schemas directory not found: ${sourceSchemasDir}`);
}

fs.mkdirSync(targetSchemasDir, { recursive: true });
fs.mkdirSync(targetSnippetsDir, { recursive: true });

for (const file of [
  'AppxFragment.xsd',
  'PackageBaseAppxManifest.xsd',
  'MsixPackaging.Project.xsd',
  'MsixPackaging.MSBuild.xsd',
  'catalog.xml',
  'msix-metadata.json'
]) {
  fs.copyFileSync(path.join(sourceSchemasDir, file), path.join(targetSchemasDir, file));
}

fs.copyFileSync(
  path.join(sourceSchemasDir, 'snippets', 'msix-packaging.json'),
  path.join(targetSnippetsDir, 'msix-packaging.json')
);

const repoLicense = path.resolve(extensionRoot, '..', '..', 'LICENSE');
if (fs.existsSync(repoLicense)) {
  fs.copyFileSync(repoLicense, path.join(extensionRoot, 'LICENSE'));
}

const packageIcon = path.resolve(extensionRoot, '..', '..', 'assets', 'packages', 'Shmuelie.MSBuild.MsixPackaging.png');
if (fs.existsSync(packageIcon)) {
  fs.copyFileSync(packageIcon, path.join(extensionRoot, 'icon.png'));
}

const packageChangelog = path.resolve(extensionRoot, '..', '..', 'src', 'Shmuelie.MSBuild.MsixPackaging', 'CHANGELOG.md');
if (fs.existsSync(packageChangelog)) {
  fs.copyFileSync(packageChangelog, path.join(extensionRoot, 'CHANGELOG.md'));
}

console.log('Synced canonical schemas, snippets, LICENSE, icon.png, and CHANGELOG.md from repository root.');
