# Changelog

All notable changes to `Shmuelie.MSBuild.Compression` will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.2.0] - 2026-12-26

### Changed

- Updated `Microsoft.Build.Framework` and `Microsoft.Build.Utilities.Core` references to `18.9.6`.

## [1.1.0] - 2026-12-21

### Changed

- Updated package icon to the unified `Shmuelie.MSBuild` branding style.

## [1.0.0] - 2026-12-21

### Added

- `ArchiveDirectory` task supporting Zip and Tar archives with configurable compression formats.
- `ArchiveFile` task for GZip compression of individual files.
- `ExtractArchive` task with cancellation, incremental file skipping, and path-traversal protection.
- `build/` and `buildTransitive/` MSBuild targets with bundled runtime dependencies under `tasks/net10.0/`.

[Unreleased]: https://github.com/shmuelie/Shmuelie.MSBuild/compare/v1.2.0...HEAD
[1.2.0]: https://github.com/shmuelie/Shmuelie.MSBuild/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/shmuelie/Shmuelie.MSBuild/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/shmuelie/Shmuelie.MSBuild/releases/tag/v1.0.0