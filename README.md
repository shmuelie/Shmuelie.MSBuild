# Shmuelie.MSBuild

Reusable MSBuild tasks and SDKs for archive compression/extraction, NuGet package publishing, and multi-app MSIX packaging.

## Packages

| Package | Description |
| --- | --- |
| [`Shmuelie.MSBuild.Compression`](src/Shmuelie.MSBuild.Compression/README.md) | MSBuild tasks for creating and extracting archives (`ArchiveDirectory`, `ArchiveFile`, `ExtractArchive`). |
| [`Shmuelie.MSBuild.Publish`](src/Shmuelie.MSBuild.Publish/README.md) | MSBuild task for publishing NuGet packages (`NugetPublish`). |

## Building and Testing

```powershell
dotnet build Shmuelie.MSBuild.slnx -c Release
dotnet test --solution Shmuelie.MSBuild.slnx -c Release --no-build
dotnet format Shmuelie.MSBuild.slnx --verify-no-changes --no-restore
dotnet pack Shmuelie.MSBuild.slnx -c Release --no-build
```

## License

This repository is licensed under the [MIT License](LICENSE).
