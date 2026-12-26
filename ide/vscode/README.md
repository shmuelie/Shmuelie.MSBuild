# Shmuelie.MSBuild MSIX Packaging for Visual Studio Code

Provides XML schema IntelliSense, hover documentation, inline validation, and scaffolding snippets for [`Shmuelie.MSBuild.MsixPackaging`](https://www.nuget.org/packages/Shmuelie.MSBuild.MsixPackaging) projects (`*.msbuildproj`, `Package.base.appxmanifest`, and `AppxFragment.xml`).

## Features

- **Native IntelliSense & Hover Docs**: Completions, hover documentation, and inline diagnostics for `Msix*` properties, `ProjectReference` metadata (`LayoutDir`, `PublishTarget`, `SelfContained`, `PublishAot`, etc.), `MsixContent` (`PackagePath`), `MsixManifestToken`, `MsixFrameworkPackage`, `MsixFrameworkDependency`, and `MsixWinRtServer`.
- **Automatic XSD Schema Associations**: Automatically registers bundled `AppxFragment.xsd`, `PackageBaseAppxManifest.xsd`, `MsixPackaging.Project.xsd`, and `catalog.xml` with `redhat.vscode-xml` (LemMinX) when installed.
- **Snippets**: Quick XML snippets for scaffolding a `.msbuildproj` (`msixproj`), `Package.base.appxmanifest` with all four insertion markers (`msixmanifest`), plain `AppxFragment.xml` (`appxfrag`), structured `<AppxFragment>` (`appxfrag-structured`), `ProjectReference` (`msixref`), and `MsixContent` (`msixcontent`).

## Standalone `redhat.vscode-xml` Configuration

If you prefer configuring `redhat.vscode-xml` manually without auto-registration, disable `msixPackaging.autoConfigureXmlExtension` and add the following to `settings.json` (pointing to the `schemas/` folder in the `Shmuelie.MSBuild.MsixPackaging` NuGet package or repository):

```json
{
  "xml.fileAssociations": [
    {
      "pattern": "**/AppxFragment.xml",
      "systemId": "https://shmuelie.github.io/Shmuelie.MSBuild/schemas/AppxFragment.xsd"
    },
    {
      "pattern": "**/Package.base.appxmanifest",
      "systemId": "https://shmuelie.github.io/Shmuelie.MSBuild/schemas/PackageBaseAppxManifest.xsd"
    },
    {
      "pattern": "**/*.msbuildproj",
      "systemId": "https://shmuelie.github.io/Shmuelie.MSBuild/schemas/MsixPackaging.Project.xsd"
    }
  ]
}
```
