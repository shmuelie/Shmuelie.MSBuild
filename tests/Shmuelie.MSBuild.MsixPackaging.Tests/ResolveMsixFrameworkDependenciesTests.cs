// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.IO.Compression;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class ResolveMsixFrameworkDependenciesTests : IDisposable
{
    private readonly string tempDir;

    public ResolveMsixFrameworkDependenciesTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixFw_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Execute_DiscoversFromProjectAssets_FiltersArch_InjectsManifest_AndStages()
    {
        string nugetCache = Path.Combine(tempDir, "nuget");
        string winAppSdkMsixX64 = Path.Combine(nugetCache, "microsoft.windowsappsdk", "1.6.0", "tools", "MSIX", "win10-x64", "Microsoft.WindowsAppRuntime.1.6.msix");
        string winAppSdkMsixArm64 = Path.Combine(nugetCache, "microsoft.windowsappsdk", "1.6.0", "tools", "MSIX", "win10-arm64", "Microsoft.WindowsAppRuntime.1.6.msix");

        CreateSyntheticMsix(winAppSdkMsixX64, "Microsoft.WindowsAppRuntime.1.6", "CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US", "6000.242.101.0", "x64");
        CreateSyntheticMsix(winAppSdkMsixArm64, "Microsoft.WindowsAppRuntime.1.6", "CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US", "6000.242.101.0", "arm64");

        string appDir = Path.Combine(tempDir, "App");
        Directory.CreateDirectory(Path.Combine(appDir, "obj"));
        string appProj = Path.Combine(appDir, "App.csproj");
        File.WriteAllText(appProj, "<Project />");

        string escapedCache = nugetCache.Replace(@"\", @"\\");
        File.WriteAllText(Path.Combine(appDir, "obj", "project.assets.json"), $$"""
            {
              "version": 3,
              "libraries": {
                "Microsoft.WindowsAppSDK/1.6.0": {
                  "type": "package",
                  "path": "microsoft.windowsappsdk/1.6.0"
                }
              },
              "projectFileDependencyGroups": {},
              "packageFolders": {
                "{{escapedCache}}": {}
              }
            }
            """);

        string manifestPath = Path.Combine(tempDir, "AppxManifest.xml");
        File.WriteAllText(manifestPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
              </Dependencies>
            </Package>
            """);

        string depsOut = Path.Combine(tempDir, "Dependencies");
        MockBuildEngine engine = new MockBuildEngine();
        ResolveMsixFrameworkDependencies task = new ResolveMsixFrameworkDependencies
        {
            BuildEngine = engine,
            ProjectReferences = [new TaskItem(appProj)],
            TargetArchitecture = "x64",
            ManifestPath = manifestPath,
            DependenciesOutputDir = depsOut,
            StageFrameworkPackages = true,
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);

        ITaskItem dep = Assert.Single(task.ResolvedDependencies);
        Assert.Equal("Microsoft.WindowsAppRuntime.1.6", dep.GetMetadata("Name"));
        Assert.Equal("6000.242.101.0", dep.GetMetadata("MinVersion"));
        Assert.Equal("x64", dep.GetMetadata("ProcessorArchitecture"));

        string expectedStaged = Path.Combine(depsOut, "x64", "Microsoft.WindowsAppRuntime.1.6.msix");
        Assert.True(File.Exists(expectedStaged));
        Assert.Single(task.StagedPackageFiles);

        string updatedManifest = File.ReadAllText(manifestPath);
        Assert.Contains("PackageDependency", updatedManifest, StringComparison.Ordinal);
        Assert.Contains("Name=\"Microsoft.WindowsAppRuntime.1.6\"", updatedManifest, StringComparison.Ordinal);
        Assert.Contains("MinVersion=\"6000.242.101.0\"", updatedManifest, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_DeduplicatesAndKeepsHigherMinVersion()
    {
        string older = Path.Combine(tempDir, "old.msix");
        string newer = Path.Combine(tempDir, "new.msix");
        CreateSyntheticMsix(older, "Microsoft.VCLibs.140.00.UWPDesktop", "CN=Microsoft", "14.0.30000.0", "x64");
        CreateSyntheticMsix(newer, "Microsoft.VCLibs.140.00.UWPDesktop", "CN=Microsoft", "14.0.33728.0", "x64");

        string manifestPath = Path.Combine(tempDir, "AppxManifest.xml");
        File.WriteAllText(manifestPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
                <PackageDependency Name="Microsoft.VCLibs.140.00.UWPDesktop" MinVersion="14.0.29000.0" Publisher="CN=Microsoft" />
              </Dependencies>
            </Package>
            """);

        ResolveMsixFrameworkDependencies task = new ResolveMsixFrameworkDependencies
        {
            BuildEngine = new MockBuildEngine(),
            ExplicitFrameworkPackages = [new TaskItem(older), new TaskItem(newer)],
            TargetArchitecture = "x64",
            ManifestPath = manifestPath,
            StageFrameworkPackages = false,
            AutoDiscoverFromReferences = false,
        };

        Assert.True(task.Execute());
        ITaskItem resolved = Assert.Single(task.ResolvedDependencies);
        Assert.Equal("14.0.33728.0", resolved.GetMetadata("MinVersion"));

        string updatedManifest = File.ReadAllText(manifestPath);
        Assert.Contains("MinVersion=\"14.0.33728.0\"", updatedManifest, StringComparison.Ordinal);
        Assert.DoesNotContain("14.0.29000.0", updatedManifest, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_DiscoversExtensionSdkVCLibsForNativeVcxproj()
    {
        string extSdkRoot = Path.Combine(tempDir, "ExtensionSDKs");
        string vcLibsAppx = Path.Combine(extSdkRoot, "Microsoft.VCLibs.Desktop", "14.0", "AppX", "Retail", "x64", "Microsoft.VCLibs.x64.14.00.Desktop.appx");
        CreateSyntheticMsix(vcLibsAppx, "Microsoft.VCLibs.140.00.UWPDesktop", "CN=Microsoft Corporation", "14.0.33728.0", "x64");

        string nativeDir = Path.Combine(tempDir, "NativeApp");
        Directory.CreateDirectory(nativeDir);
        string vcxproj = Path.Combine(nativeDir, "NativeApp.vcxproj");
        File.WriteAllText(vcxproj, """
            <Project>
              <PropertyGroup>
                <PlatformToolset>v143</PlatformToolset>
              </PropertyGroup>
            </Project>
            """);

        string manifestPath = Path.Combine(tempDir, "AppxManifest.xml");
        File.WriteAllText(manifestPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
              </Dependencies>
            </Package>
            """);

        string depsOut = Path.Combine(tempDir, "DepsVcx");
        ResolveMsixFrameworkDependencies task = new ResolveMsixFrameworkDependencies
        {
            BuildEngine = new MockBuildEngine(),
            ProjectReferences = [new TaskItem(vcxproj)],
            TargetArchitecture = "x64",
            Configuration = "Release",
            ExtensionSdkRoots = extSdkRoot,
            AutoDiscoverFromReferences = false,
            AutoDiscoverExtensionSdks = true,
            ManifestPath = manifestPath,
            DependenciesOutputDir = depsOut,
            StageFrameworkPackages = true,
        };

        Assert.True(task.Execute());
        ITaskItem resolved = Assert.Single(task.ResolvedDependencies);
        Assert.Equal("Microsoft.VCLibs.140.00.UWPDesktop", resolved.GetMetadata("Name"));
        Assert.True(File.Exists(Path.Combine(depsOut, "x64", "Microsoft.VCLibs.x64.14.00.Desktop.appx")));
    }

    private static void CreateSyntheticMsix(string path, string name, string publisher, string version, string arch)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create);
        ZipArchiveEntry entry = zip.CreateEntry("AppxManifest.xml");
        using StreamWriter writer = new StreamWriter(entry.Open());
        writer.Write($"""
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="{name}" Publisher="{publisher}" Version="{version}" ProcessorArchitecture="{arch}" />
            </Package>
            """);
    }
}