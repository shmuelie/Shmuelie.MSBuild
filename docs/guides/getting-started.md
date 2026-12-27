---
title: Getting Started
description: Install and configure Shmuelie.MSBuild task packages and SDKs in SDK-style .NET projects.
---

# Getting Started

All `Shmuelie.MSBuild` packages are development dependencies (`DevelopmentDependency=true`) designed for SDK-style .NET projects.

## Task Packages

Reference task packages with `PrivateAssets="all"` so they do not flow to downstream library consumers:

```xml
<ItemGroup>
  <PackageReference Include="Shmuelie.MSBuild.Compression" Version="1.2.0" PrivateAssets="all" />
  <PackageReference Include="Shmuelie.MSBuild.Publish" Version="1.2.0" PrivateAssets="all" />
</ItemGroup>
```

Each task package ships both `build/` and `buildTransitive/` targets along with self-contained task dependencies under `tasks/net10.0/`.

## MSIX Packaging SDK

For multi-app MSIX packaging, declare `Shmuelie.MSBuild.MsixPackaging` as the project SDK:

```xml
<Project Sdk="Shmuelie.MSBuild.MsixPackaging/1.2.0">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <MsixFileName>MyAppBundle</MsixFileName>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\App1\App1.csproj" LayoutDir="App1" />
    <ProjectReference Include="..\App2\App2.csproj" LayoutDir="App2" />
  </ItemGroup>
</Project>
```

See the individual package guides for complete task parameters, IDE extensions, and target pipelines:

- [Compression Tasks](compression.md)
- [NuGet Publish Task](publish.md)
- [MSIX Packaging SDK](msix-packaging.md)
- [IDE Support, Visual Studio & VS Code Extensions](msix-packaging/ide-support.md)
