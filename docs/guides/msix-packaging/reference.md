---
title: Properties, Items & Targets Reference
description: Complete MSBuild reference of properties, items, metadata, and targets for Shmuelie.MSBuild.MsixPackaging.
---

# Properties, Items & Targets Reference

Complete MSBuild reference for `Shmuelie.MSBuild.MsixPackaging`. For the compiled task classes, see the [API Reference](../../api/index.md) for `Shmuelie.MSBuild.MsixPackaging.Tasks.MergeAppxFragments` and `Shmuelie.MSBuild.MsixPackaging.Tasks.ValidateAppxManifest`.

## Properties

### Core & Layout

| Property | Default | Description |
| --- | --- | --- |
| `MsixFileName` | `$(MSBuildProjectName)` | Output package file name (without extension). |
| `MsixLayoutDir` | `$(MSBuildProjectDirectory)\$(IntermediateOutputPath)MsixLayout` | Intermediate directory where published apps, assets, and merged `AppxManifest.xml` are staged. |
| `MsixOutputDir` | `$(MSBuildProjectDirectory)\$(OutputPath)` | Directory where `.msix`, `.msixbundle`, `.msixsym`, `.appinstaller`, and `.msixupload` outputs are written. |
| `BaseAppxManifest` | `$(MSBuildProjectDirectory)\Package.base.appxmanifest` | Path to the base manifest template containing fragment markers. |
| `AppxFragmentFileName` | `AppxFragment.xml` | Filename searched inside each `ProjectReference` directory. |
| `MsixPackageImagesDir` | `$(MSBuildProjectDirectory)\Images` | Directory containing package-level `.png` logos (such as `StoreLogo.png`). |
| `MsixPackageVersion` | *(empty)* | Optional four-part numeric version (`1.2.3.0`) stamped into `Identity/@Version`. |
| `MsixAutoDeriveVersion` | `false` | When `true` and `MsixPackageVersion` is empty, derives a four-part numeric version from `<VersionPrefix>` / `<Version>` (for example `1.2.3` -> `1.2.3.0`). |
| `MsixAutoIncrementRevision` | `false` | When `true`, increments the fourth version segment across builds using `MsixRevisionFilePath`. |
| `MsixRevisionFilePath` | `$(IntermediateOutputPath)$(MsixFileName).revision.txt` | Counter file used by `MsixAutoIncrementRevision`. |
| `MsixTargetArchitecture` | *(empty)* | Optional architecture (`x64`, `x86`, `arm64`) stamped into `Identity/@ProcessorArchitecture`. |
| `MsixPackageExtension` | `.msix` | Single-package extension (for example `.msix` or `.appx`). |
| `MsixBundleExtension` | `.msixbundle` | Bundle output extension (for example `.msixbundle` or `.appxbundle`). |
| `MsixUncompressed` | `false` | Passes `/nc` to `MakeAppx.exe` to skip compression for faster inner-loop builds. |
| `MsixSkipSemanticValidation` | `false` | Passes `/nv` to `MakeAppx.exe` to skip semantic validation. |
| `MsixEncryptPackage` | `false` | Enables package encryption (`EncryptAppxPackage`) in `WinAppSdkMakeAppxPack`. |
| `MsixMakeAppxAdditionalParameters` | *(empty)* | Extra command-line flags forwarded to `MakeAppx.exe`. |
| `MsixValidateSchema` | `auto` | Windows SDK XSD validation mode: `auto` (validates when Windows SDK XSDs are installed; skips on Linux), `true`, or `false`. |
| `MsixValidateLayoutFiles` | `true` | Verifies that manifest executables and visual logo assets (including MRT-qualified variants) exist in `MsixLayoutDir`. |
| `MsixValidateTreatWarningsAsErrors` | `true` | Logs manifest validation diagnostics (`SHMX1003`–`SHMX1020`) as MSBuild errors (`true`) or warnings (`false`). |
| `MsixSchemaDirectory` | *(auto-detect)* | Optional explicit directory containing Windows SDK manifest `.xsd` schemas. |
| `MsixHashAlgorithmId` | `SHA256` | Hash algorithm used for packing and signing. |

### Publishing

