# Shmuelie.MSBuild MSIX Packaging for JetBrains Rider

JetBrains Rider / IntelliJ Platform plugin providing XML schema IntelliSense, MSBuild property/item completions and inspections, and File/Live Templates for [`Shmuelie.MSBuild.MsixPackaging`](https://www.nuget.org/packages/Shmuelie.MSBuild.MsixPackaging) projects (`*.msbuildproj`, `Package.base.appxmanifest`, and `AppxFragment.xml`).

## Features

- **MSIX Packaging Properties Dialog**: 7-category Properties UI matching Visual Studio's Property Page (`Package Identity`, `Publishing`, `Deployment`, `Signing`, `Bundle`, `Distribution`, `Resources`) with automatic `.msbuildproj` (`ProjectFile`) vs `.msbuildproj.user` (`UserFile`) persistence, plus a **References & Content** editor for `<ProjectReference LayoutDir="..." />` and `<MsixContent PackagePath="..." />`.
- **Solution Explorer MSBuild Actions**: Context-menu actions for `Build MSIX`, `Deploy`, `Register Layout`, `Install MSIX`, `Uninstall MSIX`, `Launch Packaged App`, `Build Multi-Arch Bundle`, and `Clean Layout` running in Rider's Run tool window.
- **Run/Debug Configuration (`MSIX Packaging (Deploy & Launch)`)**: Deploys the MSIX layout (`Deploy`) and launches the packaged application (`LaunchMsix`) honoring `MsixDeployMode` and `MsixLaunchApplicationId`.
- **Automatic XML Schema Mapping (`MsixStandardResourceProvider` + `MsixXmlSchemaProvider`)**: Maps `AppxFragment.xml`, `Package.base.appxmanifest`, and `*.msbuildproj` to the canonical XSD schemas from `#36`.
- **MSBuild Completions & Inspections**: Completes `Msix*` properties, enum/boolean values, `ProjectReference` metadata (`LayoutDir`, `PublishTarget`, `SelfContained`, `PublishAot`, etc.), and `MsixContent` (`PackagePath`), and flags invalid values inline.
- **File & Live Templates**: Includes File Templates (`MSIX Packaging Project`, `MSIX Base AppxManifest`, `MSIX AppxFragment`) and Live Templates (`msixproj`, `appxfrag`, `appxfrag-structured`, `msixref`, `msixcontent`).

## Building Locally

Requires JDK 21 and Gradle 8.12+:

```bash
cd ide/rider
gradle test buildPlugin
```
