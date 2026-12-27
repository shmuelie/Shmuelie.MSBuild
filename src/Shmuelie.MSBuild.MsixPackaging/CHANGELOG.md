# Changelog

All notable changes to `Shmuelie.MSBuild.MsixPackaging` will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.2.0] - 2026-12-26

### Added

- Canonical XSD schemas (`AppxFragment.xsd`, `PackageBaseAppxManifest.xsd`, `MsixPackaging.Project.xsd`, `MsixPackaging.MSBuild.xsd`), `catalog.xml`, `msix-metadata.json`, snippets, CPS item property schemas, and fragment source-line mapping (`ManifestSourceMap`).
- Neutral / `AnyCPU` bundle architectures, single-pass `StoreAndSideload` / `StoreOnly` build modes (`MsixPackageBuildMode`), and `StoreManifest.xml` validation (`SHMX1021`).
- Compiled `GenerateMsixAppInstaller` task supporting `2018` / `2021` schemas (`AutomaticBackgroundTask`, `ForceUpdateFromAnyVersion`, `ShowPrompt`, `UpdateBlocksActivation`, `MsixAppInstallerRepairUri`, `<OptionalPackages>`, `<RelatedPackages>`).
- Optional, Related, and Modification package resolution, validation, staging, and deployment (`ResolveMsixOptionalPackages`).
- Streaming install Content Group Maps (`WinAppSdkMakeAppxContentGroupMap`), flat bundles (`/fb`), and `PackagingLayout.xml` hydration (`HydrateMsixPackagingLayout`).
- Automatic `.winmd` WinRT harvesting (`System.Reflection.Metadata`) and Windows Extension SDK / `.vcxproj` VCLibs discovery.
- UWP `.build.appxrecipe` staging, payload deduplication (`SHMX1022`), legacy COM/satellite output collection, hardlink staging (`MsixUseHardlinksIfPossible`), and optional EntryPoint fragment synthesis (`ResolveMsixReferenceOutputs`).
- Cross-platform visual asset generation (`GenerateMsixVisualAssets` via `StbImageSharp` / `StbImageWriteSharp`), WACK runner (`RunMsixWack`), loopback exemption (`MsixAllowLocalNetworkLoopback`), `GenerateMsixLaunchProfile`, and `DeployMsixRemote`.

### Changed

- Replaced raw `MakeAppx.exe bundle` `<Exec>` with `WinAppSdkMakeAppxBundle`, `New-MsixTestCertificate.ps1` with `WinAppSdkGenerateDisposableSigningCertificate` / `WinAppSdkRemoveDisposableSigningCertificate` (+ Azure signing version checks), raw `MakePri.exe` `<Exec>` with upstream `WinAppSdk*Pri*` tasks, and custom sideload `index.html` with `WinAppSdkGenerateLandingPage`.
- Updated `Microsoft.Build.Framework` and `Microsoft.Build.Utilities.Core` references to `18.9.6`.

### Fixed

- Packaged per-architecture `.msixsym` files across all bundled architectures inside `.msixupload` and exposed `MsixIncludePrivateSymbols` / `MsixStripPrivateSymbols`.

## [1.1.0] - 2026-12-21

### Added

- Configurable publish modes and per-`ProjectReference` overrides (`ResolveMsixPublishItems`), root `LayoutDir="."`, and native `.vcxproj` / `PublishTarget="Build"` staging.
- Certificate store thumbprint signing, opt-in 4-part version derivation and revision increment, `MsixManifestToken` substitution, and `MakeAppx` options (`/nc`, `/nv`, encryption, `.appx`/`.msix`).
- Incremental build `Inputs`/`Outputs` + caches/stamps and complete `CleanMsixLayout` cleanup.
- Windows SDK XSD manifest validation (`MsixValidateSchema=auto`), layout executable and MRT-qualified logo validation, and structured `SHMX1001`–`SHMX1020` diagnostics.
- MRT/PRI resource discovery (`ExpandAppxResources`), nested qualified asset preservation, `<Resource Language="x-generate" />` expansion, `.pri` merging, and opt-in split resource packages.
- MSIX framework dependency auto-discovery, `<PackageDependency>` injection, `Dependencies\<arch>\` staging, and `.appinstaller` `<Dependencies>` (`ResolveMsixFrameworkDependencies`).
- Public `.cer` export, `Package.StoreAssociation.xml` identity stamping, and opt-in sideload bundle generation (`GenerateMsixSideloadBundle`).
- Standard `Deploy`/`LaunchMsix` targets, sparse (external-location) MSIX support, `<Content CopyToOutputDirectory>` staging, and WinRT server extensions (`DiscoverMsixWinRtExtensions`).

### Changed

- Updated package icon to the unified `Shmuelie.MSBuild` branding style.

### Fixed

- Fixed per-project `MsixImages\` wildcard discovery in `CopyMsixAssets`.

## [1.0.0] - 2026-12-21

### Added

- Initial `Shmuelie.MSBuild.MsixPackaging` MSBuild SDK package adapted from `microsoft/MSBuildSdks#672`.
- Compiled MSBuild tasks `MergeAppxFragments` and `ValidateAppxManifest` targeting `netstandard2.0`.
- `Sdk/` and `build/`/`buildTransitive/` packaging pipeline supporting single `.msix`, multi-architecture `.msixbundle`, `.msixsym`, `.appinstaller`, `.msixupload`, signing, Visual Studio property page, and layout deployment.

[Unreleased]: https://github.com/shmuelie/Shmuelie.MSBuild/compare/v1.2.0...HEAD
[1.2.0]: https://github.com/shmuelie/Shmuelie.MSBuild/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/shmuelie/Shmuelie.MSBuild/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/shmuelie/Shmuelie.MSBuild/releases/tag/v1.0.0
