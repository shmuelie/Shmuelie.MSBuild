# Shmuelie.MSBuild MSIX Packaging for Visual Studio

Visual Studio extension providing XML Schema Catalog IntelliSense, CPS item property schemas, Solution Explorer lifecycle commands, and `dotnet new` project/item templates for [`Shmuelie.MSBuild.MsixPackaging`](https://www.nuget.org/packages/Shmuelie.MSBuild.MsixPackaging) projects in Visual Studio 2022 and later (x64 and ARM64).

## Features

- **XML Schema Catalog IntelliSense**: Automatically registers `AppxFragment.xsd`, `PackageBaseAppxManifest.xsd`, `MsixPackaging.Project.xsd`, and `MsixPackaging.MSBuild.xsd` in Visual Studio's XML Editor for hover docs, completions, and inline XSD validation.
- **CPS Item Properties (`ProjectReference` and `MsixContent`)**: Exposes `LayoutDir`, per-project publish overrides (`SelfContained`, `PublishAot`, `RuntimeIdentifier`, `PublishTarget`), and `PackagePath` directly in Solution Explorer's Properties window (F4).
- **Solution Explorer Lifecycle Commands**: Adds an **MSIX Packaging** project context menu for `Register Layout`, `Install MSIX`, `Uninstall MSIX`, `Launch Packaged App`, `Build Multi-Arch Bundle`, `Clean Layout`, and packaged F5 `launchSettings.json` generation.
- **New Project and Add New Item Templates**: Embeds `Shmuelie.MSBuild.MsixPackaging.Templates` (`msixpkg`, `msixmanifest`, and `appxfragment`) directly in Visual Studio's template dialogs.

## Documentation and Source

- [MSIX Packaging SDK Documentation](https://shmuelie.github.io/Shmuelie.MSBuild/guides/msix-packaging.html)
- [IDE Support Guide](https://shmuelie.github.io/Shmuelie.MSBuild/guides/msix-packaging/ide-support.html)
- [Source Repository and Issue Tracker](https://github.com/shmuelie/Shmuelie.MSBuild)
