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
    New-Item -ItemType Directory -Force -Path $stagingDir | Out-Null

    # Stamp version into extension.vsixmanifest
    $manifestPath = Join-Path $stagingDir 'extension.vsixmanifest'
    $manifestContent = Get-Content -LiteralPath (Join-Path $vsDir 'source.extension.vsixmanifest') -Raw
    $manifestContent = [regex]::Replace($manifestContent, '(<Identity\b[^>]*\bVersion=")[^"]+(")', "`${1}$Version`${2}")
    [IO.File]::WriteAllText($manifestPath, $manifestContent, [Text.UTF8Encoding]::new($false))

    # Build VsixUtil file manifest so VsixUtil.exe emits a valid VSIX v3 archive (manifest.json + catalog.json)
    $files = [System.Collections.Generic.List[hashtable]]::new()
    $files.Add(@{ Path = (Join-Path $vsDir 'MsixPackaging.pkgdef'); TargetPath = 'MsixPackaging.pkgdef' })
    $files.Add(@{ Path = (Join-Path $vsDir 'MsixPackaging.vsct'); TargetPath = 'MsixPackaging.vsct' })
    $files.Add(@{ Path = (Join-Path $vsDir 'Schemas' 'Catalog.xml'); TargetPath = 'Schemas\Catalog.xml' })
    $files.Add(@{ Path = $iconPath; TargetPath = 'icon.png' })
    $files.Add(@{ Path = $licensePath; TargetPath = 'LICENSE' })
    $files.Add(@{ Path = (Resolve-Path -LiteralPath $TemplatesNupkgPath).Path; TargetPath = 'Templates\Shmuelie.MSBuild.MsixPackaging.Templates.nupkg' })

    $vsAsm = Join-Path $vsDir 'src' 'bin' $Configuration 'netstandard2.0' 'Shmuelie.MSBuild.MsixPackaging.VisualStudio.dll'
    if (Test-Path -LiteralPath $vsAsm) {
        $files.Add(@{ Path = $vsAsm; TargetPath = 'Shmuelie.MSBuild.MsixPackaging.VisualStudio.dll' })
    }

    foreach ($schemaFile in @(
        'AppxFragment.xsd',
        'PackageBaseAppxManifest.xsd',
        'MsixPackaging.Project.xsd',
        'MsixPackaging.MSBuild.xsd',
        'msix-metadata.json'
    )) {
        $files.Add(@{ Path = (Join-Path $schemasDir $schemaFile); TargetPath = "Schemas\$schemaFile" })
    }

    $filesManifestPath = Join-Path $stagingDir 'files.json'
    [IO.File]::WriteAllText($filesManifestPath, (@{ files = $files } | ConvertTo-Json -Depth 4), [Text.UTF8Encoding]::new($false))

    # Locate VsixUtil.exe (prefer local Visual Studio install; otherwise download Microsoft.VSSDK.BuildTools 18.12.1606)
    $vsixUtil = $null
    $vsRoot = Join-Path ${env:ProgramFiles} 'Microsoft Visual Studio'
    if (Test-Path -LiteralPath $vsRoot) {
        $vsixUtil = Get-ChildItem -Path $vsRoot -Recurse -Filter 'VsixUtil.exe' -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending |
            Select-Object -First 1 -ExpandProperty FullName
    }
    if ([string]::IsNullOrWhiteSpace($vsixUtil)) {
        $vssdkVersion = '18.12.1606'
        $cacheDir = Join-Path ([IO.Path]::GetTempPath()) "shmuelie-vssdk-$vssdkVersion"
        $vsixUtil = Join-Path $cacheDir 'tools' 'vssdk' 'bin' 'VsixUtil.exe'
        if (-not (Test-Path -LiteralPath $vsixUtil)) {
            $nupkgPath = Join-Path $stagingDir "microsoft.vssdk.buildtools.$vssdkVersion.nupkg"
            Invoke-WebRequest `
                -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.vssdk.buildtools/$vssdkVersion/microsoft.vssdk.buildtools.$vssdkVersion.nupkg" `
                -OutFile $nupkgPath
            if (Test-Path -LiteralPath $cacheDir) { Remove-Item -LiteralPath $cacheDir -Recurse -Force }
            [IO.Compression.ZipFile]::ExtractToDirectory($nupkgPath, $cacheDir)
        }
    }
    if (-not (Test-Path -LiteralPath $vsixUtil)) {
        throw "VsixUtil.exe not found at '$vsixUtil'."
    }

    if (Test-Path -LiteralPath $OutputPath) {
        Remove-Item -LiteralPath $OutputPath -Force
    }

    & $vsixUtil package `
        -sourceManifest $manifestPath `
        -files $filesManifestPath `
        -outputPath $OutputPath `
        -compressionLevel Normal `
        -is64BitBuild
    if ($LASTEXITCODE -ne 0) {
        throw "VsixUtil.exe package failed with exit code $LASTEXITCODE."
    }

    Write-Host "Built Visual Studio VSIX: $OutputPath"
} finally {
    if (Test-Path -LiteralPath $stagingDir) {
        Remove-Item -LiteralPath $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
