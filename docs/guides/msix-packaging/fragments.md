---
title: Fragments, Manifests, Assets & Resources
description: Merge per-project AppxFragment.xml files into Package.base.appxmanifest, validate manifest XML, stage assets, and generate resources.pri.
---

# Fragments, Manifests, Assets & Resources

`Shmuelie.MSBuild.MsixPackaging` builds the final `AppxManifest.xml` by merging per-project fragment files into a shared `Package.base.appxmanifest` template, stamping identity attributes, validating the merged XML, copying image and content assets, and optionally generating `resources.pri`.

## Insertion Markers

`MergeAppxFragments` supports four comment markers in `Package.base.appxmanifest`:

| Marker | Manifest Section | Required |
| --- | --- | --- |
| `<!-- APPX_FRAGMENTS_INSERTED_HERE -->` | `<Applications>` | Yes |
| `<!-- APPX_CAPABILITIES_INSERTED_HERE -->` | `<Capabilities>` | Optional |
| `<!-- APPX_EXTENSIONS_INSERTED_HERE -->` | `<Extensions>` | Optional |
| `<!-- APPX_DEPENDENCIES_INSERTED_HERE -->` | `<Dependencies>` | Optional |

Fragment files are discovered from every `ProjectReference` directory using `$(AppxFragmentFileName)` (default `AppxFragment.xml`) and merged in deterministic, case-insensitive alphabetical path order.

## Plain vs. Structured Fragments

### Plain fragment (Application only)

When an `AppxFragment.xml` file does not start with `<AppxFragment`, its entire contents are inserted into `<Applications>` at the primary marker:

```xml
<Application Id="SampleWpfApp"
             Executable="SampleWpfApp\SampleWpfApp.exe"
             EntryPoint="Windows.FullTrustApplication">
  <uap3:VisualElements DisplayName="Sample WPF App"
                       Description="WPF GUI sample"
                       Square150x150Logo="Images\SampleWpfApp.Square44x44Logo.png"
                       Square44x44Logo="Images\SampleWpfApp.Square44x44Logo.png"
                       BackgroundColor="transparent" />
</Application>
```

### Structured multi-section fragment

Wrap elements in `<AppxFragment>...</AppxFragment>` when a single project needs to contribute to multiple manifest sections:

```xml
<AppxFragment>
  <Application Id="SampleConsoleApp"
               Executable="SampleConsoleApp\SampleConsoleApp.exe"
               EntryPoint="Windows.FullTrustApplication">
    <uap3:VisualElements DisplayName="Sample Console App"
                         Description="CLI tool"
                         Square150x150Logo="Images\SampleConsoleApp.Square44x44Logo.png"
                         Square44x44Logo="Images\SampleConsoleApp.Square44x44Logo.png"
                         BackgroundColor="transparent" />
    <Extensions>
      <uap5:Extension Category="windows.appExecutionAlias">
        <uap5:AppExecutionAlias>
          <uap5:ExecutionAlias Alias="sample-cli.exe" />
        </uap5:AppExecutionAlias>
      </uap5:Extension>
    </Extensions>
  </Application>

  <Capability Name="webcam" />
  <rescap:Capability Name="broadFileSystemAccess" />
  <uap5:Extension Category="windows.appExtensionHost" />
  <PackageDependency Name="Microsoft.VCLibs.140.00.UWPDesktop" MinVersion="14.0.30704.0" Publisher="CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US" />
</AppxFragment>
```

Structured child elements are routed automatically by element name:

- `Application` -> `<Applications>` marker
- `Capability`, `rescap:Capability`, `DeviceCapability` -> `<Capabilities>` marker
- `Extension`, `uap:Extension`, `uap3:Extension`, `uap5:Extension`, `desktop:Extension` -> `<Extensions>` marker
- `TargetDeviceFamily`, `PackageDependency` -> `<Dependencies>` marker

