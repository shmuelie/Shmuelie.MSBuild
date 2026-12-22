# Changelog

All notable changes to `Shmuelie.MSBuild.MsixPackaging` will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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

[Unreleased]: https://github.com/shmuelie/Shmuelie.MSBuild/compare/v1.1.0...HEAD
[1.1.0]: https://github.com/shmuelie/Shmuelie.MSBuild/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/shmuelie/Shmuelie.MSBuild/releases/tag/v1.0.0
