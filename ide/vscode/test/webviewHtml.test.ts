import { describe, it } from 'node:test';
import * as assert from 'node:assert/strict';
import * as path from 'node:path';
import { loadMetadata } from '../src/metadata';
import { buildPropertyEditorHtml } from '../src/webviewHtml';

const extensionRoot = path.resolve(__dirname, '..', '..');
const metadata = loadMetadata(extensionRoot);

describe('webviewHtml', () => {
  it('renders all 7 property categories, References & Content tab, and accessible labels', () => {
    const html = buildPropertyEditorHtml(
      {
        projectPath: '/repo/Demo.msbuildproj',
        userFilePath: '/repo/Demo.msbuildproj.user',
        properties: { MsixFileName: 'Demo', MsixDeployMode: 'layout' },
        projectReferences: [{ include: '..\\App\\App.csproj', layoutDir: 'App' }],
        msixContents: [{ include: 'docs\\LICENSE.txt', packagePath: 'LICENSE.txt' }]
      },
      metadata,
      'testnonce'
    );

    for (const cat of metadata.categories) {
      assert.match(html, new RegExp(`id="tab-${cat.name}"`));
      assert.match(html, new RegExp(`id="panel-${cat.name}"`));
    }
    assert.match(html, /role="tablist"/);
    assert.match(html, /role="status" aria-live="polite"/);
    assert.match(html, /for="prop-MsixFileName"/);
    assert.match(html, /value="Demo"/);
    assert.match(html, /LICENSE\.txt/);
  });

  it('matches SHMX and MSBuild diagnostics with the contributed problemMatcher regex', () => {
    const pkg = require('../../package.json') as {
      contributes: { problemMatchers: Array<{ name: string; pattern: { regexp: string } }> };
    };
    const matcher = pkg.contributes.problemMatchers.find((m) => m.name === 'msix-msbuild');
    assert.ok(matcher);
    const regex = new RegExp(matcher.pattern.regexp);

    const sampleLine =
      '  C:\\repo\\App\\AppxFragment.xml(3,5): error SHMX1009: Duplicate Application Id: \'App1\' [C:\\repo\\Pkg.msbuildproj]';
    const match = regex.exec(sampleLine);
    assert.ok(match);
    assert.equal(match[1], 'C:\\repo\\App\\AppxFragment.xml');
    assert.equal(match[2], '3');
    assert.equal(match[3], '5');
    assert.equal(match[4], 'error');
    assert.equal(match[5], 'SHMX1009');
  });
});
