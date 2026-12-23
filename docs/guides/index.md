---
title: Guides
description: Overview of Shmuelie.MSBuild guides covering installation, archive compression tasks, NuGet publishing, and multi-app MSIX packaging.
---

# Guides

Explore how to install, configure, and use each `Shmuelie.MSBuild` package in SDK-style .NET projects.

## Getting Started

- [Getting Started](getting-started.md) — Install and configure `Shmuelie.MSBuild` task packages and SDKs.

## Task Packages

- [Compression Tasks (`Shmuelie.MSBuild.Compression`)](compression.md) — Compress directories and files or extract archives with ZipSlip protection.
- [NuGet Publish Task (`Shmuelie.MSBuild.Publish`)](publish.md) — Push `.nupkg` and `.snupkg` artifacts to local or remote NuGet feeds directly from MSBuild.

## MSIX Packaging SDK

- [MSIX Packaging SDK (`Shmuelie.MSBuild.MsixPackaging`)](msix-packaging.md) — Package multiple .NET apps into a single `.msix` or `.msixbundle` using `AppxFragment.xml` manifest merging.
  - [Fragments & Manifests](msix-packaging/fragments.md)
  - [Signing & Certificates](msix-packaging/signing.md)
  - [Bundles & Distribution](msix-packaging/bundling-distribution.md)
  - [Dev Loop & Visual Studio](msix-packaging/dev-loop.md)
  - [Properties, Items & Targets Reference](msix-packaging/reference.md)
