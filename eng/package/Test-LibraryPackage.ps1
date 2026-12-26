#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ArtifactDirectory,
    [Parameter(Mandatory)][string]$PolicyPath,
    [Parameter(Mandatory)][string]$Commit,
    [Parameter(Mandatory)][string]$PackageId,
    [Parameter(Mandatory)][string]$ExpectedVersion
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression.FileSystem

$policies = @(Get-Content -LiteralPath $PolicyPath -Raw | ConvertFrom-Json)
$matchingPolicies = @($policies | Where-Object packageId -CEQ $PackageId)
if ($matchingPolicies.Count -ne 1) {
    throw "Expected exactly one policy for package '$PackageId'."
}
$policy = $matchingPolicies[0]

if ($policy.packageId -notmatch '^[A-Za-z0-9_][A-Za-z0-9_.-]*$' -or
    $policy.repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$' -or
    $Commit -cnotmatch '^[0-9a-f]{40}$' -or
    $ExpectedVersion -notmatch '^[0-9A-Za-z.+-]+$') {
    throw 'Invalid package policy, version, or source commit.'
}

$packages = @(Get-ChildItem -LiteralPath $ArtifactDirectory -File | Where-Object Name -CEQ "$PackageId.$ExpectedVersion.nupkg")
if ($packages.Count -ne 1) {
    throw "Expected exactly one package archive for '$PackageId.$ExpectedVersion.nupkg'."
}

function Read-ZipXml {
    param($Entry)
    if ($null -eq $Entry) { throw 'Required XML entry is missing.' }
    $settings = [Xml.XmlReaderSettings]::new()
    $settings.DtdProcessing = [Xml.DtdProcessing]::Prohibit
    $stream = $Entry.Open()
    $reader = [Xml.XmlReader]::Create($stream, $settings)
    try {
        $xml = [Xml.XmlDocument]::new()
        $xml.XmlResolver = $null
        $xml.Load($reader)
        return ,$xml
    } finally {
        $reader.Dispose()
        $stream.Dispose()
    }
}

function Get-RequiredMetadata {
    param($Metadata, [string]$Name)
    $nodes = @($Metadata.SelectNodes("*[local-name()='$Name']"))
    if ($nodes.Count -ne 1 -or [string]::IsNullOrWhiteSpace($nodes[0].InnerText)) {
        throw "Missing or ambiguous package metadata: $Name"
    }
    return $nodes[0].InnerText
}

function Read-ZipBytes {
    param($Entry)
    if ($null -eq $Entry -or $Entry.Length -eq 0) { throw 'Required package asset is missing or empty.' }
    $memory = [IO.MemoryStream]::new()
    $stream = $Entry.Open()
    try {
        $stream.CopyTo($memory)
        $memory.Position = 0
        return ,$memory
    } catch {
        $memory.Dispose()
        throw
    } finally {
        $stream.Dispose()
    }
}

function Assert-CommonMetadata {
    param($Zip, $Policy, [string]$ExpectedVersion, [string]$Commit)

    if (@($Zip.Entries | Group-Object FullName -CaseSensitive | Where-Object Count -gt 1).Count) {
        throw 'Duplicate package entries are not allowed.'
    }

    $nuspecs = @($Zip.Entries | Where-Object FullName -like '*.nuspec')
    if ($nuspecs.Count -ne 1) { throw 'Expected one package nuspec.' }

    $xml = Read-ZipXml $nuspecs[0]
    $metadata = $xml.SelectSingleNode('/*[local-name()="package"]/*[local-name()="metadata"]')
    if ($null -eq $metadata) { throw 'Package metadata is missing.' }

    $id = Get-RequiredMetadata $metadata 'id'
    $version = Get-RequiredMetadata $metadata 'version'
    $authors = Get-RequiredMetadata $metadata 'authors'
    $null = Get-RequiredMetadata $metadata 'description'

    if ($id -cne $Policy.packageId) { throw "Package ID '$id' does not match policy '$($Policy.packageId)'." }
    if ($version -cne $ExpectedVersion) { throw "Package version '$version' does not match expected '$ExpectedVersion'." }
    if ($authors -cne $Policy.authors) { throw "Package author '$authors' does not match policy '$($Policy.authors)'." }

    $readme = Get-RequiredMetadata $metadata 'readme'
    if ($null -eq $Zip.GetEntry($readme) -or $Zip.GetEntry($readme).Length -eq 0) {
        throw 'Declared package README is missing or empty.'
    }

    $icon = Get-RequiredMetadata $metadata 'icon'
    if ($icon -cne $Policy.icon) {
        throw "Package icon '$icon' does not match policy '$($Policy.icon)'."
    }
    $iconEntry = $Zip.GetEntry($icon)
    if ($null -eq $iconEntry -or $iconEntry.Length -eq 0) {
        throw "Declared package icon '$icon' is missing or empty."
    }
    if ($iconEntry.Length -gt 1048576) {
        throw "Declared package icon '$icon' exceeds NuGet's 1 MB limit ($($iconEntry.Length) bytes)."
    }
    $iconStream = Read-ZipBytes $iconEntry
    try {
        $iconBytes = $iconStream.ToArray()
        if ($iconBytes.Length -lt 24 -or
            $iconBytes[0] -ne 0x89 -or $iconBytes[1] -ne 0x50 -or $iconBytes[2] -ne 0x4E -or $iconBytes[3] -ne 0x47 -or
            $iconBytes[4] -ne 0x0D -or $iconBytes[5] -ne 0x0A -or $iconBytes[6] -ne 0x1A -or $iconBytes[7] -ne 0x0A) {
            throw "Declared package icon '$icon' is not a valid PNG image."
        }
        $iconWidth = [BitConverter]::ToInt32([byte[]]@($iconBytes[19], $iconBytes[18], $iconBytes[17], $iconBytes[16]), 0)
        $iconHeight = [BitConverter]::ToInt32([byte[]]@($iconBytes[23], $iconBytes[22], $iconBytes[21], $iconBytes[20]), 0)
        if ($iconWidth -ne 128 -or $iconHeight -ne 128) {
            throw "Declared package icon '$icon' must be 128x128 PNG, found ${iconWidth}x${iconHeight}."
        }
    } finally {
        $iconStream.Dispose()
    }

    $releaseNotes = Get-RequiredMetadata $metadata 'releaseNotes'
    $expectedReleaseNotes = "https://github.com/$($Policy.repository)/releases/tag/v$ExpectedVersion"
    if ($releaseNotes -cne $expectedReleaseNotes) {
        throw "Package releaseNotes '$releaseNotes' does not match expected '$expectedReleaseNotes'."
    }

    $license = Get-RequiredMetadata $metadata 'license'
    $licenseNode = $metadata.SelectSingleNode('*[local-name()="license"]')
    if ($licenseNode.GetAttribute('type') -cne $Policy.license.type -or $license -cne $Policy.license.value) {
        throw 'Package license does not match policy.'
    }

    if ($null -eq $Zip.GetEntry('LICENSE') -or $Zip.GetEntry('LICENSE').Length -eq 0) {
        throw 'The repository LICENSE file must be included in the package.'
    }

    $repository = $metadata.SelectSingleNode('*[local-name()="repository"]')
    if ($null -eq $repository -or
        $repository.GetAttribute('type') -cne 'git' -or
        $repository.GetAttribute('commit') -cne $Commit -or
        $repository.GetAttribute('url').TrimEnd('/') -cnotin @("https://github.com/$($Policy.repository)", "https://github.com/$($Policy.repository).git")) {
        throw "Repository metadata does not match reviewed source commit '$Commit'."
    }

    return $metadata
}

