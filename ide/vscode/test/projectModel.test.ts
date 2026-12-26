import { describe, it } from 'node:test';
import * as assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as os from 'node:os';
import * as path from 'node:path';
import { loadMetadata } from '../src/metadata';
import {
  buildMsBuildArgs,
  isMsixPackagingProjectXml,
  loadProjectState,
  saveProjectState
} from '../src/projectModel';

const extensionRoot = path.resolve(__dirname, '..', '..');
const metadata = loadMetadata(extensionRoot);

describe('projectModel', () => {
  it('detects Shmuelie.MSBuild.MsixPackaging projects', () => {
    assert.equal(isMsixPackagingProjectXml('<Project Sdk="Shmuelie.MSBuild.MsixPackaging/1.1.0" />'), true);
    assert.equal(isMsixPackagingProjectXml('<Project Sdk="Microsoft.NET.Sdk" />'), false);
  });

  it('persists ProjectFile settings in .msbuildproj and UserFile settings in .msbuildproj.user', () => {
    const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'msix-vscode-'));
    try {
      const projPath = path.join(tmpDir, 'Demo.msbuildproj');
      fs.writeFileSync(
        projPath,
        [
          '<Project Sdk="Shmuelie.MSBuild.MsixPackaging/1.1.0">',
          '  <PropertyGroup>',
          '    <TargetFramework>net10.0</TargetFramework>',
          '    <MsixFileName>OriginalName</MsixFileName>',
          '  </PropertyGroup>',
          '  <ItemGroup>',
          '    <ProjectReference Include="..\\AppA\\AppA.csproj" LayoutDir="AppA" />',
          '  </ItemGroup>',
          '</Project>',
          ''
        ].join('\n'),
        'utf8'
      );

      const initial = loadProjectState(projPath, metadata);
      assert.equal(initial.properties.MsixFileName, 'OriginalName');
      assert.equal(initial.projectReferences.length, 1);
      assert.equal(initial.projectReferences[0].layoutDir, 'AppA');

      initial.properties.MsixFileName = 'UpdatedName';
      initial.properties.MsixSigningEnabled = 'true';
      initial.properties.MsixDeployMode = 'msix';
      initial.properties.MsixDeployOnBuild = 'true';
      initial.projectReferences.push({
        include: '..\\AppB\\AppB.csproj',
        layoutDir: 'AppB',
        publishTarget: 'Build'
      });
      initial.msixContents.push({
        include: 'assets\\defaults.json',
        packagePath: 'Config\\defaults.json'
      });

      saveProjectState(initial, metadata);

      const projXml = fs.readFileSync(projPath, 'utf8');
      const userXml = fs.readFileSync(`${projPath}.user`, 'utf8');

      assert.match(projXml, /<MsixFileName>UpdatedName<\/MsixFileName>/);
      assert.match(projXml, /<MsixSigningEnabled>true<\/MsixSigningEnabled>/);
      assert.doesNotMatch(projXml, /<MsixDeployMode>/);
      assert.match(userXml, /<MsixDeployMode>msix<\/MsixDeployMode>/);
      assert.match(userXml, /<MsixDeployOnBuild>true<\/MsixDeployOnBuild>/);
      assert.match(projXml, /LayoutDir="AppB" PublishTarget="Build"/);
      assert.match(projXml, /<MsixContent Include="assets\\defaults\.json" PackagePath="Config\\defaults\.json" \/>/);

      const reloaded = loadProjectState(projPath, metadata);
      assert.equal(reloaded.properties.MsixFileName, 'UpdatedName');
      assert.equal(reloaded.properties.MsixDeployMode, 'msix');
      assert.equal(reloaded.projectReferences.length, 2);
      assert.equal(reloaded.msixContents.length, 1);
    } finally {
      fs.rmSync(tmpDir, { recursive: true, force: true });
    }
  });

  it('builds MSBuild CLI arguments for standard and custom targets', () => {
    assert.deepEqual(buildMsBuildArgs('Demo.msbuildproj', 'Build', 'Release'), [
      'msbuild',
      'Demo.msbuildproj',
      '-p:Configuration=Release'
    ]);
    assert.deepEqual(
      buildMsBuildArgs('Demo.msbuildproj', 'BundleMsix', 'Release', { MsixBundleEnabled: 'true' }),
      ['msbuild', 'Demo.msbuildproj', '-p:Configuration=Release', '-t:BundleMsix', '-p:MsixBundleEnabled=true']
    );
  });
});