> [!NOTE]
> Common MSIX XML namespace prefixes (`uap`, `uap3`, `uap5`, `desktop`, `desktop6`, `rescap`) are pre-declared while parsing structured fragments, so fragment files do not need redundant `xmlns:*` attributes as long as `Package.base.appxmanifest` declares those prefixes on `<Package>`.

## Version, Architecture Stamping & Token Substitution

- **`MsixPackageVersion`**: When set, must be a four-part numeric version (`Major.Minor.Build.Revision`, each `0..65535`). Replaces `Identity/@Version` in the merged manifest.
- **`MsixAutoDeriveVersion`**: Opt-in (`false` by default). When `true` and `MsixPackageVersion` is unset, derives a four-part version from MSBuild `<VersionPrefix>` / `<Version>` (for example `1.2.3-rc.1` -> `1.2.3.0`).
- **`MsixAutoIncrementRevision`**: Opt-in (`false` by default). Automatically increments the fourth version segment across builds using `MsixRevisionFilePath`.
- **`MsixTargetArchitecture`**: When set (for example `x64`, `x86`, `arm64`, or automatically per architecture during bundle builds), replaces `Identity/@ProcessorArchitecture`.
- **`MsixManifestToken`**: Replaces `$(Name)` and `$Name$` placeholders in the merged manifest:

```xml
<ItemGroup>
  <MsixManifestToken Include="DisplayName" Value="My App Suite" />
</ItemGroup>
```

## Manifest Validation

`ValidateAppxManifest` runs after `CopyMsixAssets` and emits structured `SHMX*` diagnostics with file and line numbers:

- `SHMX1001`–`SHMX1002`: Missing manifest file or malformed XML (DTD processing disabled).
- `SHMX1003`–`SHMX1005`: Required elements (`Identity`, `Properties/DisplayName`, `Properties/Logo`, `Dependencies/TargetDeviceFamily`, `Applications/Application`), required attributes, and four-part `Identity/@Version`.
- `SHMX1006`–`SHMX1009`: `Identity/@Name` format, X.500 `Identity/@Publisher` distinguished name syntax, `TargetDeviceFamily` `MinVersion <= MaxVersionTested`, and duplicate `Application/@Id`.
- `SHMX1010`–`SHMX1011`: Layout file existence checks (`MsixValidateLayoutFiles=true`) verifying every `Application/@Executable` and `*Logo` asset (including MRT-qualified variants such as `*.scale-200.png` and `scale-200\*.png`).
- `SHMX1020`: Windows SDK XSD schema validation (`MsixValidateSchema=auto|true|false`, defaulting to `auto` so Windows builds validate against installed Windows SDK `winrt\*.xsd` schemas while Linux builds skip gracefully).

## Assets & Content Files

`CopyMsixAssets` populates the staged layout from three sources:

1. **Package-level images**: `$(MsixPackageImagesDir)\*.png` (default `Images\*.png`) -> `MsixLayout\Images\`.
2. **Per-project images**: `<ProjectReferenceDir>\MsixImages\*.png` -> `MsixLayout\Images\`.
3. **Arbitrary files (`MsixContent`)**: Copied to `MsixLayout\%(PackagePath)`:

```xml
<ItemGroup>
  <MsixContent Include="assets\defaults.json" PackagePath="Config\defaults.json" />
  <MsixContent Include="docs\LICENSE.txt" PackagePath="LICENSE.txt" />
</ItemGroup>
```

## Resource Indexing (`MakePri.exe`)

`GenerateResourceIndex` invokes `MakePri.exe` (located via `WinAppSdkGetSdkFileFullPath`) to produce `MsixLayout\resources.pri`:

- `MsixResourceIndexEnabled=auto` *(default)*: Runs `MakePri.exe` only if any `.resw` files exist under `$(MsixLayoutDir)`.
- `MsixResourceIndexEnabled=true`: Always runs `MakePri.exe`.
- `MsixResourceIndexEnabled=false`: Always skips resource indexing.
- Set `MsixPriConfigPath` to supply a custom `priconfig.xml`; otherwise one is generated using `MsixPriDefaultLanguage` (default `en-US`).
