# Shmuelie.MSBuild MSIX Packaging for Neovim

Provides LemMinX (`lemminx`) XML schema associations, filetype registration, and VS Code-format snippets (`LuaSnip` / `vim.snippet`) for [`Shmuelie.MSBuild.MsixPackaging`](https://www.nuget.org/packages/Shmuelie.MSBuild.MsixPackaging) projects (`*.msbuildproj`, `Package.base.appxmanifest`, and `AppxFragment.xml`).

## Setup (`lazy.nvim`)

```lua
{
  "shmuelie/Shmuelie.MSBuild",
  subdir = "ide/neovim",
  ft = { "xml" },
  opts = {
    -- Optional: override local schema path (auto-detects local repo / NuGet cache or falls back to canonical URLs)
    -- schema_dir = vim.fn.expand("~/.nuget/packages/shmuelie.msbuild.msixpackaging/1.1.0/schemas"),
  },
}
```

## Features

- **Interactive Property Editor (`:MsixProperties`)**: Inspect and edit categorized `Msix*` properties via `vim.ui.select`/`vim.ui.input` while respecting `.msbuildproj` (`ProjectFile`) vs `.msbuildproj.user` (`UserFile`) persistence.
- **MSIX Lifecycle Commands & `overseer.nvim`**: `:MsixBuild`, `:MsixDeploy`, `:MsixRegisterLayout`, `:MsixInstall`, `:MsixUninstall`, `:MsixLaunch`, `:MsixBundle`, and `:MsixClean` with `errorformat` quickfix + `vim.diagnostic` parsing for `SHMX*` errors.
- **`nvim-dap` Integration (`msix_packaging.dap`)**: Helpers to run `Deploy;LaunchMsix` before attaching `netcoredbg`/`coreclr` to a packaged app.
- **Automatic Filetype Detection**: Registers `*.msbuildproj`, `*.msbuildproj.user`, and `*.appxmanifest` as `xml` so LemMinX attaches immediately.
- **LemMinX Schema Associations**: Configures `xml.fileAssociations` and `xml.catalogs` for `AppxFragment.xml`, `Package.base.appxmanifest`, and `*.msbuildproj` (supports both Neovim 0.11 `vim.lsp.config` and `nvim-lspconfig`).
- **Snippets**: Compatible with `LuaSnip` (`from_vscode`) and native Neovim 0.10+ `:MsixSnippet <prefix>` (`msixproj`, `msixmanifest`, `appxfrag`, `appxfrag-structured`, `msixref`, `msixcontent`).
