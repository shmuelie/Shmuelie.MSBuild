// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.IO.Compression;
using System.Text;
using Microsoft.Build.Utilities;
using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class ResolveMsixOptionalPackagesTests : IDisposable
{
    private readonly string tempDir;

    public ResolveMsixOptionalPackagesTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixOpt_" + Guid.NewGuid().ToString("N"));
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
    public void Execute_ReadsMsixAndBundleIdentitiesAndStagesFiles()
    {
        string mainManifest = Path.Combine(tempDir, "Main.xml");
        File.WriteAllText(mainManifest, """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="Contoso.Main" Publisher="CN=Contoso" Version="1.0.0.0" ProcessorArchitecture="x64" />
            </Package>
            """);

        string optMsix = Path.Combine(tempDir, "Contoso.Plugin.msix");
        CreateZipWithEntry(optMsix, "AppxManifest.xml", """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                     xmlns:uap3="http://schemas.microsoft.com/appx/manifest/uap/windows10/3">
              <Identity Name="Contoso.Plugin" Publisher="CN=Contoso" Version="1.2.0.0" ProcessorArchitecture="x64" />
              <Dependencies>
                <uap3:MainPackageDependency Name="Contoso.Main" />
              </Dependencies>
            </Package>
            """);

        string relBundle = Path.Combine(tempDir, "Contoso.Related.msixbundle");
        CreateZipWithEntry(relBundle, "AppxMetadata/AppxBundleManifest.xml", """
            <?xml version="1.0" encoding="utf-8"?>
            <Bundle xmlns="http://schemas.microsoft.com/appx/2013/bundle">
              <Identity Name="Contoso.Related" Publisher="CN=Contoso" Version="3.0.0.0" />
            </Bundle>
            """);

        string stageDir = Path.Combine(tempDir, "staged");
        MockBuildEngine engine = new MockBuildEngine();
        ResolveMsixOptionalPackages task = new ResolveMsixOptionalPackages
        {
            BuildEngine = engine,
            MainManifestPath = mainManifest,
            OptionalPackages = [new TaskItem(optMsix)],
            RelatedPackages = [new TaskItem(relBundle)],
            StagingOutputDir = stageDir,
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.Single(task.ResolvedOptionalPackages);
        Assert.Equal("Contoso.Plugin", task.ResolvedOptionalPackages[0].GetMetadata("Name"));
        Assert.Equal("false", task.ResolvedOptionalPackages[0].GetMetadata("IsBundle"));

        Assert.Single(task.ResolvedRelatedPackages);
        Assert.Equal("Contoso.Related", task.ResolvedRelatedPackages[0].GetMetadata("Name"));
        Assert.Equal("true", task.ResolvedRelatedPackages[0].GetMetadata("IsBundle"));

        Assert.Equal(2, task.StagedFiles.Length);
        Assert.True(File.Exists(Path.Combine(stageDir, "Contoso.Plugin.msix")));
        Assert.True(File.Exists(Path.Combine(stageDir, "Contoso.Related.msixbundle")));
    }

    [Fact]
    public void Execute_MismatchedMainPackageDependency_LogsError()
    {
        string mainManifest = Path.Combine(tempDir, "Main.xml");
        File.WriteAllText(mainManifest, """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="Contoso.Main" Publisher="CN=Contoso" Version="1.0.0.0" ProcessorArchitecture="x64" />
            </Package>
            """);

        string optMsix = Path.Combine(tempDir, "Wrong.msix");
        CreateZipWithEntry(optMsix, "AppxManifest.xml", """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                     xmlns:uap3="http://schemas.microsoft.com/appx/manifest/uap/windows10/3">
              <Identity Name="Contoso.Plugin" Publisher="CN=Contoso" Version="1.0.0.0" ProcessorArchitecture="x64" />
              <Dependencies>
                <uap3:MainPackageDependency Name="Other.Main" />
              </Dependencies>
            </Package>
            """);

        MockBuildEngine engine = new MockBuildEngine();
        ResolveMsixOptionalPackages task = new ResolveMsixOptionalPackages
        {
            BuildEngine = engine,
            MainManifestPath = mainManifest,
            OptionalPackages = [new TaskItem(optMsix)],
        };

        Assert.False(task.Execute());
        Assert.Single(engine.Errors);
    }

    private static void CreateZipWithEntry(string zipPath, string entryPath, string content)
    {
        using FileStream fs = File.Create(zipPath);
        using ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create);
        ZipArchiveEntry entry = zip.CreateEntry(entryPath);
        using StreamWriter writer = new StreamWriter(entry.Open(), Encoding.UTF8);
        writer.Write(content);
    }
}