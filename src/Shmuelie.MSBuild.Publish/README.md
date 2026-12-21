# Shmuelie.MSBuild.Publish

MSBuild task for publishing NuGet packages to local folders or remote NuGet feeds.

## Installation

```xml
<ItemGroup>
  <PackageReference Include="Shmuelie.MSBuild.Publish" Version="1.0.0" PrivateAssets="all" />
</ItemGroup>
```

## Usage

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

## License

Licensed under the [MIT License](https://github.com/shmuelie/Shmuelie.MSBuild/blob/main/LICENSE).