import { describe, it } from 'node:test';
import * as assert from 'node:assert/strict';
import * as path from 'node:path';
import { loadMetadata } from '../src/metadata';
import {
  detectDocumentKind,
  getCompletions,
  getHover,
  validateDocument
} from '../src/xmlContext';

const extensionRoot = path.resolve(__dirname, '..', '..');
const metadata = loadMetadata(extensionRoot);

describe('detectDocumentKind', () => {
  it('identifies AppxFragment.xml, Package.base.appxmanifest, and .msbuildproj files', () => {
    assert.equal(detectDocumentKind('App/AppxFragment.xml', '<Application />'), 'appxfragment');
    assert.equal(detectDocumentKind('Pkg/Package.base.appxmanifest', '<Package />'), 'base-manifest');
    assert.equal(detectDocumentKind('Pkg/App.msbuildproj', '<Project />'), 'msbuildproj');
    assert.equal(detectDocumentKind('Pkg/App.msbuildproj.user', '<Project />'), 'msbuildproj');
    assert.equal(
      detectDocumentKind('Pkg/App.csproj', '<Project Sdk="Shmuelie.MSBuild.MsixPackaging/1.1.0" />'),
      'msbuildproj'
    );
    assert.equal(detectDocumentKind('Pkg/App.csproj', '<Project Sdk="Microsoft.NET.Sdk" />'), 'unknown');
  });
});

describe('getCompletions', () => {
  it('suggests Msix* properties inside PropertyGroup', () => {
    const xml = '<Project Sdk="Shmuelie.MSBuild.MsixPackaging">\n  <PropertyGroup>\n    <';
    const items = getCompletions('msbuildproj', xml, xml.length, metadata);
    assert.ok(items.some((i) => i.label === 'MsixFileName'));
    assert.ok(items.some((i) => i.label === 'MsixDeployMode'));
  });

  it('suggests enum values inside MsixDeployMode', () => {
    const xml = '<Project><PropertyGroup><MsixDeployMode>';
    const items = getCompletions('msbuildproj', xml, xml.length, metadata);
    assert.deepEqual(
      items.map((i) => i.label),
      ['layout', 'msix']
    );
  });

  it('suggests ProjectReference MSIX metadata attributes and PublishTarget enum values', () => {
    const tagXml = '<Project><ItemGroup><ProjectReference Include="A.csproj" ';
    const attrs = getCompletions('msbuildproj', tagXml, tagXml.length, metadata);
    assert.ok(attrs.some((i) => i.label === 'LayoutDir'));
    assert.ok(attrs.some((i) => i.label === 'PublishTarget'));
    assert.ok(attrs.some((i) => i.label === 'PublishAot'));

    const valXml = '<Project><ItemGroup><ProjectReference Include="A.csproj" PublishTarget="';
    const vals = getCompletions('msbuildproj', valXml, valXml.length, metadata);
    assert.deepEqual(
      vals.map((i) => i.label),
      ['Publish', 'Build', 'None']
    );
  });

  it('suggests AppxFragment elements and base manifest markers', () => {
    const fragXml = '<AppxFragment>\n  <';
    const fragItems = getCompletions('appxfragment', fragXml, fragXml.length, metadata);
    assert.ok(fragItems.some((i) => i.label === 'Application'));
    assert.ok(fragItems.some((i) => i.label === 'rescap:Capability'));

    const baseXml = '<Package><Applications>\n  <!-- ';
    const markers = getCompletions('base-manifest', baseXml, baseXml.length, metadata);
    assert.ok(markers.some((i) => i.label === '<!-- APPX_FRAGMENTS_INSERTED_HERE -->'));
  });
});

describe('getHover', () => {
  it('returns markdown docs for Msix* properties and ProjectReference metadata', () => {
    const xml = '<Project><PropertyGroup><MsixDeployMode>layout</MsixDeployMode></PropertyGroup></Project>';
    const hover = getHover('msbuildproj', xml, xml.indexOf('MsixDeployMode') + 3, metadata);
    assert.ok(hover);
    assert.match(hover.markdown, /UserFile/);
    assert.match(hover.markdown, /layout/);

    const itemXml = '<Project><ItemGroup><ProjectReference Include="A.csproj" LayoutDir="A" /></ItemGroup></Project>';
    const attrHover = getHover('msbuildproj', itemXml, itemXml.indexOf('LayoutDir') + 2, metadata);
    assert.ok(attrHover);
    assert.match(attrHover.markdown, /ProjectReference\/@LayoutDir/);
  });
});

describe('validateDocument', () => {
  it('reports invalid enum, boolean, and four-part version values in .msbuildproj', () => {
    const xml = [
      '<Project Sdk="Shmuelie.MSBuild.MsixPackaging">',
      '  <PropertyGroup>',
      '    <MsixDeployMode>invalid</MsixDeployMode>',
      '    <MsixSigningEnabled>yes</MsixSigningEnabled>',
      '    <MsixPackageVersion>1.0</MsixPackageVersion>',
      '    <MsixFileName>$(MSBuildProjectName)</MsixFileName>',
      '  </PropertyGroup>',
      '</Project>'
    ].join('\n');

    const issues = validateDocument('msbuildproj', xml, metadata);
    assert.equal(issues.length, 3);
    assert.deepEqual(
      issues.map((i) => i.code),
      ['MSIX002', 'MSIX001', 'MSIX003']
    );
  });

  it('reports missing primary marker in Package.base.appxmanifest', () => {
    const issues = validateDocument('base-manifest', '<Package><Applications /></Package>', metadata);
    assert.equal(issues.length, 1);
    assert.equal(issues[0].code, 'MSIX010');
  });

  it('reports missing required attributes and duplicate Ids in AppxFragment.xml', () => {
    const xml = [
      '<AppxFragment>',
      '  <Application Id="App1" Executable="App1.exe" EntryPoint="Windows.FullTrustApplication" />',
      '  <Application Id="App1" EntryPoint="Windows.FullTrustApplication" />',
      '</AppxFragment>'
    ].join('\n');

    const issues = validateDocument('appxfragment', xml, metadata);
    assert.ok(issues.some((i) => i.code === 'SHMX1009'));
    assert.ok(issues.some((i) => i.code === 'SHMX1004' && i.message.includes('Executable')));
  });
});
