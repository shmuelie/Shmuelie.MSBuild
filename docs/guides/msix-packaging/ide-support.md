---
title: IDE Support, Schemas & Templates
description: Use Shmuelie.MSBuild.MsixPackaging with Visual Studio, VS Code, JetBrains Rider, Zed, Neovim, canonical XSD schemas, and dotnet new templates.
---

# IDE Support, Schemas & Templates

`Shmuelie.MSBuild.MsixPackaging` ships canonical XML schemas, metadata, diagnostic source-line mapping, `dotnet new` templates, and first-party IDE integrations under [`ide/`](https://github.com/shmuelie/Shmuelie.MSBuild/tree/main/ide) for Visual Studio, Visual Studio Code, JetBrains Rider, Zed, and Neovim.

## Canonical XSD Schemas & Metadata

Every IDE integration consumes the same canonical files packaged inside `Shmuelie.MSBuild.MsixPackaging` under `schemas/` and published on this documentation site:

| File | Published URL | Purpose |
| --- | --- | --- |
| `AppxFragment.xsd` | `https://shmuelie.github.io/Shmuelie.MSBuild/schemas/AppxFragment.xsd` | Schema for plain `<Application>` and structured `<AppxFragment>` files |
| `PackageBaseAppxManifest.xsd` | `https://shmuelie.github.io/Shmuelie.MSBuild/schemas/PackageBaseAppxManifest.xsd` | Template-aware schema for `Package.base.appxmanifest` (tolerates all four insertion markers and token placeholders) |
| `MsixPackaging.Project.xsd` | `https://shmuelie.github.io/Shmuelie.MSBuild/schemas/MsixPackaging.Project.xsd` | SDK-style `.msbuildproj` schema covering all `Msix*` properties and custom item metadata |
| `MsixPackaging.MSBuild.xsd` | `https://shmuelie.github.io/Shmuelie.MSBuild/schemas/MsixPackaging.MSBuild.xsd` | MSBuild 2003-namespace schema extension for Visual Studio XML Schema Catalog |
| `catalog.xml` | `https://shmuelie.github.io/Shmuelie.MSBuild/schemas/catalog.xml` | OASIS XML catalog for LemMinX and XML language servers |
| `msix-metadata.json` | `https://shmuelie.github.io/Shmuelie.MSBuild/schemas/msix-metadata.json` | Machine-readable definition of the seven property categories, `ProjectFile` vs `UserFile` persistence, item metadata, and targets |

### Fragment Diagnostic Source-Line Mapping

During `MergeAppxManifest`, `MergeAppxFragments` writes an intermediate source map (`$(IntermediateOutputPath)$(MsixFileName).manifest.sourcemap.txt`). `ValidateAppxManifest` consumes this map so `SHMX1001` through `SHMX1022` errors and warnings report the originating `AppxFragment.xml`, `Package.base.appxmanifest`, or `StoreManifest.xml` file and line number in every IDE Error List, Problems panel, or quickfix window.

## Project & Item Templates (`dotnet new`)

Install [`Shmuelie.MSBuild.MsixPackaging.Templates`](https://www.nuget.org/packages/Shmuelie.MSBuild.MsixPackaging.Templates) to scaffold valid packaging files from the CLI, Visual Studio, or JetBrains Rider:

```powershell
dotnet new install Shmuelie.MSBuild.MsixPackaging.Templates

# Create an MSIX packaging project and Package.base.appxmanifest
dotnet new msixpkg -n MyAppPackage --publisher "CN=Contoso"

# Add a base manifest template with all four insertion markers
dotnet new msixmanifest --publisher "CN=Contoso"

# Add a plain or structured AppxFragment.xml to an app project
dotnet new appxfragment --app-id MyApp --executable "MyApp\MyApp.exe"
dotnet new appxfragment --app-id MyApp --executable "MyApp\MyApp.exe" --structured
```

## Visual Studio

Install **[Shmuelie.MSBuild MSIX Packaging](https://marketplace.visualstudio.com/items?itemName=shmuelie.Shmuelie-MSBuild-MsixPackaging-VisualStudio)** from the Visual Studio Marketplace (or search for **Shmuelie.MSBuild MSIX Packaging** under **Extensions -> Manage Extensions** in Visual Studio 2022+).

Built-in SDK support plus the Visual Studio VSIX under [`ide/vs`](https://github.com/shmuelie/Shmuelie.MSBuild/tree/main/ide/vs) provides:

- **Project Property Page**: All seven categories (**Package Identity**, **Publishing**, **Deployment**, **Signing**, **Bundle**, **Distribution**, **Resources**) registered automatically by `Sdk.props`, with per-user settings persisted in `<Project>.msbuildproj.user`.
- **CPS Item Properties**: `ProjectReference` (`LayoutDir`, `PublishTarget`, `SelfContained`, `PublishAot`, `RuntimeIdentifier`, and related overrides) and `MsixContent` (`PackagePath`) editable directly in the Solution Explorer Properties window (F4).
- **XML Schema Catalog & Templates VSIX**: Registers `AppxFragment.xsd`, `PackageBaseAppxManifest.xsd`, `MsixPackaging.Project.xsd`, and `MsixPackaging.MSBuild.xsd`, embeds `Shmuelie.MSBuild.MsixPackaging.Templates`, and contributes Solution Explorer lifecycle actions and multi-app F5 launch profile helpers.

## Visual Studio Code

Install **[Shmuelie.MSBuild MSIX Packaging](https://marketplace.visualstudio.com/items?itemName=shmuelie.shmuelie-msix-packaging)** from the Visual Studio Marketplace or from the command line:

```powershell
code --install-extension shmuelie.shmuelie-msix-packaging
```

The VS Code extension under [`ide/vscode`](https://github.com/shmuelie/Shmuelie.MSBuild/tree/main/ide/vscode) provides:

- **MSIX Packaging Properties Editor**: Categorized Webview editor matching all seven Visual Studio categories, preserving `.msbuildproj` vs `.msbuildproj.user` persistence, and visually managing `<ProjectReference LayoutDir="..." />` and `<MsixContent PackagePath="..." />` items.
- **Task Provider, Explorer Actions & Problem Matcher**: Contributes tasks and context-menu commands for `Build`, `Deploy`, `RegisterMsixLayout`, `InstallMsix`, `UninstallMsix`, `LaunchMsix`, `BundleMsix`, and `Clean`, with `$msix-msbuild` Problem Matcher diagnostics.
- **Deploy & Debug Integration**: `msixPackaging` debug configuration provider and launch snippets for layout deployment and packaged app debugging.
- **IntelliSense, XSD Auto-Registration & Snippets**: Native completions, hover docs, inline diagnostics, automatic `redhat.vscode-xml` `xml.fileAssociations` and `xml.catalogs` setup, and XML snippets (`msixproj`, `msixmanifest`, `appxfrag`, `appxfrag-structured`, `msixref`, `msixcontent`).

## JetBrains Rider

The Rider plugin under [`ide/rider`](https://github.com/shmuelie/Shmuelie.MSBuild/tree/main/ide/rider) provides:

- **MSIX Packaging Properties Dialog**: Seven-category properties editor with `.msbuildproj` vs `.msbuildproj.user` persistence plus a **References & Content** table editor.
- **Solution Explorer Actions & Run Configuration**: Context-menu actions for all eight MSBuild lifecycle targets and a dedicated **MSIX Packaging (Deploy & Launch)** Run/Debug configuration.
- **XML Schema Provider, Completions, Inspections & Templates**: Automatic XSD registration (`StandardResourceProvider` and `XmlSchemaProvider`), `Msix*` property completions and value inspections, plus File Templates and Live Templates.

## Zed

The Zed extension under [`ide/zed`](https://github.com/shmuelie/Shmuelie.MSBuild/tree/main/ide/zed) provides:

- **LemMinX Schema Associations**: Automatically configures `lemminx` (`xml-language-server`) with `catalog.xml` and `xml.fileAssociations` for `AppxFragment.xml`, `Package.base.appxmanifest`, and `*.msbuildproj`.
- **Lifecycle Tasks & DAP Debugging**: Copy `ide/zed/tasks.json` into `.zed/tasks.json` and `ide/zed/debug.json` into `.zed/debug.json` for MSBuild targets and `netcoredbg` deploy-and-attach workflows.
- **XML Snippets**: Copy `ide/zed/snippets/xml.json` into Zed's snippets directory for `msixproj`, `msixmanifest`, `appxfrag`, `appxfrag-structured`, `msixref`, and `msixcontent`.

> [!NOTE]
> Zed does not support Webview custom editors, so MSIX property authoring in Zed relies on LemMinX schema-validated XML editing.

## Neovim

The Neovim plugin under [`ide/neovim`](https://github.com/shmuelie/Shmuelie.MSBuild/tree/main/ide/neovim) provides:

- **LemMinX Setup & Filetypes**: Registers `*.msbuildproj`, `*.msbuildproj.user`, and `*.appxmanifest` as `xml` and configures `lemminx` (`vim.lsp.config` and `nvim-lspconfig`) with the canonical XSDs.
- **Commands, Quickfix Diagnostics & Property Picker**: Exposes `:MsixProperties`, `:MsixBuild`, `:MsixDeploy`, `:MsixRegisterLayout`, `:MsixInstall`, `:MsixUninstall`, `:MsixLaunch`, `:MsixBundle`, `:MsixClean`, `overseer.nvim` templates, and `SHMX*` quickfix + `vim.diagnostic` parsing.
- **DAP & Snippets**: Includes `nvim-dap` deploy-and-attach helpers (`msix_packaging.dap`) and VS Code-format snippets compatible with `LuaSnip` and native `vim.snippet` (`:MsixSnippet`).

Install with `lazy.nvim`:

```lua
{
  "shmuelie/Shmuelie.MSBuild",
  subdir = "ide/neovim",
  ft = { "xml" },
  opts = {},
}
```
