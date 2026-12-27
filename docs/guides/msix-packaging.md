---
title: MSIX Packaging SDK
description: Package multiple .NET projects into a sideloadable .msix or multi-architecture .msixbundle using Shmuelie.MSBuild.MsixPackaging and per-project AppxFragment.xml files.
---

# MSIX Packaging SDK (`Shmuelie.MSBuild.MsixPackaging`)

`Shmuelie.MSBuild.MsixPackaging` is a reusable MSBuild SDK that packages multiple .NET projects into a single sideloadable `.msix` or multi-architecture `.msixbundle`. It replaces the legacy WAP/DesktopBridge packaging project with a transparent, SDK-style MSBuild workflow powered by per-project `AppxFragment.xml` manifest entries and the compiled Windows SDK tasks in `Microsoft.Windows.SDK.BuildTools.MSIX`.

## Guides in This Section

- [Fragments & Manifests](msix-packaging/fragments.md) — Plain vs structured `<AppxFragment>` entries, all four insertion markers, version/architecture stamping, manifest validation, assets, and PRI indexing.
- [Signing & Certificates](msix-packaging/signing.md) — Local `.pfx` certificates, auto-generated test certificates, RFC 3161 timestamping, publisher validation, Azure Code Signing, and Azure Key Vault.
- [Bundles & Distribution](msix-packaging/bundling-distribution.md) — Multi-architecture `.msixbundle` builds, `.msixsym` symbol packages, `.appinstaller` auto-update files, and `.msixupload` Store containers.
- [Dev Loop & Visual Studio](msix-packaging/dev-loop.md) — Fast layout registration, Visual Studio auto-deploy and Property Page, opt-in install/uninstall targets, and SDK/tooling version pinning.
- [IDE Support, Schemas & Templates](msix-packaging/ide-support.md) — Canonical XSD schemas, `dotnet new` templates, and first-party integrations for Visual Studio, VS Code, JetBrains Rider, Zed, and Neovim.
- [Properties, Items & Targets Reference](msix-packaging/reference.md) — Complete reference tables for every SDK property, item, and target.

## Prerequisites

- **.NET SDK** matching your project's `TargetFramework` (for example `.NET 10`).
- **Windows 10/11 SDK** (`10.0.17763.0` or later) on Windows for `MakeAppx.exe`, `SignTool.exe`, and `MakePri.exe`.
- No manual tooling packages required: the SDK automatically imports `Microsoft.Build.NoTargets` and injects a private `Microsoft.Windows.SDK.BuildTools.MSIX` package reference (with `ExcludeAssets="build;buildTransitive;compile;runtime"` so only its compiled task assembly is used).

## Step-by-Step Quick Start

### 1. Create a packaging project

Create a `.msbuildproj` file using `Shmuelie.MSBuild.MsixPackaging` as the project SDK. Reference each app project you want to package with `LayoutDir` metadata:

```xml
<!-- MyAppPackage.msbuildproj -->
<Project Sdk="Shmuelie.MSBuild.MsixPackaging/1.2.0">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <MsixFileName>MyAppBundle</MsixFileName>
    <MsixPackageVersion>1.0.0.0</MsixPackageVersion>
  </PropertyGroup>

  <ItemGroup>
    <ProjectReference Include="..\App1\App1.csproj" LayoutDir="App1" />
    <ProjectReference Include="..\App2\App2.csproj" LayoutDir="App2" />
    <MsixContent Include="config.json" PackagePath="Assets\config.json" />
  </ItemGroup>
</Project>
```

> [!TIP]
> You can also omit the inline version from `<Project Sdk="Shmuelie.MSBuild.MsixPackaging">` and pin the version in `global.json` under `"msbuild-sdks"`:
> ```json
> {
>   "msbuild-sdks": {
>     "Shmuelie.MSBuild.MsixPackaging": "1.2.0"
>   }
> }
> ```

### 2. Create `Package.base.appxmanifest`

Place `Package.base.appxmanifest` alongside the `.msbuildproj` (or point `BaseAppxManifest` to another path):

```xml
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
         xmlns:uap3="http://schemas.microsoft.com/appx/manifest/uap/windows10/3"
         xmlns:uap5="http://schemas.microsoft.com/appx/manifest/uap/windows10/5"
         xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
         IgnorableNamespaces="uap3 uap5 rescap">
  <Identity Name="MyAppBundle" Publisher="CN=MyPublisher" Version="1.0.0.0" ProcessorArchitecture="x64" />
  <Properties>
    <DisplayName>My App Bundle</DisplayName>
    <PublisherDisplayName>My Team</PublisherDisplayName>
    <Logo>Images\StoreLogo.png</Logo>
  </Properties>
  <Dependencies>
    <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
    <!-- APPX_DEPENDENCIES_INSERTED_HERE -->
  </Dependencies>
  <Resources>
    <Resource Language="en-us" />
  </Resources>
  <Applications>
    <!-- APPX_FRAGMENTS_INSERTED_HERE -->
  </Applications>
  <Extensions>
    <!-- APPX_EXTENSIONS_INSERTED_HERE -->
  </Extensions>
  <Capabilities>
    <Capability Name="internetClient" />
    <rescap:Capability Name="runFullTrust" />
    <!-- APPX_CAPABILITIES_INSERTED_HERE -->
  </Capabilities>
</Package>
```

