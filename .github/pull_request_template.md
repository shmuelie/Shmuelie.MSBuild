## Summary

<!-- Briefly describe what this change does and why. -->

## Changes

-

## Validation

- [ ] `dotnet build Shmuelie.MSBuild.slnx -c Release`
- [ ] `dotnet test --solution Shmuelie.MSBuild.slnx -c Release --no-build`
- [ ] `dotnet format Shmuelie.MSBuild.slnx --verify-no-changes --no-restore`
- [ ] `./eng/package/Test-Packages.ps1 -Configuration Release` (when packaging or targets change)
