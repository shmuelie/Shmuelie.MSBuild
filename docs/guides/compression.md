---
title: Compression Tasks
description: Use Shmuelie.MSBuild.Compression tasks (ArchiveDirectory, ArchiveFile, and ExtractArchive) powered by SharpCompress in MSBuild.
---

# Compression Tasks (`Shmuelie.MSBuild.Compression`)

`Shmuelie.MSBuild.Compression` provides three MSBuild tasks powered by SharpCompress:

- `ArchiveDirectory` — compresses an entire directory into a `Zip` or `Tar` archive (`None`, `GZip`, `BZip2`, `Deflate`, `LZMA`, `PPMd`).
- `ArchiveFile` — compresses a single file into a GZip (`.gz`) archive with configurable compression level.
- `ExtractArchive` — extracts one or more archives into a destination directory with path-traversal (ZipSlip) validation, incremental `SkipUnchangedFiles`, and `OverwriteReadOnlyFiles`.

## Example

```xml
<Target Name="PackageArtifacts" AfterTargets="Build">
  <ArchiveDirectory
      SourceDirectory="$(OutputPath)"
      DestinationFile="$(BaseOutputPath)release.tar.gz"
      ArchiveFormat="Tar"
      CompressionFormat="GZip"
      Overwrite="true" />

  <ArchiveFile
      SourceFile="$(TargetPath)"
      DestinationFile="$(TargetPath).gz"
      CompressionLevel="BestCompression"
      Overwrite="true" />

  <ExtractArchive
      SourceFiles="$(BaseOutputPath)release.tar.gz"
      DestinationFolder="$(IntermediateOutputPath)verified"
      SkipUnchangedFiles="true" />
</Target>
```
