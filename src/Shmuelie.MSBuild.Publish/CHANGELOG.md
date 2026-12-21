# Changelog

All notable changes to `Shmuelie.MSBuild.Publish` will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `NugetPublish` task upgraded to `NuGet.Commands` 8.x with `AllowInsecureConnections` support.
- `build/` and `buildTransitive/` MSBuild targets with bundled runtime dependencies under `tasks/net10.0/`.

[Unreleased]: https://github.com/shmuelie/Shmuelie.MSBuild/commits/main