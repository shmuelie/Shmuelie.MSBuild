# Changelog

All notable changes to `Shmuelie.MSBuild.Compression` will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `ArchiveDirectory` task supporting Zip and Tar archives with configurable compression formats.
- `ArchiveFile` task for GZip compression of individual files.
- `ExtractArchive` task with cancellation, incremental file skipping, and path-traversal protection.
- `build/` and `buildTransitive/` MSBuild targets with bundled runtime dependencies under `tasks/net10.0/`.

[Unreleased]: https://github.com/shmuelie/Shmuelie.MSBuild/commits/main