---
_layout: landing
title: Shmuelie.MSBuild
description: Reusable MSBuild tasks and SDKs for archive compression and extraction, NuGet package publishing, and multi-app MSIX packaging.
---

# Shmuelie.MSBuild

Reusable MSBuild tasks and SDKs for **archive compression and extraction**, **NuGet package publishing**, and **multi-app MSIX packaging**.

## Packages

- [`Shmuelie.MSBuild.Compression`](guides/compression.md) — `ArchiveDirectory`, `ArchiveFile`, and `ExtractArchive` tasks powered by SharpCompress.
- [`Shmuelie.MSBuild.Publish`](guides/publish.md) — `NugetPublish` task powered by `NuGet.Commands` for pushing `.nupkg` artifacts to local folders or remote feeds.
- [`Shmuelie.MSBuild.MsixPackaging`](guides/msix-packaging.md) — Reusable MSBuild SDK for packaging multiple .NET projects into a sideloadable MSIX or multi-architecture `.msixbundle` via per-project `AppxFragment.xml` manifest merging.

## Quick Links

- [Getting Started](guides/getting-started.md) — Install and configure the packages in SDK-style .NET projects.
- [API Reference](api/index.md) — Full XML-documented .NET task reference.
- [Changelog](../CHANGELOG.md) — Release history and notable changes.
