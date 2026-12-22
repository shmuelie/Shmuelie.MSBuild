# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.1.0] - 2026-12-21

### Added

- **`Shmuelie.MSBuild.MsixPackaging` `.wapproj` parity**:
  - Configurable publish modes (`MsixSelfContained`, `MsixPublishReadyToRun`, `MsixPublishTrimmed`, `MsixPublishAot`, `MsixPublishSingleFile`, `MsixRuntimeIdentifier`), root `LayoutDir="."`, per-`ProjectReference` overrides, and native `.vcxproj` / `PublishTarget="Build"` staging (`ResolveMsixPublishItems`).
  - Certificate store thumbprint signing (`MsixCertificateThumbprint`), opt-in 4-part version derivation (`MsixAutoDeriveVersion`) and revision auto-increment (`MsixAutoIncrementRevision`), manifest token substitution (`MsixManifestToken`), and `MakeAppx` options (`/nc`, `/nv`, encryption, `.appx`/`.msix` extensions).
  - Incremental build support (`Inputs`/`Outputs`, property-hash input caches, stamp files, `FileWrites`) and complete `CleanMsixLayout` artifact cleanup.
  - Windows SDK XSD manifest validation (`MsixValidateSchema=auto|true|false`), layout executable and MRT-qualified visual asset checks, identity/version-bound rules, and structured `SHMX1001`–`SHMX1020` diagnostics with file/line/column info.
  - MRT/PRI resource discovery (`ExpandAppxResources`), recursive qualified asset preservation, `<Resource Language="x-generate" />` auto-expansion, referenced `.pri` merging, and opt-in split resource packages in bundles.
  - Automatic MSIX framework dependency discovery and staging (`ResolveMsixFrameworkDependencies`), `<PackageDependency>` deduplication/injection, `Dependencies\<arch>\` staging, and `.appinstaller` `<Dependencies>` output.
  - Public `.cer` export (including auto-generated test certificates), `Package.StoreAssociation.xml` identity stamping, and opt-in sideload distribution folder generation (`GenerateMsixSideloadBundle` with `Install.ps1` and `index.html`).
  - Standard `Deploy` and `LaunchMsix` targets, sparse (external-location) MSIX mode (`MsixSparsePackageEnabled`, `MsixExternalLocation`, `SHMX1012`), standard `<Content CopyToOutputDirectory>` staging, and WinRT server extension injection (`DiscoverMsixWinRtExtensions`).
- Expanded DocFX documentation site with full `Shmuelie.MSBuild.MsixPackaging` guides and MSBuild reference.

### Changed

- Updated all NuGet package icons (`Shmuelie.MSBuild.Compression`, `Shmuelie.MSBuild.Publish`, `Shmuelie.MSBuild.MsixPackaging`) and repository branding assets (`logo`, `favicon`, `social-preview`) to a cohesive modern style.

### Fixed

- Fixed per-project `MsixImages\` wildcard discovery in `CopyMsixAssets` and moved asset copying ahead of `ValidateAppxManifest`.

## [1.0.0] - 2026-12-21

### Added

- Migrated and modernized `Shmuelie.MSBuild.Compression` and `Shmuelie.MSBuild.Publish` from `shmuelie/Shmuelie.MonoRepo` with bundled task dependencies under `tasks/net10.0/`, `build/` and `buildTransitive/` targets, bug fixes, and xUnit v3 test suites.
- Added `Shmuelie.MSBuild.MsixPackaging` MSBuild SDK adapted from `microsoft/MSBuildSdks#672` with `MergeAppxFragments` and `ValidateAppxManifest` tasks, xUnit v3 tests, and multi-app sample under `samples/MsixPackaging/`.
- Added repository build infrastructure (`.slnx`, `global.json` with `Microsoft.Testing.Platform`, Central Package Management, `Directory.Build.props`, `.editorconfig`), `package-policy.json`, isolated local-feed consumer smoke tests, branding/package icons, GitHub Actions CI/Release/Docs workflows, and DocFX documentation site.

[Unreleased]: https://github.com/shmuelie/Shmuelie.MSBuild/compare/v1.1.0...HEAD
[1.1.0]: https://github.com/shmuelie/Shmuelie.MSBuild/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/shmuelie/Shmuelie.MSBuild/releases/tag/v1.0.0