Place package-level logos (such as `StoreLogo.png`) in an `Images\` directory next to the `.msbuildproj`.

### 3. Add `AppxFragment.xml` to each app project

In each referenced project's directory, create an `AppxFragment.xml` file describing that app's `<Application>` entry (and optionally any extra capabilities, extensions, or dependencies):

```xml
<Application Id="App1" Executable="App1\App1.exe" EntryPoint="Windows.FullTrustApplication">
  <uap3:VisualElements DisplayName="App 1"
                       Description="Primary desktop app"
                       Square150x150Logo="Images\App1.Square150x150Logo.png"
                       Square44x44Logo="Images\App1.Square44x44Logo.png"
                       BackgroundColor="transparent"
                       VisualGroup="My App Bundle" />
</Application>
```

Place per-app PNG assets in `<AppProjectDir>\MsixImages\` — they are automatically copied into `MsixLayout\Images\`.

### 4. Build the MSIX

```powershell
dotnet build MyAppPackage.msbuildproj -c Release
```

By default, all signing, symbol, App Installer, bundling, and Store upload stages are opt-in and disabled, so the default build produces a single unsigned `.msix` at `bin\Release\net10.0\MyAppBundle.msix`.

## Pipeline Architecture

`BuildMsix` runs after `Build` and selects one of three pipelines based on your properties:

| Mode | Condition | Target Sequence |
| --- | --- | --- |
| **Single package** (default) | `MsixBundleEnabled != true` and `MsixDeployOnBuild != true` | `PublishToLayout` -> `DiscoverAppxFragments` -> `MergeAppxManifest` -> `ValidateAppxManifest` -> `CopyMsixAssets` -> `GenerateResourceIndex` -> `PackMsix` -> *`GenerateMsixSymbolPackage`* -> *`SignMsix`* -> *`GenerateMsixAppInstaller`* |
| **Multi-architecture bundle** | `MsixBundleEnabled == true` | `BundleMsix` (per-arch core + `PackMsix` + `makeappx bundle`) -> *`GenerateMsixSymbolPackage`* -> *`SignMsix`* -> *`GenerateMsixAppInstaller`* -> *`CreateMsixUpload`* |
| **Dev-loop layout deploy** | `MsixDeployOnBuild == true` and `MsixDeployMode == layout` | `PublishToLayout` -> `DiscoverAppxFragments` -> `MergeAppxManifest` -> `ValidateAppxManifest` -> `CopyMsixAssets` -> `GenerateResourceIndex` -> `DeployMsixLayout` *(skips `PackMsix` and `SignMsix`)* |

*(Italicized targets are opt-in no-ops unless their corresponding `Msix*Enabled` property is `true`.)*

## Multi-App Sample Walkthrough

The repository includes a working multi-app sample under [`samples/MsixPackaging`](https://github.com/shmuelie/Shmuelie.MSBuild/tree/main/samples/MsixPackaging) that merges three apps with different project types and target frameworks into one MSIX:

| Project | Type | Target Framework | Manifest Contributions |
| --- | --- | --- | --- |
| `SampleConsoleApp` | Console | `net10.0` | `<Application>` + `windows.appExecutionAlias` CLI alias (`uap5:Extension`) |
| `SampleWpfApp` | WPF GUI | `net10.0-windows` | `<Application>` (Start Menu entry) |
| `SampleWinFormsApp` | WinForms GUI | `net10.0-windows` | `<Application>` (Start Menu entry) |

`SamplePackaging.msbuildproj` enables test-certificate signing (`MsixSigningEnabled=true`, `MsixGenerateTestCertificate=true`), symbol packaging (`MsixSymbolPackageEnabled=true`), and App Installer generation (`MsixAppInstallerEnabled=true`) out of the box:

```powershell
# Single signed .msix + .msixsym + .appinstaller
dotnet build samples/MsixPackaging/SamplePackaging.msbuildproj -c Release

# Multi-architecture .msixbundle + .msixupload + .msixsym + .appinstaller
dotnet build samples/MsixPackaging/SamplePackaging.msbuildproj -c Release `
  -p:MsixBundleEnabled=true `
  "-p:MsixBundlePlatforms=x64|x86" `
  -p:MsixStoreUploadEnabled=true
```
