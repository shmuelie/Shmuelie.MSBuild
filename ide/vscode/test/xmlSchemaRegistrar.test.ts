import { describe, it } from 'node:test';
import * as assert from 'node:assert/strict';
import * as path from 'node:path';
import {
  buildBundledFileAssociations,
  mergeCatalogs,
  mergeFileAssociations
} from '../src/xmlSchemaRegistrar';

describe('xmlSchemaRegistrar', () => {
  it('merges bundled file associations without overwriting unrelated user entries', () => {
    const extPath = path.join('/ext', 'shmuelie-msix-packaging-1.1.0');
    const bundled = buildBundledFileAssociations(extPath);
    const existing = [
      { pattern: '**/custom.xml', systemId: '/user/custom.xsd' },
      { pattern: '**/AppxFragment.xml', systemId: '/old/shmuelie-msix-packaging-1.0.0/schemas/AppxFragment.xsd' }
    ];

    const merged = mergeFileAssociations(existing, bundled);
    assert.ok(merged.some((e) => e.pattern === '**/custom.xml' && e.systemId === '/user/custom.xsd'));
    const appxEntry = merged.find((e) => e.pattern === '**/AppxFragment.xml');
    assert.ok(appxEntry);
    assert.equal(appxEntry.systemId, path.join(extPath, 'schemas', 'AppxFragment.xsd'));
    assert.equal(merged.length, bundled.length + 1);
  });

  it('registers catalog.xml while preserving existing user catalogs', () => {
    const extPath = path.join('/ext', 'shmuelie-msix-packaging-1.1.0');
    const catalogs = mergeCatalogs(['/user/catalog.xml'], extPath);
    assert.equal(catalogs.length, 2);
    assert.equal(catalogs[0], '/user/catalog.xml');
    assert.equal(catalogs[1], path.join(extPath, 'schemas', 'catalog.xml'));
  });
});
