#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$VsixPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression.FileSystem

if (-not (Test-Path -LiteralPath $VsixPath)) {
    throw "VSIX archive not found: $VsixPath"
}

$requiredEntries = @(
    '[Content_Types].xml',
    'extension.vsixmanifest',
    'manifest.json',
    'catalog.json',
    'MsixPackaging.pkgdef',
    'MsixPackaging.vsct',
    'Shmuelie.MSBuild.MsixPackaging.VisualStudio.dll',
    'icon.png',
    'LICENSE',
    'Schemas/Catalog.xml',
    'Schemas/AppxFragment.xsd',
    'Schemas/PackageBaseAppxManifest.xsd',
    'Schemas/MsixPackaging.Project.xsd',
    'Schemas/MsixPackaging.MSBuild.xsd',
    'Schemas/msix-metadata.json',
    'Templates/Shmuelie.MSBuild.MsixPackaging.Templates.nupkg'
)

$zip = [IO.Compression.ZipFile]::OpenRead($VsixPath)
try {
    foreach ($entryName in $requiredEntries) {
        $entry = $zip.GetEntry($entryName)
        if ($null -eq $entry -or $entry.Length -eq 0) {
            throw "Missing or empty required VSIX entry: '$entryName'"
        }
    }

    # Verify extension.vsixmanifest structure
    $manifestStream = $zip.GetEntry('extension.vsixmanifest').Open()
    try {
        $manifestDoc = [Xml.XmlDocument]::new()
        $manifestDoc.Load($manifestStream)
    } finally {
        $manifestStream.Dispose()
    }

    $nsMgr = [Xml.XmlNamespaceManager]::new($manifestDoc.NameTable)
    $nsMgr.AddNamespace('v', 'http://schemas.microsoft.com/developer/vsx-schema/2011')
    $targets = @($manifestDoc.SelectNodes('//v:InstallationTarget/v:ProductArchitecture', $nsMgr) | ForEach-Object InnerText)
    if ($targets -notcontains 'amd64' -or $targets -notcontains 'arm64') {
        throw "Expected amd64 and arm64 InstallationTarget entries in extension.vsixmanifest."
    }

    $templateAsset = $manifestDoc.SelectSingleNode("//v:Asset[@Type='Microsoft.VisualStudio.TemplateEngine']", $nsMgr)
    if ($null -eq $templateAsset) {
        throw 'Missing Microsoft.VisualStudio.TemplateEngine asset in extension.vsixmanifest.'
    }

    # Verify <Tags> uses semicolon delimiters and obeys Marketplace length limits (VsixPub0023)
    $tagsNode = $manifestDoc.SelectSingleNode('//v:Metadata/v:Tags', $nsMgr)
    if ($null -ne $tagsNode -and -not [string]::IsNullOrWhiteSpace($tagsNode.InnerText)) {
        if ($tagsNode.InnerText.Length -gt 100) {
            throw "VSIX <Tags> exceeds 100 characters: '$($tagsNode.InnerText)'."
        }
        foreach ($tag in ($tagsNode.InnerText -split ';')) {
            if ($tag.Trim().Length -gt 50) {
                throw "VSIX tag '$tag' exceeds the 50-character Marketplace limit (VsixPub0023)."
            }
        }
    }

    # Verify pkgdef references Catalog.xml
    $pkgdefReader = [IO.StreamReader]::new($zip.GetEntry('MsixPackaging.pkgdef').Open())
    try {
        $pkgdef = $pkgdefReader.ReadToEnd()
    } finally {
        $pkgdefReader.Dispose()
    }
    if ($pkgdef -notmatch 'Schemas\\Catalog\.xml') {
        throw 'MsixPackaging.pkgdef does not reference Schemas\Catalog.xml.'
    }

    # Verify every bundled XSD compiles cleanly with XmlSchemaSet
    foreach ($xsdName in @(
        'Schemas/AppxFragment.xsd',
        'Schemas/PackageBaseAppxManifest.xsd',
        'Schemas/MsixPackaging.Project.xsd',
        'Schemas/MsixPackaging.MSBuild.xsd'
    )) {
        $schemaSet = [Xml.Schema.XmlSchemaSet]::new()
        $schemaSet.XmlResolver = $null
        $stream = $zip.GetEntry($xsdName).Open()
        $reader = [Xml.XmlReader]::Create($stream, [Xml.XmlReaderSettings]@{ DtdProcessing = [Xml.DtdProcessing]::Prohibit })
        try {
            $schema = [Xml.Schema.XmlSchema]::Read($reader, $null)
            $schemaSet.Add($schema) | Out-Null
            $schemaSet.Compile()
            if (-not $schemaSet.IsCompiled) {
                throw "Schema '$xsdName' failed to compile."
            }
        } finally {
            $reader.Dispose()
            $stream.Dispose()
        }
    }

    Write-Host "Visual Studio VSIX verification passed: $VsixPath"

    $publishManifestPath = Join-Path $PSScriptRoot 'publishManifest.json'
    if (-not (Test-Path -LiteralPath $publishManifestPath)) {
        throw "Missing publishManifest.json at '$publishManifestPath'."
    }
    $publishManifest = Get-Content -LiteralPath $publishManifestPath -Raw | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace($publishManifest.publisher) -or
        [string]::IsNullOrWhiteSpace($publishManifest.overview) -or
        @($publishManifest.categories).Count -lt 1 -or
        @($publishManifest.categories).Count -gt 3) {
        throw "Invalid publishManifest.json metadata in '$publishManifestPath'."
    }
    $internalName = $publishManifest.identity.internalName
    if ([string]::IsNullOrWhiteSpace($internalName) -or $internalName -cnotmatch '^[A-Za-z0-9][A-Za-z0-9-]{0,61}$') {
        throw "Invalid identity.internalName '$internalName' in '$publishManifestPath' (VsixPub0033)."
    }
    $overviewPath = Join-Path $PSScriptRoot $publishManifest.overview
    if (-not (Test-Path -LiteralPath $overviewPath)) {
        throw "publishManifest.json references missing overview file '$overviewPath'."
    }
} finally {
    $zip.Dispose()
}
