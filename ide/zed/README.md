# Shmuelie.MSBuild MSIX Packaging for Zed

Provides LemMinX (`xml-language-server`) XSD schema associations and XML snippets for [`Shmuelie.MSBuild.MsixPackaging`](https://www.nuget.org/packages/Shmuelie.MSBuild.MsixPackaging) projects (`*.msbuildproj`, `Package.base.appxmanifest`, and `AppxFragment.xml`).

## Features

- **Automatic LemMinX Schema Associations**: Maps `AppxFragment.xml`, `Package.base.appxmanifest`, and `*.msbuildproj` to the canonical XSD schemas and XML catalog from `Shmuelie.MSBuild.MsixPackaging`.
- **MSIX Lifecycle Tasks (`tasks.json`)**: Copy `tasks.json` into `.zed/tasks.json` for one-step `Build MSIX`, `Deploy`, `Register Layout`, `Install MSIX`, `Uninstall MSIX`, `Launch Packaged App`, `Build Multi-Arch Bundle`, and `Clean Layout` tasks with clickable `SHMX*` / MSBuild diagnostic links.
- **DAP Deploy & Debug (`debug.json`)**: Copy `debug.json` into `.zed/debug.json` to run `Deploy;LaunchMsix` before attaching `netcoredbg` to a packaged app with package identity.
- **Snippets (`snippets/xml.json`)**: Copy or link `snippets/xml.json` into Zed's snippets directory (`~/.config/zed/snippets/xml.json` on Linux/macOS or `%APPDATA%\Zed\snippets\xml.json` on Windows) for `msixproj`, `msixmanifest`, `appxfrag`, `appxfrag-structured`, `msixref`, and `msixcontent`.

> Note: Zed does not support Webview custom editors; MSIX property editing uses LemMinX schema-validated XML editing.

## Manual `.zed/settings.json` Configuration

If you configure LemMinX manually without installing the dev extension:

```json
{
  "file_types": {
    "XML": ["*.msbuildproj", "*.appxmanifest"]
  },
  "lsp": {
    "lemminx": {
      "settings": {
        "xml": {
          "catalogs": [
            "https://shmuelie.github.io/Shmuelie.MSBuild/schemas/catalog.xml"
          ],
          "fileAssociations": [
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
      }
    }
  }
}
```
