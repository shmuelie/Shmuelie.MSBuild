---
title: Dev Loop, Visual Studio & Opt-In Targets
description: Use fast layout registration, Visual Studio Property Page and auto-deploy, and opt-in install/uninstall MSBuild targets with Shmuelie.MSBuild.MsixPackaging.
---

# Dev Loop, Visual Studio & Opt-In Targets

`Shmuelie.MSBuild.MsixPackaging` provides a fast inner development loop in both the CLI and Visual Studio without requiring a VSIX extension.

## Fast Layout Deployment

For day-to-day development, set `MsixDeployOnBuild=true` with `MsixDeployMode=layout` (the default):

```powershell
dotnet build MyAppPackage.msbuildproj -p:MsixDeployOnBuild=true
```

In `layout` mode:
- `BuildMsix` skips `PackMsix` and `SignMsix` completely.
- `DeployMsixLayout` registers `$(MsixLayoutDir)\AppxManifest.xml` directly using `Add-AppxPackage -Register ... -ForceApplicationShutdown`.
- Your packaged apps appear immediately in the Start Menu and App Execution Aliases work right away.

To test the full packed and signed `.msix` installer on build instead, set `MsixDeployMode=msix`:

```powershell
dotnet build MyAppPackage.msbuildproj -p:MsixDeployOnBuild=true -p:MsixDeployMode=msix
```

## Visual Studio Integration

### Auto-Deploy in Visual Studio

When building inside Visual Studio (`BuildingInsideVisualStudio=true`) and `MsixAutoDeployInVS=true` (the default), the SDK automatically enables `MsixDeployOnBuild=true` so pressing **Build** registers the layout immediately. To disable automatic registration in Visual Studio, set:

```xml
<PropertyGroup>
  <MsixAutoDeployInVS>false</MsixAutoDeployInVS>
</PropertyGroup>
```

### Visual Studio Project Property Page & Item Schemas

`Sdk.props` registers `Sdk/Shmuelie.MSBuild.MsixPackaging.PropertyPage.xaml`, `Sdk/Shmuelie.MSBuild.MsixPackaging.ProjectReferenceItem.xaml`, and `Sdk/Shmuelie.MSBuild.MsixPackaging.ContentItem.xaml` as `PropertyPageSchema` items, adding an **MSIX Packaging** page to Visual Studio's Project Properties UI with seven categories and exposing `LayoutDir`, per-reference publish overrides, and `PackagePath` in Solution Explorer's Properties window (F4):

- **Package Identity**: `MsixFileName`, `MsixPackageVersion`, `MsixAutoDeriveVersion`, `MsixAutoIncrementRevision`, `MsixUncompressed`, `MsixTargetArchitecture`
- **Publishing**: `MsixRuntimeIdentifier`, `MsixSelfContained`, `MsixPublishReadyToRun`, `MsixPublishTrimmed`, `MsixPublishAot`, `MsixPublishSingleFile`
- **Deployment**: `MsixDeployOnBuild`, `MsixAutoDeployInVS`, `MsixDeployMode`, `MsixSparsePackageEnabled`, `MsixExternalLocation`, `MsixLaunchApplicationId`
- **Signing**: `MsixSigningEnabled`, `MsixCertificateThumbprint`, `MsixCertificatePath`, `MsixGenerateTestCertificate`, `MsixValidateSigningCertificate`, `MsixTimestampUrl`
- **Bundle**: `MsixBundleEnabled`, `MsixBundlePlatforms`, `MsixStoreUploadEnabled`
- **Distribution**: `MsixSymbolPackageEnabled`, `MsixAppInstallerEnabled`, `MsixAppInstallerUri`
- **Resources**: `MsixResourceIndexEnabled`, `MsixPriDefaultLanguage`

Per-user settings saved in `<Project>.msbuildproj.user` are imported automatically by `Sdk.props`. For Visual Studio VSIX schema/template support and extensions for VS Code, JetBrains Rider, Zed, and Neovim, see [IDE Support, Schemas & Templates](ide-support.md).

## Opt-In Command-Line Targets

Invoke lifecycle targets directly with `dotnet msbuild -t:<Target>`:

```powershell
# Register the unpacked layout directory without repacking
dotnet msbuild MyAppPackage.msbuildproj -t:RegisterMsixLayout

# Install the built .msix package
dotnet msbuild MyAppPackage.msbuildproj -t:InstallMsix

# Uninstall the package by MsixFileName
dotnet msbuild MyAppPackage.msbuildproj -t:UninstallMsix

# Clean layout directory, .msix/.msixbundle/.msixsym/.appinstaller/.msixupload outputs,
# intermediate bundle/symbols/stamp/cache files, and unregister deployed layout
dotnet clean MyAppPackage.msbuildproj
```

## Incremental Builds

Core pipeline targets (`MergeAppxManifest`, `ValidateAppxManifest`, `GenerateResourceIndex`, `PackMsix`, `GenerateMsixSymbolPackage`, `SignMsix`, `GenerateMsixAppInstaller`, and `CreateMsixUpload`) declare MSBuild `Inputs`/`Outputs` along with property-hash caches and stamp files under `$(IntermediateOutputPath)` tracked in `FileWrites`. Re-running `dotnet build` when inputs and properties are unchanged skips those targets automatically.

## Alternative NuGet `PackageReference` Consumption

While `<Project Sdk="Shmuelie.MSBuild.MsixPackaging/1.0.0">` is the recommended approach, the package also ships `build/` and `buildTransitive/` `.props` and `.targets` files that import `Sdk\Sdk.props` and `Sdk\Sdk.targets` for traditional NuGet package consumption.

## Pinning Windows SDK & Build Tools Versions

- **`MsixWindowsSdkVersion`**: Leave empty to auto-detect the newest installed Windows 10/11 SDK containing `MakeAppx.exe` under `Windows Kits\10\bin\10.*`, or pin an exact version such as `10.0.26100.0`.
- **`MsixSdkBuildToolsVersion`**: Controls the version of `Microsoft.Windows.SDK.BuildTools.MSIX` restored for `MakeAppx`, `SignTool`, symbol, and Store tasks. Under Central Package Management (`ManagePackageVersionsCentrally=true`), the SDK automatically uses `VersionOverride` so you do not need to add a central `<PackageVersion>` entry.
