# Shmuelie.MSBuild.Compression

MSBuild tasks for creating and extracting archives (`Zip`, `Tar`, `GZip`, `BZip2`, `LZMA`, `PPMd`) powered by SharpCompress.

## Installation

```xml
<ItemGroup>
  <PackageReference Include="Shmuelie.MSBuild.Compression" Version="1.0.0" PrivateAssets="all" />
</ItemGroup>
```

## Tasks

### `ArchiveDirectory`

Creates a Zip or Tar archive from the contents of a directory.

```xml
<Target Name="ArchiveOutput" AfterTargets="Build">
  <ArchiveDirectory
      SourceDirectory="$(OutputPath)"
      DestinationFile="$(BaseOutputPath)output.tar.gz"
      ArchiveFormat="Tar"
      CompressionFormat="GZip"
      Overwrite="true" />
</Target>
```

### `ArchiveFile`

Creates a GZip archive from a single file.

```xml
<Target Name="CompressArtifact" AfterTargets="Build">
  <ArchiveFile
      SourceFile="$(TargetPath)"
      DestinationFile="$(TargetPath).gz"
      CompressionLevel="BestCompression"
      Overwrite="true" />
</Target>
```

### `ExtractArchive`

Extracts one or more archive files into a destination folder with ZipSlip path-traversal protection and optional incremental skipping.

```xml
<Target Name="UnpackArchive" BeforeTargets="Build">
  <ExtractArchive
      SourceFiles="payload.tar.gz"
      DestinationFolder="$(IntermediateOutputPath)unpacked"
      SkipUnchangedFiles="true"
      OverwriteReadOnlyFiles="true" />
</Target>
```

## License

Licensed under the [MIT License](https://github.com/shmuelie/Shmuelie.MSBuild/blob/main/LICENSE).