---
title: Multi-Architecture Bundles & Distribution
description: Build multi-architecture .msixbundle packages alongside .msixsym symbol packages, .appinstaller auto-update files, and .msixupload Store containers.
---

# Multi-Architecture Bundles & Distribution

`Shmuelie.MSBuild.MsixPackaging` supports opt-in multi-architecture `.msixbundle` packaging as well as Partner Center and sideload distribution outputs (`.msixsym`, `.appinstaller`, and `.msixupload`).

## Multi-Architecture Bundles (`.msixbundle`)

Enable bundle mode with `MsixBundleEnabled=true` and list pipe-separated target architectures in `MsixBundlePlatforms`:

```powershell
dotnet build MyAppPackage.msbuildproj -c Release `
  -p:MsixBundleEnabled=true `
  "-p:MsixBundlePlatforms=x64|x86|arm64"
```

### Required `<RuntimeIdentifiers>` on Referenced Apps

Each referenced app project must declare the matching Windows Runtime Identifiers so `dotnet restore` downloads assets for every bundled architecture:

```xml
<PropertyGroup>
  <RuntimeIdentifiers>win-x64;win-x86;win-arm64</RuntimeIdentifiers>
</PropertyGroup>
```

### How Bundle Mode Works

1. `_PrepareBundlePackages` creates a clean intermediate `obj\...\bundle\packages\` directory.
2. `_PackOneArchitecture` invokes `_PackArchitecture` once per architecture in `MsixBundlePlatforms` with:
   - `MsixTargetArchitecture=<arch>` (stamped into `Identity/@ProcessorArchitecture`)
   - `_MsixPublishRid=win-<arch>`
   - Isolated `MsixLayoutDir` per architecture
   - Unsigned per-architecture `.msix` written to `bundle\packages\<MsixFileName>-<arch>.msix`
3. `BundleMsix` copies the first architecture's layout to `$(MsixLayoutDir)` (so downstream signing and App Installer targets can inspect identity) and runs `WinAppSdkMakeAppxBundle` to produce `$(MsixBundleOutput)` (default `$(MsixOutputDir)\$(MsixFileName).msixbundle`).
4. Downstream targets (`GenerateMsixSymbolPackage`, `SignMsix`, `GenerateMsixAppInstaller`, `CreateMsixUpload`, `CreateMsixSideloadBundle`) operate on the bundle.

## Symbol Package (`.msixsym`)

Set `MsixSymbolPackageEnabled=true` to package `.pdb` files into `.msixsym` archive(s) for Partner Center crash dump analysis:

- In single-package mode, produces `$(MsixSymbolPackageOutput)` (default `$(MsixOutputDir)\$(MsixFileName).msixsym`).
- In bundle mode, produces one `.msixsym` per bundled architecture (`$(MsixOutputDir)\$(MsixFileName)-<arch>.msixsym`) from each architecture's staged layout and includes all of them in `.msixupload`.
- Set `<MsixIncludePrivateSymbols>false</MsixIncludePrivateSymbols>` to exclude `.pdb` files from the packed `.msix` payload while retaining them in `.msixsym`, and `<MsixStripPrivateSymbols>true</MsixStripPrivateSymbols>` to strip private symbols during `.msixsym` creation.

```xml
<PropertyGroup>
  <MsixSymbolPackageEnabled>true</MsixSymbolPackageEnabled>
  <MsixIncludePrivateSymbols>false</MsixIncludePrivateSymbols>
  <MsixStripPrivateSymbols>true</MsixStripPrivateSymbols>
  <!-- Optional override for single-package mode; defaults to $(MsixOutputDir)\$(MsixFileName).msixsym -->
  <MsixSymbolPackageOutput>$(MsixOutputDir)\$(MsixFileName).msixsym</MsixSymbolPackageOutput>
</PropertyGroup>
```

## App Installer (`.appinstaller`)

Set `MsixAppInstallerEnabled=true` and `MsixAppInstallerUri` to emit a Windows App Installer XML file for sideload auto-updates:

```xml
<PropertyGroup>
  <MsixAppInstallerEnabled>true</MsixAppInstallerEnabled>
  <MsixAppInstallerUri>https://releases.example.com/myapp/MyAppBundle.appinstaller</MsixAppInstallerUri>
  <!-- Optional: defaults to sibling .msix or .msixbundle next to MsixAppInstallerUri -->
  <MsixAppInstallerPackageUri>https://releases.example.com/myapp/MyAppBundle.msixbundle</MsixAppInstallerPackageUri>
  <!-- Hours between update checks on launch; 0 checks every launch -->
  <MsixAppInstallerUpdateCheckHours>24</MsixAppInstallerUpdateCheckHours>
</PropertyGroup>
```

- Identity (`Name`, `Publisher`, `Version`, `ProcessorArchitecture`) is read automatically from the merged `AppxManifest.xml`.
- When `MsixBundleEnabled=true`, `<MainBundle ... />` is written; otherwise `<MainPackage ... />` is written.

## Microsoft Store Upload Container (`.msixupload`)

Set `MsixStoreUploadEnabled=true` (requires `MsixBundleEnabled=true`) to wrap the `.msixbundle` — and the `.msixsym` if `MsixSymbolPackageEnabled=true` — into a `.msixupload` file for Microsoft Store / Partner Center submission:

```powershell
dotnet build MyAppPackage.msbuildproj -c Release `
  -p:MsixBundleEnabled=true `
  "-p:MsixBundlePlatforms=x64|arm64" `
  -p:MsixSymbolPackageEnabled=true `
  -p:MsixStoreUploadEnabled=true
```
