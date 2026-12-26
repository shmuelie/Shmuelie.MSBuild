// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class ManifestSourceMapTests : IDisposable
{
    private readonly string tempDir;

    public ManifestSourceMapTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixSrcMap_" + Guid.NewGuid().ToString("N"));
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
    public void ValidateAppxManifest_MapsMissingExecutableErrorBackToPlainFragment()
    {
        string basePath = WriteBaseManifest("CN=Test");
        string fragPath = Path.Combine(tempDir, "App1", "AppxFragment.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(fragPath)!);
        File.WriteAllText(
            fragPath,
            """
            <Application Id="App1" Executable="App1\Missing.exe" EntryPoint="Windows.FullTrustApplication">
              <uap:VisualElements DisplayName="App 1" Description="Desc" Square150x150Logo="Images\Logo.png" Square44x44Logo="Images\Logo.png" BackgroundColor="transparent" />
            </Application>
            """);

        string layoutDir = Path.Combine(tempDir, "layout");
        Directory.CreateDirectory(Path.Combine(layoutDir, "Images"));
        File.WriteAllBytes(Path.Combine(layoutDir, "Images", "StoreLogo.png"), [1]);
        File.WriteAllBytes(Path.Combine(layoutDir, "Images", "Logo.png"), [1]);

        string mergedPath = Path.Combine(layoutDir, "AppxManifest.xml");
        string sourceMapPath = Path.Combine(tempDir, "manifest.sourcemap.txt");

        MergeAppxFragments merge = new MergeAppxFragments
        {
            BaseManifestPath = basePath,
            FragmentPaths = [new TaskItem(fragPath)],
            OutputPath = mergedPath,
            SourceMapPath = sourceMapPath,
            BuildEngine = new MockBuildEngine(),
        };
        Assert.True(merge.Execute());
        Assert.True(File.Exists(sourceMapPath));

        MockBuildEngine valEngine = new MockBuildEngine();
        ValidateAppxManifest validate = new ValidateAppxManifest
        {
            ManifestPath = mergedPath,
            SourceMapPath = sourceMapPath,
            LayoutDir = layoutDir,
            ValidateLayoutFiles = true,
            ValidateSchema = "false",
            TreatWarningsAsErrors = true,
            BuildEngine = valEngine,
        };

        Assert.False(validate.Execute());
        BuildErrorEventArgs error = Assert.Single(valEngine.Errors, e => e.Code == "SHMX1010");
        Assert.Equal(Path.GetFullPath(fragPath), error.File, ignoreCase: true);
        Assert.Equal(1, error.LineNumber);
    }

    [Fact]
    public void ValidateAppxManifest_MapsDuplicateApplicationIdToSecondStructuredFragment()
    {
        string basePath = WriteBaseManifest("CN=Test");
        string fragA = Path.Combine(tempDir, "A", "AppxFragment.xml");
        string fragB = Path.Combine(tempDir, "B", "AppxFragment.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(fragA)!);
        Directory.CreateDirectory(Path.GetDirectoryName(fragB)!);

        File.WriteAllText(
            fragA,
            """
            <Application Id="SharedApp" Executable="A\A.exe" EntryPoint="Windows.FullTrustApplication" />
            """);

        File.WriteAllText(
            fragB,
            """
            <AppxFragment>
              <Capability Name="internetClient" />
              <Application Id="SharedApp" Executable="B\B.exe" EntryPoint="Windows.FullTrustApplication" />
            </AppxFragment>
            """);

        string mergedPath = Path.Combine(tempDir, "AppxManifest.xml");
        string sourceMapPath = Path.Combine(tempDir, "manifest.sourcemap.txt");

        MergeAppxFragments merge = new MergeAppxFragments
        {
            BaseManifestPath = basePath,
            FragmentPaths = [new TaskItem(fragA), new TaskItem(fragB)],
            OutputPath = mergedPath,
            SourceMapPath = sourceMapPath,
            BuildEngine = new MockBuildEngine(),
        };
        Assert.True(merge.Execute());

        MockBuildEngine valEngine = new MockBuildEngine();
        ValidateAppxManifest validate = new ValidateAppxManifest
        {
            ManifestPath = mergedPath,
            SourceMapPath = sourceMapPath,
            ValidateLayoutFiles = false,
            ValidateSchema = "false",
            TreatWarningsAsErrors = true,
            BuildEngine = valEngine,
        };

        Assert.False(validate.Execute());
        BuildErrorEventArgs error = Assert.Single(valEngine.Errors, e => e.Code == "SHMX1009");
        Assert.Equal(Path.GetFullPath(fragB), error.File, ignoreCase: true);
        Assert.Equal(3, error.LineNumber);
    }

    [Fact]
    public void ValidateAppxManifest_MapsBaseManifestPublisherErrorToBaseManifest()
    {
        string basePath = WriteBaseManifest("NotAValidDn");
        string fragPath = Path.Combine(tempDir, "App1", "AppxFragment.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(fragPath)!);
        File.WriteAllText(
            fragPath,
            """
            <Application Id="App1" Executable="App1\App1.exe" EntryPoint="Windows.FullTrustApplication" />
            """);

        string mergedPath = Path.Combine(tempDir, "AppxManifest.xml");
        string sourceMapPath = Path.Combine(tempDir, "manifest.sourcemap.txt");

        MergeAppxFragments merge = new MergeAppxFragments
        {
            BaseManifestPath = basePath,
            FragmentPaths = [new TaskItem(fragPath)],
            OutputPath = mergedPath,
            SourceMapPath = sourceMapPath,
            BuildEngine = new MockBuildEngine(),
        };
        Assert.True(merge.Execute());

        MockBuildEngine valEngine = new MockBuildEngine();
        ValidateAppxManifest validate = new ValidateAppxManifest
        {
            ManifestPath = mergedPath,
            SourceMapPath = sourceMapPath,
            ValidateLayoutFiles = false,
            ValidateSchema = "false",
            TreatWarningsAsErrors = true,
            BuildEngine = valEngine,
        };

        Assert.False(validate.Execute());
        BuildErrorEventArgs error = Assert.Single(valEngine.Errors, e => e.Code == "SHMX1007");
        Assert.Equal(Path.GetFullPath(basePath), error.File, ignoreCase: true);
        Assert.Equal(5, error.LineNumber);
    }

    [Fact]
    public void ValidateAppxManifest_AnchorMappingSurvivesLinesInsertedAboveApplications()
    {
        string basePath = WriteBaseManifest("CN=Test");
        string fragPath = Path.Combine(tempDir, "App1", "AppxFragment.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(fragPath)!);
        File.WriteAllText(
            fragPath,
            """
            <Application Id="ShiftedApp" Executable="App1\App1.exe" EntryPoint="Windows.FullTrustApplication">
              <uap:VisualElements DisplayName="App 1" Description="Desc" Square150x150Logo="Images\MissingLogo.png" Square44x44Logo="Images\Logo.png" BackgroundColor="transparent" />
            </Application>
            """);

        string layoutDir = Path.Combine(tempDir, "layout");
        Directory.CreateDirectory(Path.Combine(layoutDir, "App1"));
        Directory.CreateDirectory(Path.Combine(layoutDir, "Images"));
        File.WriteAllBytes(Path.Combine(layoutDir, "App1", "App1.exe"), [1]);
        File.WriteAllBytes(Path.Combine(layoutDir, "Images", "StoreLogo.png"), [1]);
        File.WriteAllBytes(Path.Combine(layoutDir, "Images", "Logo.png"), [1]);

        string mergedPath = Path.Combine(layoutDir, "AppxManifest.xml");
        string sourceMapPath = Path.Combine(tempDir, "manifest.sourcemap.txt");

        MergeAppxFragments merge = new MergeAppxFragments
        {
            BaseManifestPath = basePath,
            FragmentPaths = [new TaskItem(fragPath)],
            OutputPath = mergedPath,
            SourceMapPath = sourceMapPath,
            BuildEngine = new MockBuildEngine(),
        };
        Assert.True(merge.Execute());

        // Simulate ExpandAppxResources inserting multiple <Resource> lines above <Applications>.
        string updated = File.ReadAllText(mergedPath).Replace(
            "<Resource Language=\"en-us\" />",
            "<Resource Language=\"en-us\" />\n    <Resource Language=\"fr-FR\" />\n    <Resource Language=\"de-DE\" />");
        File.WriteAllText(mergedPath, updated);

        MockBuildEngine valEngine = new MockBuildEngine();
        ValidateAppxManifest validate = new ValidateAppxManifest
        {
            ManifestPath = mergedPath,
            SourceMapPath = sourceMapPath,
            LayoutDir = layoutDir,
            ValidateLayoutFiles = true,
            ValidateSchema = "false",
            TreatWarningsAsErrors = true,
            BuildEngine = valEngine,
        };

        Assert.False(validate.Execute());
        BuildErrorEventArgs error = Assert.Single(valEngine.Errors, e => e.Code == "SHMX1011");
        Assert.Equal(Path.GetFullPath(fragPath), error.File, ignoreCase: true);
        Assert.Equal(2, error.LineNumber);
    }

    private string WriteBaseManifest(string publisher)
    {
        string path = Path.Combine(tempDir, "Package.base.appxmanifest");
        File.WriteAllText(
            path,
            $"""
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                     xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
                     IgnorableNamespaces="uap">
              <Identity Name="TestApp" Publisher="{publisher}" Version="1.0.0.0" ProcessorArchitecture="x64" />
              <Properties>
                <DisplayName>Test App</DisplayName>
                <PublisherDisplayName>Test</PublisherDisplayName>
                <Logo>Images\StoreLogo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
              </Dependencies>
              <Resources>
                <Resource Language="en-us" />
              </Resources>
              <Applications>
                <!-- APPX_FRAGMENTS_INSERTED_HERE -->
              </Applications>
            </Package>
            """);
        return path;
    }
}