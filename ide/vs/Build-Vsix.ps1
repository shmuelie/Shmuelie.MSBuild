#Requires -Version 7.4
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [string]$Version,
    [string]$TemplatesNupkgPath,
    [string]$OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$vsDir = $PSScriptRoot
$repoRoot = [IO.Path]::GetFullPath((Join-Path $vsDir '..' '..'))
$schemasDir = Join-Path $repoRoot 'src' 'Shmuelie.MSBuild.MsixPackaging' 'schemas'
$iconPath = Join-Path $repoRoot 'assets' 'packages' 'Shmuelie.MSBuild.MsixPackaging.png'
$licensePath = Join-Path $repoRoot 'LICENSE'

if ([string]::IsNullOrWhiteSpace($Version)) {
    $dirBuildProps = [xml](Get-Content -LiteralPath (Join-Path $repoRoot 'Directory.Build.props') -Raw)
    $Version = $dirBuildProps.Project.PropertyGroup.Version.Trim()
}

if ([string]::IsNullOrWhiteSpace($TemplatesNupkgPath)) {
    $TemplatesNupkgPath = Join-Path $repoRoot 'artifacts' 'packages' "Shmuelie.MSBuild.MsixPackaging.Templates.$Version.nupkg"
}

if (-not (Test-Path -LiteralPath $TemplatesNupkgPath)) {
    throw "Template pack not found at '$TemplatesNupkgPath'. Pack Shmuelie.MSBuild.MsixPackaging.Templates first or pass -TemplatesNupkgPath."
}

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $outDir = Join-Path $vsDir 'artifacts'
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
    $OutputPath = Join-Path $outDir "Shmuelie.MSBuild.MsixPackaging.$Version.vsix"
} else {
    $outDir = Split-Path -Parent $OutputPath
    if (-not [string]::IsNullOrWhiteSpace($outDir)) {
        New-Item -ItemType Directory -Force -Path $outDir | Out-Null
    }
}

$stagingDir = Join-Path ([IO.Path]::GetTempPath()) ('shmuelie-vsix-' + [guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Force -Path (Join-Path $stagingDir 'Schemas'), (Join-Path $stagingDir 'Templates') | Out-Null

    # Stamp version into extension.vsixmanifest
    $manifestContent = Get-Content -LiteralPath (Join-Path $vsDir 'source.extension.vsixmanifest') -Raw
    $manifestContent = [regex]::Replace($manifestContent, '(<Identity\b[^>]*\bVersion=")[^"]+(")', "`${1}$Version`${2}")
    [IO.File]::WriteAllText((Join-Path $stagingDir 'extension.vsixmanifest'), $manifestContent, [Text.UTF8Encoding]::new($false))

    # OPC [Content_Types].xml
    $contentTypes = @'
<?xml version="1.0" encoding="utf-8"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="vsixmanifest" ContentType="text/xml" />
  <Default Extension="xml" ContentType="text/xml" />
  <Default Extension="xsd" ContentType="text/xml" />
  <Default Extension="json" ContentType="application/json" />
  <Default Extension="pkgdef" ContentType="text/plain" />
  <Default Extension="vsct" ContentType="text/xml" />
  <Default Extension="dll" ContentType="application/octet-stream" />
  <Default Extension="png" ContentType="image/png" />
  <Default Extension="nupkg" ContentType="application/octet-stream" />
  <Override PartName="/LICENSE" ContentType="text/plain" />
</Types>
'@
    [IO.File]::WriteAllText((Join-Path $stagingDir '[Content_Types].xml'), $contentTypes, [Text.UTF8Encoding]::new($false))

    Copy-Item -LiteralPath (Join-Path $vsDir 'MsixPackaging.pkgdef') -Destination (Join-Path $stagingDir 'MsixPackaging.pkgdef')
    Copy-Item -LiteralPath (Join-Path $vsDir 'MsixPackaging.vsct') -Destination (Join-Path $stagingDir 'MsixPackaging.vsct')
    Copy-Item -LiteralPath (Join-Path $vsDir 'Schemas' 'Catalog.xml') -Destination (Join-Path $stagingDir 'Schemas' 'Catalog.xml')
    Copy-Item -LiteralPath $iconPath -Destination (Join-Path $stagingDir 'icon.png')
    Copy-Item -LiteralPath $licensePath -Destination (Join-Path $stagingDir 'LICENSE')
    Copy-Item -LiteralPath $TemplatesNupkgPath -Destination (Join-Path $stagingDir 'Templates' 'Shmuelie.MSBuild.MsixPackaging.Templates.nupkg')

    $vsAsm = Join-Path $vsDir 'src' 'bin' $Configuration 'netstandard2.0' 'Shmuelie.MSBuild.MsixPackaging.VisualStudio.dll'
    if (Test-Path -LiteralPath $vsAsm) {
        Copy-Item -LiteralPath $vsAsm -Destination (Join-Path $stagingDir 'Shmuelie.MSBuild.MsixPackaging.VisualStudio.dll')
    }

    foreach ($schemaFile in @(
        'AppxFragment.xsd',
        'PackageBaseAppxManifest.xsd',
        'MsixPackaging.Project.xsd',
        'MsixPackaging.MSBuild.xsd',
        'msix-metadata.json'
    )) {
        Copy-Item -LiteralPath (Join-Path $schemasDir $schemaFile) -Destination (Join-Path $stagingDir 'Schemas' $schemaFile)
    }

    if (Test-Path -LiteralPath $OutputPath) {
        Remove-Item -LiteralPath $OutputPath -Force
    }

    # Build OPC ZIP using forward-slash entry names
    $zip = [IO.Compression.ZipFile]::Open($OutputPath, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in Get-ChildItem -LiteralPath $stagingDir -Recurse -File | Sort-Object FullName) {
            $rel = [IO.Path]::GetRelativePath($stagingDir, $file.FullName).Replace('\', '/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $rel, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally {
        $zip.Dispose()
    }

    Write-Host "Built Visual Studio VSIX: $OutputPath"
} finally {
    if (Test-Path -LiteralPath $stagingDir) {
        Remove-Item -LiteralPath $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
