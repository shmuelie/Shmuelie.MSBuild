# Shmuelie.MSBuild MSIX Packaging for Zed

Provides LemMinX (`xml-language-server`) XSD schema associations and XML snippets for [`Shmuelie.MSBuild.MsixPackaging`](https://www.nuget.org/packages/Shmuelie.MSBuild.MsixPackaging) projects (`*.msbuildproj`, `Package.base.appxmanifest`, and `AppxFragment.xml`).

## Features

- **Automatic LemMinX Schema Associations**: Maps `AppxFragment.xml`, `Package.base.appxmanifest`, and `*.msbuildproj` to the canonical XSD schemas and XML catalog from `Shmuelie.MSBuild.MsixPackaging`.
- **Snippets (`snippets/xml.json`)**: Copy or link `snippets/xml.json` into Zed's snippets directory (`~/.config/zed/snippets/xml.json` on Linux/macOS or `%APPDATA%\Zed\snippets\xml.json` on Windows) for `msixproj`, `msixmanifest`, `appxfrag`, `appxfrag-structured`, `msixref`, and `msixcontent`.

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
