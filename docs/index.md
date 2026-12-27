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
- [`Shmuelie.MSBuild.MsixPackaging.Templates`](guides/msix-packaging/ide-support.md#project--item-templates-dotnet-new) — `dotnet new` project and item templates (`msixpkg`, `msixmanifest`, `appxfragment`).

## IDE Extensions

- [Visual Studio Extension (Visual Studio Marketplace)](https://marketplace.visualstudio.com/items?itemName=shmuelie.Shmuelie-MSBuild-MsixPackaging-VisualStudio) — XML Schema Catalog IntelliSense, CPS item properties, Solution Explorer actions, and templates for Visual Studio 2022+.
- [Visual Studio Code Extension (Visual Studio Marketplace)](https://marketplace.visualstudio.com/items?itemName=shmuelie.shmuelie-msix-packaging) — Categorized Properties UI, tasks, deploy/debug support, IntelliSense, and XSD auto-registration.
- [All IDE Integrations (Rider, Zed, Neovim)](guides/msix-packaging/ide-support.md) — Complete IDE setup and canonical XSD schema reference.

## Quick Links

- [Getting Started](guides/getting-started.md) — Install and configure the packages in SDK-style .NET projects.
- [API Reference](api/index.md) — Full XML-documented .NET task reference.
- [Changelog](../CHANGELOG.md) — Release history and notable changes.
