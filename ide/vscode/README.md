# Shmuelie.MSBuild MSIX Packaging for Visual Studio Code

Provides XML schema IntelliSense, hover documentation, inline validation, and scaffolding snippets for [`Shmuelie.MSBuild.MsixPackaging`](https://www.nuget.org/packages/Shmuelie.MSBuild.MsixPackaging) projects (`*.msbuildproj`, `Package.base.appxmanifest`, and `AppxFragment.xml`).

## Features

- **MSIX Packaging Properties Editor**: Categorized Webview editor matching all seven Visual Studio Property Page categories (**Package Identity**, **Publishing**, **Deployment**, **Signing**, **Bundle**, **Distribution**, **Resources**) with automatic `.msbuildproj` vs `.msbuildproj.user` persistence and visual management of `<ProjectReference LayoutDir="..." />` and `<MsixContent PackagePath="..." />` items.
- **Task Provider, Explorer Actions & Problem Matcher**: Auto-contributed VS Code tasks and context-menu commands for `Build MSIX`, `Deploy`, `Register Layout`, `Install MSIX`, `Uninstall MSIX`, `Launch Packaged App`, `Build Multi-Arch Bundle`, and `Clean Layout`, plus the `$msix-msbuild` Problem Matcher surfacing `SHMX*` diagnostics in the Problems panel.
- **Deploy & Debug Integration**: `msixPackaging` debug configuration provider and launch snippets deploying the layout and launching/attaching to packaged apps with package identity.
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
