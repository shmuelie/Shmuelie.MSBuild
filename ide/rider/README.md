# Shmuelie.MSBuild MSIX Packaging for JetBrains Rider

JetBrains Rider / IntelliJ Platform plugin providing XML schema IntelliSense, MSBuild property/item completions and inspections, and File/Live Templates for [`Shmuelie.MSBuild.MsixPackaging`](https://www.nuget.org/packages/Shmuelie.MSBuild.MsixPackaging) projects (`*.msbuildproj`, `Package.base.appxmanifest`, and `AppxFragment.xml`).

## Features

- **Automatic XML Schema Mapping (`MsixStandardResourceProvider` + `MsixXmlSchemaProvider`)**: Maps `AppxFragment.xml`, `Package.base.appxmanifest`, and `*.msbuildproj` to the canonical XSD schemas from `#36`.
- **MSBuild Completions & Inspections**: Completes `Msix*` properties, enum/boolean values, `ProjectReference` metadata (`LayoutDir`, `PublishTarget`, `SelfContained`, `PublishAot`, etc.), and `MsixContent` (`PackagePath`), and flags invalid values inline.
- **File & Live Templates**: Includes File Templates (`MSIX Packaging Project`, `MSIX Base AppxManifest`, `MSIX AppxFragment`) and Live Templates (`msixproj`, `appxfrag`, `appxfrag-structured`, `msixref`, `msixcontent`).

## Building Locally

Requires JDK 21 and Gradle 8.12+:

```bash
cd ide/rider
gradle test buildPlugin
```