| Property | Default | Description |
| --- | --- | --- |
| `MsixRuntimeIdentifier` | *(empty)* | Optional RuntimeIdentifier (for example `win-x64` or `win-arm64`) used when publishing referenced projects in single-package mode. |
| `MsixSelfContained` | `false` | Default `SelfContained` value passed when publishing referenced projects. |
| `MsixPublishSingleFile` | `false` | Default `PublishSingleFile` value passed when publishing referenced projects (omitted when `PublishAot=true`). |
| `MsixPublishReadyToRun` | *(empty)* | Optional default `PublishReadyToRun` value passed when publishing referenced projects. |
| `MsixPublishTrimmed` | *(empty)* | Optional default `PublishTrimmed` value passed when publishing referenced projects. |
| `MsixPublishAot` | *(empty)* | Optional default `PublishAot` value passed when publishing referenced projects (implies `SelfContained=true` unless overridden). |

### Resource Indexing (PRI)

| Property | Default | Description |
| --- | --- | --- |
| `MsixAutoDiscoverFrameworkDependencies` | `true` | Scans referenced projects' `project.assets.json` for MSIX framework packages (such as Windows App SDK and VCLibs). |
| `MsixStageFrameworkDependencies` | `true` | Copies discovered/explicit framework `.msix`/`.appx` packages into `$(MsixDependenciesOutputDir)\<arch>\`. |
| `MsixDependenciesOutputDir` | `$(MsixOutputDir)\Dependencies` | Destination root for staged framework dependency packages. |
| `MsixAppInstallerIncludeDependencies` | `true` | Emits `<Dependencies><Package ... /></Dependencies>` in `.appinstaller` when framework packages are resolved. |
| `MsixResourceIndexEnabled` | `auto` | Controls `MakePri.exe`: `auto` (runs if `.resw`, referenced `.pri`, or MRT-qualified assets exist), `true`, or `false`. |
| `MsixPriConfigPath` | *(empty)* | Optional custom `priconfig.xml` path; auto-generated when empty. |
| `MsixPriDefaultLanguage` | `en-US` | Default language qualifier used for `priconfig.xml` and placed first when expanding `<Resource Language="x-generate" />`. |
| `MsixMergeReferencedPriFiles` | `true` | Adds `<indexer-config type="PRI" />` to generated `priconfig.xml` so `.pri` files from referenced projects merge into `resources.pri`. |
| `MsixBundleAutoResourcePackageQualifiers` | *(empty)* | Optional pipe-separated qualifiers (for example `Language\|Scale\|DXFeatureLevel`) to generate and pack split resource packages in bundle mode. |

### Deployment & Dev Loop

| Property | Default | Description |
| --- | --- | --- |
| `MsixDeployOnBuild` | `false` | Automatically deploy the package/layout at the end of `BuildMsix`. |
| `MsixAutoDeployInVS` | `true` | Automatically sets `MsixDeployOnBuild=true` when `BuildingInsideVisualStudio=true`. |
| `MsixDeployMode` | `layout` | Deployment mode: `layout` (`Add-AppxPackage -Register`, skips pack/sign) or `msix` (full pack + install). |
| `MsixSparsePackageEnabled` | `false` | Enables sparse (external-location) MSIX packaging (`-ExternalLocation`, `/nv`, `<uap10:AllowExternalContent>` validation, skips `PublishToLayout`). |
| `MsixExternalLocation` | `$(MsixOutputDir)` | External binary directory passed to `Add-AppxPackage -ExternalLocation` and executable validation in sparse mode. |
| `MsixCopyContentItems` | `true` | Automatically stages `<Content CopyToOutputDirectory="Always\|PreserveNewest" />` items into `MsixLayoutDir`. |
| `MsixEntryPointProject` | *(auto)* | Optional entry-point `ProjectReference` for Visual Studio Deploy/F5 workflows and default `<Application>` fragment synthesis. |
| `MsixSynthesizeEntryPointFragment` | `true` | Automatically synthesizes a default `<Application>` fragment for `MsixEntryPointProject` when no `AppxFragment.xml` is present. |
| `MsixEntryPointTrustLevel` | `fullTrust` | Trust level (`fullTrust` or `mediumIL`) used when synthesizing an entry-point `<Application>` fragment. |
| `MsixUseHardlinksIfPossible` | `false` | Enables hardlink copying on staged assets and project outputs for faster builds. |
| `MsixHarvestWinmdRegistration` | `true` | Automatically harvests WinRT activatable classes from `.winmd` files in `MsixLayoutDir` into `<InProcessServer>` extensions. |
| `MsixAutoDiscoverExtensionSdks` | `true` | Auto-discovers Windows Extension SDK / VCLibs framework packages for native `.vcxproj` and `<SDKReference>` projects. |
| `MsixExtensionSdkRoots` | *(auto)* | Optional semicolon-separated Extension SDK directories overriding the default Windows Kits ExtensionSDKs path. |
| `MsixVisualAssetSourceImage` | *(empty)* | Optional high-resolution source image used by `GenerateMsixVisualAssets` (via `StbImageSharp` / `StbImageWriteSharp`) to generate scaled MSIX PNG assets. |
| `MsixVisualAssetOutputDir` | `$(MsixPackageImagesDir)` | Destination directory for generated scaled PNG visual assets. |
| `MsixVisualAssetPrefix` | *(empty)* | Optional filename prefix prepended to generated visual assets. |
| `MsixVisualAssetProfile` | `standard` | Visual asset generation profile: `standard` (32 assets) or `minimal` (10 core 100%/200% assets). |
| `MsixVisualAssetPaddingPercent` | `0` | Optional padding percentage (`0`–`40`) around the fitted source image. |
| `MsixVisualAssetBackgroundColor` | `transparent` | Canvas background color (`transparent` or hex such as `#0078D4`). |
| `MsixWackExePath` | *(auto)* | Optional path to `appcert.exe` for `RunMsixWack`. |
| `MsixWackReportPath` | `$(MsixOutputDir)\$(MsixFileName).wack.xml` | Output XML report path for `RunMsixWack`. |
| `MsixAllowLocalNetworkLoopback` | `false` | Grants local network loopback exemption via `CheckNetIsolation.exe` during dev-loop deployment. |
| `MsixDoNotLaunchApp` | `false` | Sets `doNotLaunchApp` in generated `launchSettings.json` profiles (`GenerateMsixLaunchProfile`). |
| `MsixDebuggerType` | `Managed` | Debugger engine mode (`Managed`, `Native`, or `Mixed`) for `GenerateMsixLaunchProfile`. |
| `MsixRemoteDeployMachine` | *(empty)* | Target computer name or IP address for `DeployMsixRemote`. |
| `MsixLaunchApplicationId` | *(first App Id)* | Application `Id` launched by `dotnet msbuild -t:LaunchMsix`. |