if ($policy.kind -notin @('msbuildTask', 'msbuildSdk', 'template')) {
    throw "Unsupported package kind '$($policy.kind)'."
}

$symbols = @(Get-ChildItem -LiteralPath $ArtifactDirectory -File | Where-Object Name -CEQ "$PackageId.$ExpectedVersion.snupkg")
if ($symbols.Count -ne 0) {
    throw "Package '$PackageId' must not emit a .snupkg archive."
}

$package = [IO.Compression.ZipFile]::OpenRead($packages[0].FullName)
try {
    $metadata = Assert-CommonMetadata $package $policy $ExpectedVersion $Commit

    if ($policy.kind -ceq 'template') {
        $templateTypes = @($metadata.SelectNodes("*[local-name()='packageTypes']/*[local-name()='packageType'][@name='Template']"))
        if ($templateTypes.Count -ne 1) {
            throw "Expected <packageType name='Template' /> for '$PackageId'."
        }

        if ($null -ne $policy.PSObject.Properties['requiredTemplateAssets']) {
            foreach ($asset in @($policy.requiredTemplateAssets)) {
                $entry = $package.GetEntry($asset)
                if ($null -eq $entry -or $entry.Length -eq 0) {
                    throw "Expected template asset '$asset' in '$PackageId'."
                }
            }
        }

        Write-Host "Template package inspection passed: $PackageId $ExpectedVersion (template)."
        return
    }

    $devDep = Get-RequiredMetadata $metadata 'developmentDependency'
    if ($devDep -cne 'true') {
        throw "Expected developmentDependency=true for '$PackageId'."
    }

    $requiredEntries = [System.Collections.Generic.List[string]]@(
        "build/$PackageId.props",
        "build/$PackageId.targets",
        "buildTransitive/$PackageId.props",
        "buildTransitive/$PackageId.targets",
        "tasks/$($policy.tfm)/$PackageId.dll"
    )

    if ($null -ne $policy.PSObject.Properties['requiredTaskAssets']) {
        foreach ($asset in @($policy.requiredTaskAssets)) {
            $requiredEntries.Add("tasks/$($policy.tfm)/$asset")
        }
    }

    if ($policy.kind -ceq 'msbuildSdk' -and $null -ne $policy.PSObject.Properties['requiredSdkAssets']) {
        foreach ($asset in @($policy.requiredSdkAssets)) {
            $requiredEntries.Add($asset)
        }
    }

    foreach ($requiredEntry in $requiredEntries) {
        $entry = $package.GetEntry($requiredEntry)
        if ($null -eq $entry -or $entry.Length -eq 0) {
            throw "Expected MSBuild asset '$requiredEntry' in '$PackageId'."
        }
    }

    $unexpectedMsBuildDlls = @($package.Entries | Where-Object {
        $_.FullName -match '^tasks/.*Microsoft\.Build\.(Framework|Utilities\.Core)\.dll$'
    })
    if ($unexpectedMsBuildDlls.Count -gt 0) {
        throw "MSBuild host assemblies must not be bundled in '$PackageId': $($unexpectedMsBuildDlls.FullName -join ', ')"
    }

    Write-Host "MSBuild package inspection passed: $PackageId $ExpectedVersion ($($policy.kind))."
} finally {
    $package.Dispose()
}
