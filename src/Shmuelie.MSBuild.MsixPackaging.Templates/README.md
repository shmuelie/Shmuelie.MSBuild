# Shmuelie.MSBuild.MsixPackaging.Templates

`dotnet new`, Visual Studio, and JetBrains Rider project and item templates for [`Shmuelie.MSBuild.MsixPackaging`](https://www.nuget.org/packages/Shmuelie.MSBuild.MsixPackaging).

## Install

```powershell
dotnet new install Shmuelie.MSBuild.MsixPackaging.Templates
```

## Included Templates

| Short name | Type | Description |
| --- | --- | --- |
| `msixpkg` | Project | Creates a `Shmuelie.MSBuild.MsixPackaging` `.msbuildproj` packaging project and `Package.base.appxmanifest` with all four fragment insertion markers. |
| `msixmanifest` | Item | Creates a `Package.base.appxmanifest` template with `Applications`, `Capabilities`, `Extensions`, and `Dependencies` markers. |
| `appxfragment` | Item | Creates a per-project `AppxFragment.xml` (plain `<Application>` or structured `<AppxFragment>` via `--structured`). |

## Examples

```powershell
# Scaffold a new MSIX packaging project
dotnet new msixpkg -n MyAppPackage --publisher "CN=Contoso"

# Add a base manifest template
dotnet new msixmanifest --publisher "CN=Contoso"

# Add a per-project AppxFragment.xml (plain or structured)
dotnet new appxfragment --app-id MyApp --executable "MyApp\MyApp.exe"
dotnet new appxfragment --app-id MyApp --executable "MyApp\MyApp.exe" --structured
```
