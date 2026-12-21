# Contributing to Shmuelie.MSBuild

Thank you for your interest in contributing to `Shmuelie.MSBuild`!

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (pinned via `global.json`)
- PowerShell 7.4+ (`pwsh`) for running the packaging verification harness

## Building, Testing, and Validating Locally

From the repository root:

```powershell
dotnet build Shmuelie.MSBuild.slnx -c Release
dotnet test --solution Shmuelie.MSBuild.slnx -c Release --no-build
dotnet format Shmuelie.MSBuild.slnx --verify-no-changes --no-restore
dotnet pack Shmuelie.MSBuild.slnx -c Release --no-build
./eng/package/Test-Packages.ps1 -Configuration Release
```

## Coding & Package Standards

- **MSBuild task packaging**: Task packages must set `DevelopmentDependency=true`, bundle runtime dependencies cleanly under `tasks/<tfm>/`, and provide `build/` and `buildTransitive/` targets (or `Sdk/` for SDK packages).
- **Formatting**: Follow `.editorconfig` and verify with `dotnet format Shmuelie.MSBuild.slnx --verify-no-changes --no-restore`.
- **Tests**: Add focused xUnit v3 tests covering new behavior and edge cases. Tests must run offline without requiring live network access.
- **New packages**: Every new packable project under `src/` must include XML doc comments, a package `README.md`, xUnit v3 tests under `tests/`, a 128x128 PNG icon under `assets/packages/`, an entry in `package-policy.json`, and consumer smoke-test coverage under `eng/`.

## Pull Request Process

1. Open an issue first for substantial features or API changes so the design can be discussed before implementation.
2. Create a topic branch from `main` with clear, focused commits.
3. Ensure all builds, tests, formatting checks, and package smoke tests pass locally.
4. Open a pull request against `main` describing what changed, why, and how it was verified.
