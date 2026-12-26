import * as path from 'node:path';

export interface XmlFileAssociation {
  pattern: string;
  systemId: string;
}

export function buildBundledFileAssociations(extensionPath: string): XmlFileAssociation[] {
  const schemasDir = path.join(extensionPath, 'schemas');
  return [
    {
      pattern: '**/AppxFragment.xml',
      systemId: path.join(schemasDir, 'AppxFragment.xsd')
    },
    {
      pattern: '**/*.appxfragment.xml',
      systemId: path.join(schemasDir, 'AppxFragment.xsd')
    },
    {
      pattern: '**/Package.base.appxmanifest',
      systemId: path.join(schemasDir, 'PackageBaseAppxManifest.xsd')
    },
    {
      pattern: '**/*.base.appxmanifest',
      systemId: path.join(schemasDir, 'PackageBaseAppxManifest.xsd')
    },
    {
      pattern: '**/*.msbuildproj',
      systemId: path.join(schemasDir, 'MsixPackaging.Project.xsd')
    }
  ];
}

export function mergeFileAssociations(
  existing: readonly XmlFileAssociation[] | undefined,
  bundled: readonly XmlFileAssociation[]
): XmlFileAssociation[] {
  const result: XmlFileAssociation[] = existing ? [...existing] : [];
  const bundledPatterns = new Set(bundled.map((a) => a.pattern));

  for (const desired of bundled) {
    const idx = result.findIndex((entry) => entry.pattern === desired.pattern);
    if (idx >= 0) {
      // Only update entries that point at an older copy of our bundled schema.
      const currentId = result[idx].systemId.replace(/\\/g, '/');
      if (currentId.includes('shmuelie-msix-packaging') || currentId.endsWith(path.basename(desired.systemId))) {
        result[idx] = desired;
      }
    } else if (bundledPatterns.has(desired.pattern)) {
      result.push(desired);
    }
  }

  return result;
}

export function mergeCatalogs(existing: readonly string[] | undefined, extensionPath: string): string[] {
  const catalogPath = path.join(extensionPath, 'schemas', 'catalog.xml');
  const current = existing ? [...existing] : [];
  const filtered = current.filter(
    (entry) => !entry.replace(/\\/g, '/').includes('shmuelie-msix-packaging/schemas/catalog.xml')
  );
  if (!filtered.includes(catalogPath)) {
    filtered.push(catalogPath);
  }
  return filtered;
}