### Signing

| Property | Default | Description |
| --- | --- | --- |
| `MsixSigningEnabled` | `false` | Enables `SignMsix`. |
| `MsixCertificatePath` | *(empty)* | Path to a `.pfx` code-signing certificate. |
| `MsixCertificatePassword` | *(empty)* | Password for `MsixCertificatePath`. |
| `MsixCertificateThumbprint` | *(empty)* | Optional SHA-1 thumbprint of a code-signing certificate installed in the Windows Certificate Store. |
| `MsixGenerateTestCertificate` | `false` | Generates a throwaway in-memory self-signed `.pfx` matching `Identity/@Publisher` when signing without an explicit cert or Azure signing mode. |
| `MsixValidateSigningCertificate` | `true` | Validates certificate integrity and `Identity/@Publisher` match before signing with a `.pfx`. |
| `MsixTimestampUrl` | *(empty)* | Optional RFC 3161 timestamp server URL. |
| `MsixTimestampDigestAlgorithm` | `SHA256` | Digest algorithm used for RFC 3161 timestamping. |
| `MsixAzureCodeSigningEnabled` | `false` | Enables Azure Code Signing (Trusted Signing). |
| `MsixAzureCodeSigningDlibPath` | *(empty)* | Path to the Azure Code Signing `dlib`. |
| `MsixAzureCodeSigningEndpoint` | *(empty)* | Azure Code Signing endpoint URI. |
| `MsixAzureCodeSigningAccountName` | *(empty)* | Azure Code Signing account name. |
| `MsixAzureCodeSigningCertificateProfileName` | *(empty)* | Azure Code Signing certificate profile name. |
| `MsixAzureKeyVaultEnabled` | `false` | Enables Azure Key Vault signing. |
| `MsixAzureKeyVaultDlibPath` | *(empty)* | Path to the Azure Key Vault signing `dlib`. |
| `MsixAzureKeyVaultUrl` | *(empty)* | Azure Key Vault URI. |
| `MsixAzureKeyVaultCertificateId` | *(empty)* | Certificate identifier in Azure Key Vault. |

### Bundles & Distribution

