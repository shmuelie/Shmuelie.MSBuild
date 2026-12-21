# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Migrated and modernized `Shmuelie.MSBuild.Compression` and `Shmuelie.MSBuild.Publish` from `shmuelie/Shmuelie.MonoRepo` with bundled task dependencies under `tasks/net10.0/`, `build/` and `buildTransitive/` targets, bug fixes, and xUnit v3 test suites.
- Added `Shmuelie.MSBuild.MsixPackaging` MSBuild SDK adapted from `microsoft/MSBuildSdks#672` with `MergeAppxFragments` and `ValidateAppxManifest` tasks, xUnit v3 tests, and multi-app sample under `samples/MsixPackaging/`.
- Added repository build infrastructure (`.slnx`, `global.json` with `Microsoft.Testing.Platform`, Central Package Management, `Directory.Build.props`, `.editorconfig`), `package-policy.json`, isolated local-feed consumer smoke tests, branding/package icons, GitHub Actions CI/Release/Docs workflows, and DocFX documentation site.

[Unreleased]: https://github.com/shmuelie/Shmuelie.MSBuild/commits/main
