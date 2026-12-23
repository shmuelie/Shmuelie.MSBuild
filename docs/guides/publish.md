---
title: NuGet Publish Task
description: Push .nupkg and .snupkg packages to local folder feeds or remote NuGet v3 servers directly from MSBuild with Shmuelie.MSBuild.Publish.
---

# NuGet Publish Task (`Shmuelie.MSBuild.Publish`)

`Shmuelie.MSBuild.Publish` provides the `NugetPublish` task powered by `NuGet.Commands` for pushing `.nupkg` (and optional `.snupkg`) files to local folder feeds or remote NuGet v3 servers directly from MSBuild.

## Example

```xml
<Target Name="PushPackages" AfterTargets="Pack">
  <ItemGroup>
    <PackagesToPush Include="$(PackageOutputPath)$(PackageId).$(PackageVersion).nupkg" />
  </ItemGroup>

  <NugetPublish
      PackagePaths="@(PackagesToPush)"
      Source="https://api.nuget.org/v3/index.json"
      ApiKey="$(NuGetApiKey)"
      SkipDuplicate="true" />
</Target>
```

## Key Parameters

| Parameter | Required | Description |
| --- | --- | --- |
| `PackagePaths` | Yes | One or more `.nupkg` paths to push. |
| `Source` | No | Target NuGet feed URL or local folder path. |
| `ApiKey` | No | API key for authenticating to the package server. |
| `SymbolSource` / `SymbolApiKey` | No | Optional symbol server URL and API key. |
| `TimeoutSeconds` | No | Request timeout in seconds (default `300`). |
| `DisableBuffering` | No | Streams uploads without buffering in memory. |
| `NoSymbols` | No | Skips pushing `.snupkg` symbol packages. |
| `NoServiceEndpoint` | No | Avoids appending `api/v2/package` to the source URL. |
| `SkipDuplicate` | No | Treats HTTP 409 Conflict responses as warnings. |
| `AllowInsecureConnections` | No | Allows pushing over plain HTTP feeds (default `false`). |
