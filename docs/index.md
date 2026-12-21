# Shmuelie.MSBuild

Reusable MSBuild tasks and SDKs for **archive compression and extraction**, **NuGet package publishing**, and **multi-app MSIX packaging**.

## Packages

- [`Shmuelie.MSBuild.Compression`](articles/compression.md) — `ArchiveDirectory`, `ArchiveFile`, and `ExtractArchive` tasks powered by SharpCompress.
- [`Shmuelie.MSBuild.Publish`](articles/publish.md) — `NugetPublish` task powered by `NuGet.Commands` for pushing `.nupkg` artifacts to local folders or remote feeds.
- [`Shmuelie.MSBuild.MsixPackaging`](articles/msix-packaging.md) — Reusable MSBuild SDK for packaging multiple .NET projects into a sideloadable MSIX or multi-architecture `.msixbundle` via per-project `AppxFragment.xml` manifest merging.

## Quick Links

- [Getting Started](articles/getting-started.md) — Install and configure the packages in SDK-style .NET projects.
- [API Reference](api/index.md) — Full XML-documented .NET task reference.
- [Changelog](changelog.md) — Release history and notable changes.
