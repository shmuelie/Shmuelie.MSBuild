# MSIX Packaging SDK (`Shmuelie.MSBuild.MsixPackaging`)

`Shmuelie.MSBuild.MsixPackaging` is a reusable MSBuild SDK that packages multiple .NET projects into a single sideloadable `.msix` or multi-architecture `.msixbundle` using per-project `AppxFragment.xml` manifest merging.

## Pipeline

- **Single package (default)**: `PublishToLayout` -> `MergeAppxManifest` -> `ValidateAppxManifest` -> `CopyMsixAssets` -> `GenerateResourceIndex` -> `PackMsix` -> optional `GenerateMsixSymbolPackage`, `SignMsix`, `GenerateMsixAppInstaller`.
- **Bundle mode (`MsixBundleEnabled=true`)**: Per-architecture pack across `MsixBundlePlatforms` (for example `x64|x86|arm64`) -> `makeappx bundle` -> optional symbol, signing, App Installer, and `CreateMsixUpload` (`.msixupload`).
- **Dev-loop layout mode (`MsixDeployOnBuild=true`, `MsixDeployMode=layout`)**: Registers the unpacked layout via `Add-AppxPackage -Register` without packing or signing.

## Example

```xml
<Project Sdk="Shmuelie.MSBuild.MsixPackaging/1.0.0">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <MsixFileName>MyAppBundle</MsixFileName>
    <MsixPackageVersion>1.0.0.0</MsixPackageVersion>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\App1\App1.csproj" LayoutDir="App1" />
    <ProjectReference Include="..\App2\App2.csproj" LayoutDir="App2" />
    <MsixContent Include="config.json" PackagePath="Assets\config.json" />
  </ItemGroup>
</Project>
```

See the package [README](https://github.com/shmuelie/Shmuelie.MSBuild/blob/main/src/Shmuelie.MSBuild.MsixPackaging/README.md) and [`samples/MsixPackaging`](https://github.com/shmuelie/Shmuelie.MSBuild/tree/main/samples/MsixPackaging) for the full property reference, multi-section fragment syntax, signing options, and multi-app example.
