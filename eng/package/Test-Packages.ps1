#Requires -Version 7.4
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [string]$Commit,
    [string]$Version,
    [string]$PublicNuGetSource = 'https://api.nuget.org/v3/index.json'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..' '..'))
$runId = [guid]::NewGuid().ToString('N')
$tasksCache = Join-Path $root 'artifacts' 'consumer-tasks-cache' $runId
$msixCache = Join-Path $root 'artifacts' 'consumer-msix-cache' $runId
$msixWorkDir = Join-Path $root 'artifacts' 'consumer-msix-work' $runId
$templateHiveDir = Join-Path $root 'artifacts' 'consumer-templates-hive' $runId
$templateWorkDir = Join-Path $root 'artifacts' 'consumer-templates-work' $runId

Push-Location $root
try {
    if ([string]::IsNullOrEmpty($Commit)) {
        $Commit = (& git rev-parse HEAD).Trim()
        if ($LASTEXITCODE -ne 0) { throw 'Cannot determine the source commit.' }
    }

    if ([string]::IsNullOrEmpty($Version)) {
        $proj = Join-Path $root 'src' 'Shmuelie.MSBuild.Compression' 'Shmuelie.MSBuild.Compression.csproj'
        $Version = (& dotnet msbuild $proj `
            -nologo "-p:Configuration=$Configuration" -getProperty:PackageVersion).Trim()
        if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($Version)) {
            throw 'Cannot determine the project-owned package version.'
        }
    }

    $policyPath = Join-Path $root 'package-policy.json'
    $policies = @(Get-Content -LiteralPath $policyPath -Raw | ConvertFrom-Json)
    $artifacts = Join-Path $root 'artifacts' 'packages'

    $expectedFiles = @($policies | ForEach-Object { "$($_.packageId).$Version.nupkg" })
    $actualFiles = @(Get-ChildItem -LiteralPath $artifacts -File |
        Where-Object { $_.Extension -in '.nupkg', '.snupkg' } |
        Select-Object -ExpandProperty Name)

    if ((($actualFiles | Sort-Object -CaseSensitive) -join "`n") -cne
        (($expectedFiles | Sort-Object -CaseSensitive) -join "`n")) {
        throw "Expected exact package set for version '$Version'. Remove stale archives and repack.`nExpected:`n$($expectedFiles | Sort-Object | Out-String)`nActual:`n$($actualFiles | Sort-Object | Out-String)"
    }

    foreach ($policy in $policies) {
        & (Join-Path $PSScriptRoot 'Test-LibraryPackage.ps1') `
            -ArtifactDirectory $artifacts `
            -PolicyPath $policyPath `
            -Commit $Commit `
            -PackageId $policy.packageId `
            -ExpectedVersion $Version
    }

    # 1. Isolated local-feed consumer smoke test for Shmuelie.MSBuild.Compression and Shmuelie.MSBuild.Publish
    $tasksConsumerDir = Join-Path $root 'eng' 'consumer-tasks'
    $tasksConsumer = Join-Path $tasksConsumerDir 'Shmuelie.MSBuild.TasksSmoke.csproj'
    $tasksNuGetConfig = Join-Path $tasksConsumerDir 'NuGet.Config'
    $tasksAssetsPath = Join-Path $tasksConsumerDir 'obj' 'project.assets.json'

    foreach ($dir in @((Join-Path $tasksConsumerDir 'bin'), (Join-Path $tasksConsumerDir 'obj'))) {
        if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
    }

    & dotnet restore $tasksConsumer --configfile $tasksNuGetConfig --packages $tasksCache "-p:ShmuelieMSBuildVersion=$Version"
    if ($LASTEXITCODE -ne 0) { throw 'Local-package tasks consumer restore failed.' }

    $assets = Get-Content -LiteralPath $tasksAssetsPath -Raw | ConvertFrom-Json
    foreach ($pkgId in @('Shmuelie.MSBuild.Compression', 'Shmuelie.MSBuild.Publish')) {
        $libKey = "$pkgId/$Version"
        $libProp = $assets.libraries.PSObject.Properties[$libKey]
        if ($null -eq $libProp -or $libProp.Value.type -cne 'package') {
            throw "Tasks consumer did not resolve local package '$libKey'."
        }

        $nupkgPath = Join-Path $artifacts "$pkgId.$Version.nupkg"
        $expectedHash = [Convert]::ToBase64String([Security.Cryptography.SHA512]::HashData([IO.File]::ReadAllBytes($nupkgPath)))
        if ($libProp.Value.sha512 -cne $expectedHash) {
            throw "Tasks consumer resolved '$libKey' with mismatched SHA-512 hash (stale cache entry)."
        }
    }

    $samplePkgToPush = Join-Path $artifacts "Shmuelie.MSBuild.Compression.$Version.nupkg"
    & dotnet build $tasksConsumer --configuration $Configuration --no-restore `
        "-p:ShmuelieMSBuildVersion=$Version" `
        "-p:SmokePackageToPush=$samplePkgToPush"
    if ($LASTEXITCODE -ne 0) { throw 'Local-package tasks consumer build failed.' }

    $smokeOut = Join-Path $tasksConsumerDir 'obj' 'smoke-out'
    foreach ($expectedOutput in @(
        (Join-Path $smokeOut 'dir.zip'),
        (Join-Path $smokeOut 'dir.tar.gz'),
        (Join-Path $smokeOut 'hello.txt.gz'),
        (Join-Path $smokeOut 'extracted' 'hello.txt'),
        (Join-Path $smokeOut 'local-feed' "Shmuelie.MSBuild.Compression.$Version.nupkg")
    )) {
        if (-not (Test-Path -LiteralPath $expectedOutput)) {
            throw "Tasks consumer smoke test did not produce expected artifact '$expectedOutput'."
        }
    }
    $extractedText = (Get-Content -LiteralPath (Join-Path $smokeOut 'extracted' 'hello.txt') -Raw).Trim()
    if ($extractedText -cne 'hello from compression smoke') {
        throw "Unexpected extracted smoke text: '$extractedText'."
    }
    Write-Host 'Tasks consumer smoke test passed (Compression + Publish).'

    # 2. Isolated local-feed SDK consumer smoke test for Shmuelie.MSBuild.MsixPackaging
    $msixTemplateDir = Join-Path $root 'eng' 'consumer-msix'
    Copy-Item -LiteralPath $msixTemplateDir -Destination $msixWorkDir -Recurse -Force

    $msixGlobalJson = @{
        sdk = @{
            version = '10.0.402'
            rollForward = 'latestPatch'
            allowPrerelease = $false
        }
        'msbuild-sdks' = @{
            'Shmuelie.MSBuild.MsixPackaging' = $Version
        }
    } | ConvertTo-Json -Depth 4
    Set-Content -LiteralPath (Join-Path $msixWorkDir 'global.json') -Value $msixGlobalJson -Encoding utf8

    $msixNuGetConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$artifacts" />
    <add key="public" value="$PublicNuGetSource" />
  </packageSources>
  <disabledPackageSources>
    <clear />
  </disabledPackageSources>
  <packageSourceMapping>
    <packageSource key="local">
      <package pattern="Shmuelie.MSBuild.*" />
    </packageSource>
    <packageSource key="public">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
"@
    Set-Content -LiteralPath (Join-Path $msixWorkDir 'NuGet.Config') -Value $msixNuGetConfig -Encoding utf8

    $msixProj = Join-Path $msixWorkDir 'MsixSmoke.msbuildproj'
    $msixLayout = Join-Path $msixWorkDir 'obj' $Configuration 'net10.0' 'MsixLayout'
    $msixIntermediate = Join-Path $msixWorkDir 'obj' $Configuration 'net10.0'
    $msixBin = Join-Path $msixWorkDir 'bin' $Configuration 'net10.0'
    $mergedManifest = Join-Path $msixLayout 'AppxManifest.xml'
    $validateStamp = Join-Path $msixIntermediate 'MsixSmoke.validate.stamp'
    $appInstallerOut = Join-Path $msixBin 'MsixSmoke.appinstaller'

    $prevNuGetPackages = $env:NUGET_PACKAGES
    $env:NUGET_PACKAGES = $msixCache
    try {
        Push-Location $msixWorkDir
        try {
            & dotnet msbuild $msixProj -restore -nologo `
                "-p:Configuration=$Configuration" `
                '-t:PublishToLayout;MergeAppxManifest;CopyMsixAssets;ExpandAppxResources;ValidateAppxManifest;GenerateMsixAppInstaller'
            if ($LASTEXITCODE -ne 0) { throw 'MSIX SDK consumer smoke build failed.' }

            if (-not (Test-Path -LiteralPath $mergedManifest) -or
                -not (Test-Path -LiteralPath $validateStamp) -or
                -not (Test-Path -LiteralPath $appInstallerOut)) {
                throw 'MSIX SDK smoke test did not produce expected manifest, validate stamp, and appinstaller outputs.'
            }

            # Verify incremental no-op skips MergeAppxManifest, ValidateAppxManifest, and GenerateMsixAppInstaller
            $t1Manifest = (Get-Item -LiteralPath $mergedManifest).LastWriteTimeUtc
            $t1Stamp = (Get-Item -LiteralPath $validateStamp).LastWriteTimeUtc
            $t1AppInst = (Get-Item -LiteralPath $appInstallerOut).LastWriteTimeUtc
            Start-Sleep -Milliseconds 1200

            & dotnet msbuild $msixProj -nologo `
                "-p:Configuration=$Configuration" `
                '-t:MergeAppxManifest;ValidateAppxManifest;GenerateMsixAppInstaller'
            if ($LASTEXITCODE -ne 0) { throw 'MSIX SDK incremental no-op build failed.' }

            if ((Get-Item -LiteralPath $mergedManifest).LastWriteTimeUtc -ne $t1Manifest -or
                (Get-Item -LiteralPath $validateStamp).LastWriteTimeUtc -ne $t1Stamp -or
                (Get-Item -LiteralPath $appInstallerOut).LastWriteTimeUtc -ne $t1AppInst) {
                throw 'Incremental build did not skip unchanged MergeAppxManifest/ValidateAppxManifest/GenerateMsixAppInstaller targets.'
            }

            # Touch fragment and verify downstream targets re-run
            (Get-Item -LiteralPath (Join-Path $msixWorkDir 'App' 'AppxFragment.xml')).LastWriteTimeUtc = [DateTime]::UtcNow.AddSeconds(2)
            & dotnet msbuild $msixProj -nologo `
                "-p:Configuration=$Configuration" `
                '-t:MergeAppxManifest;ExpandAppxResources;ValidateAppxManifest;GenerateMsixAppInstaller'
            if ($LASTEXITCODE -ne 0) { throw 'MSIX SDK incremental rebuild after fragment touch failed.' }

            if ((Get-Item -LiteralPath $mergedManifest).LastWriteTimeUtc -le $t1Manifest -or
                (Get-Item -LiteralPath $validateStamp).LastWriteTimeUtc -le $t1Stamp) {
                throw 'Touching AppxFragment.xml did not trigger incremental MergeAppxManifest/ValidateAppxManifest rebuild.'
            }

            # Verify staged files and manifest contents before Clean
            foreach ($stagedFile in @(
                (Join-Path $msixLayout 'App.dll'),
                (Join-Path $msixLayout 'Helper' 'Helper.dll')
            )) {
                if (-not (Test-Path -LiteralPath $stagedFile)) {
                    throw "MSIX SDK smoke test did not stage expected output '$stagedFile'."
                }
            }

            $manifestContent = Get-Content -LiteralPath $mergedManifest -Raw
            if ($manifestContent -notmatch 'Id="SmokeApp"' -or $manifestContent -notmatch 'Version="2\.1\.3\.0"' -or $manifestContent -notmatch '<DisplayName>MSIX Smoke Package</DisplayName>' -or $manifestContent -notmatch 'Language="fr-FR"' -or $manifestContent -match 'x-generate') {
                throw 'Merged AppxManifest.xml did not contain expected fragment Application, auto-derived version, substituted token, and expanded x-generate languages.'
            }

            # Verify CleanMsixLayout removes layout, appinstaller, stamps, and caches
            & dotnet msbuild $msixProj -nologo "-p:Configuration=$Configuration" '-t:Clean'
            if ($LASTEXITCODE -ne 0) { throw 'MSIX SDK Clean failed.' }

            foreach ($cleanedPath in @($msixLayout, $appInstallerOut, $validateStamp)) {
                if (Test-Path -LiteralPath $cleanedPath) {
                    throw "CleanMsixLayout did not remove '$cleanedPath'."
                }
            }
        } finally {
            Pop-Location
        }
    } finally {
        if ($null -eq $prevNuGetPackages) {
            Remove-Item Env:NUGET_PACKAGES -ErrorAction SilentlyContinue
        } else {
            $env:NUGET_PACKAGES = $prevNuGetPackages
        }
    }
    Write-Host 'MSIX SDK consumer smoke test passed (Shmuelie.MSBuild.MsixPackaging + incremental + clean).'

    # 3. Isolated dotnet new template pack smoke test for Shmuelie.MSBuild.MsixPackaging.Templates
    $templatesNupkg = Join-Path $artifacts "Shmuelie.MSBuild.MsixPackaging.Templates.$Version.nupkg"
    New-Item -ItemType Directory -Force -Path $templateHiveDir, $templateWorkDir | Out-Null

    & dotnet new install $templatesNupkg --debug:custom-hive $templateHiveDir
    if ($LASTEXITCODE -ne 0) { throw 'Failed to install Shmuelie.MSBuild.MsixPackaging.Templates into isolated hive.' }

    $pkgOutDir = Join-Path $templateWorkDir 'DemoPkg'
    & dotnet new msixpkg -n DemoPkg --publisher 'CN=SmokeTest' -o $pkgOutDir --debug:custom-hive $templateHiveDir
    if ($LASTEXITCODE -ne 0) { throw 'Failed to instantiate msixpkg template.' }

    $fragDir = Join-Path $templateWorkDir 'FragPlain'
    & dotnet new appxfragment --app-id DemoApp --executable 'DemoApp\DemoApp.exe' -o $fragDir --debug:custom-hive $templateHiveDir
    if ($LASTEXITCODE -ne 0) { throw 'Failed to instantiate plain appxfragment template.' }

    $fragStructDir = Join-Path $templateWorkDir 'FragStructured'
    & dotnet new appxfragment --app-id DemoApp --executable 'DemoApp\DemoApp.exe' --structured -o $fragStructDir --debug:custom-hive $templateHiveDir
    if ($LASTEXITCODE -ne 0) { throw 'Failed to instantiate structured appxfragment template.' }

    foreach ($expectedFile in @(
        (Join-Path $pkgOutDir 'DemoPkg.msbuildproj'),
        (Join-Path $pkgOutDir 'Package.base.appxmanifest'),
        (Join-Path $fragDir 'AppxFragment.xml'),
        (Join-Path $fragStructDir 'AppxFragment.xml')
    )) {
        if (-not (Test-Path -LiteralPath $expectedFile)) {
            throw "Template smoke test did not produce expected file '$expectedFile'."
        }
    }

    $structuredText = Get-Content -LiteralPath (Join-Path $fragStructDir 'AppxFragment.xml') -Raw
    if ($structuredText -notmatch '<AppxFragment>' -or $structuredText -notmatch 'Id="DemoApp"') {
        throw 'Structured appxfragment template output did not contain expected <AppxFragment> wrapper and AppId.'
    }

    Write-Host 'Template pack smoke test passed (Shmuelie.MSBuild.MsixPackaging.Templates).'
    Write-Host 'All package inspections and isolated consumer smoke tests passed.'
} finally {
    Pop-Location
    foreach ($cleanupDir in @($tasksCache, $msixCache, $msixWorkDir, $templateHiveDir, $templateWorkDir)) {
        if (Test-Path -LiteralPath $cleanupDir) {
            Remove-Item -LiteralPath $cleanupDir -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}
