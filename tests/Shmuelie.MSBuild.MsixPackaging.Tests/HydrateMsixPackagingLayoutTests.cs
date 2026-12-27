// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class HydrateMsixPackagingLayoutTests : IDisposable
{
    private readonly string tempDir;

    public HydrateMsixPackagingLayoutTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixLayout_" + Guid.NewGuid().ToString("N"));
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
    public void Execute_HydratesPackagingLayoutWithBuiltAndExternalPackages()
    {
        string pkgsDir = Path.Combine(tempDir, "pkgs");
        string prebuiltDir = Path.Combine(tempDir, "prebuilt");
        Directory.CreateDirectory(pkgsDir);
        Directory.CreateDirectory(prebuiltDir);

        File.WriteAllText(Path.Combine(pkgsDir, "App-x64.msix"), "x64");
        File.WriteAllText(Path.Combine(prebuiltDir, "Assets.msix"), "assets");
        File.WriteAllText(Path.Combine(prebuiltDir, "Addon.msix"), "addon");

        string layoutXml = Path.Combine(tempDir, "PackagingLayout.xml");
        File.WriteAllText(layoutXml, """
            <?xml version="1.0" encoding="utf-8"?>
            <PackagingLayout xmlns="http://schemas.microsoft.com/appx/makeappx/2017">
              <PackageFamily ID="Contoso.App" FlatBundle="true">
                <AssetPackage Path="prebuilt\Assets.msix" />
                <PrebuiltPackage Path="prebuilt\Addon.msix" />
              </PackageFamily>
            </PackagingLayout>
            """);

        string mapPath = Path.Combine(tempDir, "out", "bundle.map.txt");
        MockBuildEngine engine = new MockBuildEngine();
        HydrateMsixPackagingLayout task = new HydrateMsixPackagingLayout
        {
            BuildEngine = engine,
            PackagingLayoutPath = layoutXml,
            BaseDirectory = tempDir,
            PackagesDirectory = pkgsDir,
            OutputMappingFile = mapPath,
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.True(task.IsFlatBundle);
        Assert.Equal(3, task.ResolvedPackages.Length);

        string mapText = File.ReadAllText(mapPath);
        Assert.Contains("[Files]", mapText, StringComparison.Ordinal);
        Assert.Contains("\"App-x64.msix\"", mapText, StringComparison.Ordinal);
        Assert.Contains("\"Assets.msix\"", mapText, StringComparison.Ordinal);
        Assert.Contains("[ExternalPackages]", mapText, StringComparison.Ordinal);
        Assert.Contains("\"Addon.msix\"", mapText, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_MissingReferencedFile_FailsWithError()
    {
        string layoutXml = Path.Combine(tempDir, "PackagingLayout.xml");
        File.WriteAllText(layoutXml, """
            <PackagingLayout>
              <PackageFamily ID="Contoso.App">
                <AssetPackage Path="does-not-exist.msix" />
              </PackageFamily>
            </PackagingLayout>
            """);

        MockBuildEngine engine = new MockBuildEngine();
        HydrateMsixPackagingLayout task = new HydrateMsixPackagingLayout
        {
            BuildEngine = engine,
            PackagingLayoutPath = layoutXml,
            BaseDirectory = tempDir,
            OutputMappingFile = Path.Combine(tempDir, "bundle.map.txt"),
        };

        Assert.False(task.Execute());
        Assert.Single(engine.Errors);
    }
}