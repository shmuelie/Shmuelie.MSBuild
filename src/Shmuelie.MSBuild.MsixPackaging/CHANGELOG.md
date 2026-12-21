# Changelog

All notable changes to `Shmuelie.MSBuild.MsixPackaging` will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Initial `Shmuelie.MSBuild.MsixPackaging` MSBuild SDK package adapted from `microsoft/MSBuildSdks#672`.
- Compiled MSBuild tasks `MergeAppxFragments` and `ValidateAppxManifest` targeting `netstandard2.0`.
- `Sdk/` and `build/`/`buildTransitive/` packaging pipeline supporting single `.msix`, multi-architecture `.msixbundle`, `.msixsym`, `.appinstaller`, `.msixupload`, signing, Visual Studio property page, and layout deployment.

[Unreleased]: https://github.com/shmuelie/Shmuelie.MSBuild/commits/main