| Property | Default | Description |
| --- | --- | --- |
| `MsixBundleEnabled` | `false` | Builds per-architecture `.msix` packages and combines them into an `.msixbundle` via `WinAppSdkMakeAppxBundle`. |
| `MsixBundlePlatforms` | `x64` | Pipe-separated architectures to build and bundle (for example `x64\|x86\|arm64` or `neutral`). |
| `MsixBundleMappingFile` | *(empty)* | Optional explicit MakeAppx bundle mapping file passed to `WinAppSdkMakeAppxBundle`. |
| `MsixFlatBundleEnabled` | `false` | Passes `/fb` to `WinAppSdkMakeAppxBundle` to emit a flat bundle. |
| `MsixPackagingLayoutPath` | `PackagingLayout.xml` *(if present)* | Optional `PackagingLayout.xml` hydrated into a bundle mapping file via `HydrateMsixPackagingLayout`. |
| `MsixSourceContentGroupMap` | `SourceAppxContentGroupMap.xml` *(if present)* | Optional streaming-install source map compiled into `AppxContentGroupMap.xml` via `WinAppSdkMakeAppxContentGroupMap`. |
| `MsixPackageBuildMode` | `Default` | Build mode: `Default`, `SideloadOnly`, `StoreOnly` (unsigned upload only), or `StoreAndSideload` (single-pass unsigned `.msixupload` plus signed sideload bundle). |
| `MsixStoreManifestPath` | `StoreManifest.xml` *(if present)* | Optional `StoreManifest.xml` validated (`SHMX1021`) and staged into the layout. |
| `MsixDeployOptionalPackages` | `true` | Automatically deploys resolved `MsixOptionalPackage` and `MsixModificationPackage` archives alongside the main package. |
| `MsixBundleOutput` | `$(MsixOutputDir)\$(MsixFileName).msixbundle` | Output path for the `.msixbundle`. |
| `MsixSymbolPackageEnabled` | `false` | Packages layout `.pdb` files into `.msixsym` symbol archive(s) (per architecture in bundle mode). |
| `MsixIncludePrivateSymbols` | `true` | When `false`, excludes `.pdb` files from the packed `.msix` payload while keeping them in `.msixsym`. |
| `MsixStripPrivateSymbols` | `false` | When `true`, strips private symbols from PDBs packaged into `.msixsym`. |
| `MsixPdbCmfExePath` | *(empty)* | Optional path to `mspdbcmf.exe` forwarded to `WinAppSdkGenerateAppxSymbolPackage`. |
| `MsixIsDebugFastLink` | `false` | Indicates whether PDBs were linked with `/DEBUG:FASTLINK` (forwarded to `WinAppSdkGenerateAppxSymbolPackage`). |
| `MsixSymbolPackageOutput` | `$(MsixOutputDir)\$(MsixFileName).msixsym` | Output path for `.msixsym` in single-package mode (bundle mode writes `$(MsixFileName)-<arch>.msixsym`). |
| `MsixAppInstallerEnabled` | `false` | Generates an `.appinstaller` file for sideload auto-updates via `GenerateMsixAppInstaller`. |
| `MsixAppInstallerUri` | *(empty)* | Public URL where the `.appinstaller` file is hosted (required when enabled). |
| `MsixAppInstallerPackageUri` | *(derived)* | Public URL of the `.msix`/`.msixbundle`; derived as a sibling of `MsixAppInstallerUri` when empty. |
| `MsixAppInstallerSchemaVersion` | `auto` | App Installer schema namespace: `auto` (`2018`, or `2021` when 2021 features are used), `2018`, or `2021`. |
| `MsixAppInstallerOnLaunchEnabled` | `true` | Emits `<OnLaunch>` inside `<UpdateSettings>`. |
| `MsixAppInstallerUpdateCheckHours` | `0` | Hours between update checks on launch (`0` checks every launch). |
| `MsixAppInstallerShowPrompt` | `false` | Sets `ShowPrompt="true"` on `<OnLaunch>` (auto-upgrades schema to `2021`). |
| `MsixAppInstallerUpdateBlocksActivation` | `false` | Sets `UpdateBlocksActivation="true"` on `<OnLaunch>` (requires `MsixAppInstallerShowPrompt=true`). |
| `MsixAppInstallerAutomaticBackgroundTask` | `false` | Emits `<AutomaticBackgroundTask />` inside `<UpdateSettings>`. |
| `MsixAppInstallerForceUpdateFromAnyVersion` | `false` | Emits `<ForceUpdateFromAnyVersion>true</ForceUpdateFromAnyVersion>` to allow downgrades/rollbacks. |
| `MsixAppInstallerOutput` | `$(MsixOutputDir)\$(MsixFileName).appinstaller` | Output path for `.appinstaller`. |
| `MsixExportPublicCertificate` | `true` | Exports the public `.cer` certificate to `MsixPublicCertificateOutput` when signing (including with `MsixGenerateTestCertificate=true`). |
| `MsixPublicCertificateOutput` | `$(MsixOutputDir)\$(MsixFileName).cer` | Output path for the exported public `.cer` certificate. |
| `MsixStoreAssociationPath` | `Package.StoreAssociation.xml` *(if present)* | Optional Partner Center `Package.StoreAssociation.xml` used to stamp `Identity/@Name`, `Publisher`, `PublisherDisplayName`, and `DisplayName`. |
| `MsixSideloadBundleEnabled` | `false` | Emits a self-contained sideload distribution folder (`CreateMsixSideloadBundle`) with the package, `.cer`, `Dependencies\`, `Install.ps1`, and optional `index.html`. |
| `MsixSideloadBundleDir` | `$(MsixOutputDir)\Sideload` | Destination folder for `CreateMsixSideloadBundle`. |
| `MsixSideloadGenerateInstallScript` | `true` | Generates `Install.ps1` inside `MsixSideloadBundleDir`. |
| `MsixSideloadGenerateIndexHtml` | `true` | Generates `index.html` with `ms-appinstaller:?source=...` inside `MsixSideloadBundleDir` when `MsixAppInstallerUri` is set. |
| `MsixStoreUploadEnabled` | `false` | Creates a Partner Center `.msixupload` container (requires `MsixBundleEnabled=true`). |
| `MsixStoreUploadOutput` | `$(MsixOutputDir)\$(MsixFileName).msixupload` | Output path for `.msixupload`. |

### Windows SDK & Build Tools

| Property | Default | Description |
| --- | --- | --- |
| `MsixWindowsSdkVersion` | *(auto-detect)* | Windows 10/11 SDK version (for example `10.0.26100.0`) used to locate `MakeAppx.exe`, `SignTool.exe`, and `MakePri.exe`. |
| `MsixSdkBuildToolsVersion` | `1.7.261119100` | Version of `Microsoft.Windows.SDK.BuildTools.MSIX` restored for compiled SDK tasks. |

## Items

| Item | Metadata | Description |
| --- | --- | --- |
| `ProjectReference` | `LayoutDir` | Destination subdirectory inside `$(MsixLayoutDir)` (use `.` for the package root). Also discovers `<ProjectDir>\$(AppxFragmentFileName)` and `<ProjectDir>\MsixImages\*.png`. |
| `ProjectReference` | `SelfContained`, `PublishSingleFile`, `PublishReadyToRun`, `PublishTrimmed`, `PublishAot`, `RuntimeIdentifier`, `TargetFramework`, `AdditionalProperties` | Optional per-project overrides forwarded to `Publish` (or `Build`). |
| `ProjectReference` | `IgnoreBundleRuntimeIdentifier` | Set to `true` to keep the item's `RuntimeIdentifier` even during multi-architecture bundle builds. |
| `ProjectReference` | `PublishTarget` | Target to invoke (`Publish` by default for managed projects, `Build` automatically for `.vcxproj`, or `Build` to stage build outputs directly; `None` skips staging). |
| `MsixContent` | `PackagePath` | Copies arbitrary content files into `$(MsixLayoutDir)\$(PackagePath)`. |
| `MsixManifestToken` | `Value` | Substitutes `$(Identity)` and `$Identity$` placeholders in the merged manifest with `Value`. |
| `MsixFrameworkPackage` | `Uri` *(optional)* | Explicit framework `.msix`/`.appx` package file to read identity from, inject into `<Dependencies>`, stage into `Dependencies\<arch>\`, and reference in `.appinstaller`. |
| `MsixFrameworkDependency` | `MinVersion`, `Publisher` | Explicit metadata-only `<PackageDependency>` entry to inject and deduplicate in `AppxManifest.xml`. |
| `MsixWinRtServer` | `ServerType`, `Path`, `ActivatableClasses`, `ThreadingModel`, `Instancing` | Injects deduplicated WinRT `InProcessServer` / `OutOfProcessServer` `<Extension>` entries into `AppxManifest.xml`. |
| `MsixOptionalPackage` | `Uri` *(optional)* | Optional MSIX/APPX package, bundle, or packaging project built, validated, staged, deployed, and listed under `<OptionalPackages>` in `.appinstaller`. |
| `MsixRelatedPackage` | `Uri` *(optional)* | Related MSIX/APPX package or bundle listed under `<RelatedPackages>` in `.appinstaller`. |
| `MsixModificationPackage` | `Uri` *(optional)* | MSIX modification package validated, staged, and deployed alongside the main package. |
| `MsixAppInstallerRepairUri` | — | Repair URI emitted under `<RepairUris>` in App Installer `2021` schema. |

## Targets

| Target | Category | Description |
| --- | --- | --- |
| `BuildMsix` | Orchestrator | Runs after `Build` and coordinates the active packaging pipeline. |
| `PublishToLayout` | Pipeline | Publishes each `ProjectReference` with `LayoutDir` metadata into the layout. |
| `DiscoverAppxFragments` | Pipeline | Discovers existing fragment files across referenced project directories. |
| `MergeAppxManifest` | Pipeline | Runs `MergeAppxFragments` to generate `$(MsixLayoutDir)\AppxManifest.xml`. |
| `ValidateAppxManifest` | Pipeline | Runs `ValidateAppxManifest` against the merged manifest. |
| `CopyMsixAssets` | Pipeline | Copies package images, per-project `MsixImages\*.png`, and `MsixContent` items. |
| `GenerateResourceIndex` | Pipeline | Runs upstream `WinAppSdk*Pri*` tasks to generate `resources.pri` (and optional split resource maps) when enabled/detected. |
| `PackMsix` | Pipeline | Generates the MakeAppx file map and runs `WinAppSdkMakeAppxPack`. |
| `BundleMsix` | Pipeline (bundle) | Packs each architecture in `MsixBundlePlatforms` and runs `WinAppSdkMakeAppxBundle`. |
| `GenerateMsixSymbolPackage` | Pipeline (opt-in) | Runs `WinAppSdkGenerateAppxSymbolPackage` over layout `.pdb` files (per architecture in bundle mode). |
| `GenerateMsixTestCertificate` | Pipeline (opt-in) | Runs `WinAppSdkGenerateDisposableSigningCertificate` in-process to generate a throwaway test certificate matching `Identity/@Publisher`. |
| `SignMsix` | Pipeline (opt-in) | Validates publisher/certificate (and Azure signing versions) and signs the `.msix`/`.msixbundle` via `WinAppSdkSignAppxPackage`. |
| `GenerateMsixAppInstaller` | Pipeline (opt-in) | Reads manifest identity via `XmlPeek` and writes the `.appinstaller` XML. |
| `CreateMsixUpload` | Pipeline (opt-in) | Wraps `.msixbundle` (and `.msixsym`) into `.msixupload` via `WinAppSdkCreateAppStoreContainer`. |
| `DeployMsixLayout` | Pipeline (dev) | Registers `$(MsixLayoutDir)\AppxManifest.xml` via `Add-AppxPackage -Register`. |
| `DeployMsixInstall` | Pipeline (dev) | Installs the built `.msix` via `Add-AppxPackage`. |
| `Deploy` | Standard MSBuild | Builds and deploys according to `MsixDeployMode` (supports Visual Studio Deploy and `dotnet msbuild -t:Deploy`). |
| `LaunchMsix` | Opt-in CLI | Launches the registered packaged application via `shell:AppsFolder\<PFN>!<AppId>`. |
| `InstallMsix` | Opt-in CLI | Installs the built `.msix` (`dotnet msbuild -t:InstallMsix`). |
| `RegisterMsixLayout` | Opt-in CLI | Registers the layout directory (`dotnet msbuild -t:RegisterMsixLayout`). |
| `UninstallMsix` | Opt-in CLI | Removes the installed package (`dotnet msbuild -t:UninstallMsix`). |
| `GenerateMsixVisualAssets` | Opt-in CLI | Generates scaled MSIX PNG visual assets from `MsixVisualAssetSourceImage` via `StbImageSharp` / `StbImageWriteSharp`. |
| `RunMsixWack` | Opt-in CLI | Runs Windows App Certification Kit (`appcert.exe`) against the built package or bundle. |
| `GenerateMsixLaunchProfile` | Opt-in CLI | Writes `Properties\launchSettings.json` with an `MsixPackage` profile honoring `MsixDoNotLaunchApp`, `MsixDebuggerType`, and `MsixAllowLocalNetworkLoopback`. |
| `DeployMsixRemote` | Opt-in CLI | Copies and installs the built package on `MsixRemoteDeployMachine` via PowerShell remoting. |
| `CleanMsixLayout` | Clean | Runs after `Clean` to remove layout, `.msix`, and unregister deployed layout. |
