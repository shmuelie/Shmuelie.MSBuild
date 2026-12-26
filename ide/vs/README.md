# Shmuelie.MSBuild MSIX Packaging for Visual Studio

Visual Studio extension (`.vsix`) providing XML Schema Catalog IntelliSense and project/item templates for [`Shmuelie.MSBuild.MsixPackaging`](https://www.nuget.org/packages/Shmuelie.MSBuild.MsixPackaging) projects in Visual Studio 2022 and later (x64 & ARM64).

## Features

- **XML Schema Catalog Integration (`MsixPackaging.pkgdef` + `Schemas/Catalog.xml`)**: Automatically registers `AppxFragment.xsd`, `PackageBaseAppxManifest.xsd`, `MsixPackaging.Project.xsd`, and `MsixPackaging.MSBuild.xsd` in Visual Studio's XML Editor for hover docs, completions, and inline XSD validation.
- **New Project & Add New Item Templates**: Embeds `Shmuelie.MSBuild.MsixPackaging.Templates.nupkg` via `Microsoft.VisualStudio.TemplateEngine`, surfacing `msixpkg` (`.msbuildproj` + `Package.base.appxmanifest`), `msixmanifest`, and `appxfragment` directly in Visual Studio's template dialogs.

## Building Locally

```powershell
dotnet pack ../../src/Shmuelie.MSBuild.MsixPackaging.Templates/Shmuelie.MSBuild.MsixPackaging.Templates.csproj -c Release
pwsh -File ./Build-Vsix.ps1 -Configuration Release
pwsh -File ./Test-Vsix.ps1 -VsixPath ./artifacts/Shmuelie.MSBuild.MsixPackaging.1.1.0.vsix
```
