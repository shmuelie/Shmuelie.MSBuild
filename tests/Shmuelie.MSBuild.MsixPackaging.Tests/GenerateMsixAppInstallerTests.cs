// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Xml.Linq;
using Microsoft.Build.Utilities;
using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class GenerateMsixAppInstallerTests : IDisposable
{
    private readonly string tempDir;

    public GenerateMsixAppInstallerTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixAppInst_" + Guid.NewGuid().ToString("N"));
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
    public void Execute_WithDefaultOptions_Uses2018SchemaAndMainPackage()
    {
        string manifestPath = WriteSampleManifest();
        string outputPath = Path.Combine(tempDir, "App.appinstaller");
        MockBuildEngine engine = new MockBuildEngine();

        GenerateMsixAppInstaller task = new GenerateMsixAppInstaller
        {
            BuildEngine = engine,
            ManifestPath = manifestPath,
            OutputPath = outputPath,
            AppInstallerUri = "https://releases.contoso.example/app/App.appinstaller",
            PackageFileName = "App.msix",
            IsBundle = false,
            HoursBetweenUpdateChecks = "12",
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.Equal(GenerateMsixAppInstaller.AppInstallerNamespace2018, task.EffectiveNamespace);

        XDocument doc = XDocument.Load(outputPath);
        XNamespace ns = GenerateMsixAppInstaller.AppInstallerNamespace2018;
        Assert.Equal(ns + "AppInstaller", doc.Root!.Name);
        XElement? mainPkg = doc.Root.Element(ns + "MainPackage");
        Assert.NotNull(mainPkg);
        Assert.Equal("https://releases.contoso.example/app/App.msix", mainPkg!.Attribute("Uri")?.Value);
        Assert.Equal("12", doc.Root.Element(ns + "UpdateSettings")?.Element(ns + "OnLaunch")?.Attribute("HoursBetweenUpdateChecks")?.Value);
    }

    [Fact]
    public void Execute_With2021FeaturesAndOptionalRelatedPackages_AutoUpgradesTo2021Schema()
    {
        string manifestPath = WriteSampleManifest();
        string outputPath = Path.Combine(tempDir, "App.appinstaller");
        MockBuildEngine engine = new MockBuildEngine();

        TaskItem optPkg = new TaskItem("OptPkg");
        optPkg.SetMetadata("Name", "Contoso.Optional");
        optPkg.SetMetadata("Publisher", "CN=Contoso");
        optPkg.SetMetadata("Version", "1.0.0.0");
        optPkg.SetMetadata("ProcessorArchitecture", "x64");
        optPkg.SetMetadata("IsBundle", "false");
        optPkg.SetMetadata("Uri", "https://releases.contoso.example/app/Optional.msix");

        TaskItem relBundle = new TaskItem("RelBundle");
        relBundle.SetMetadata("Name", "Contoso.Related");
        relBundle.SetMetadata("Publisher", "CN=Contoso");
        relBundle.SetMetadata("Version", "2.0.0.0");
        relBundle.SetMetadata("IsBundle", "true");
        relBundle.SetMetadata("Uri", "https://releases.contoso.example/app/Related.msixbundle");

        GenerateMsixAppInstaller task = new GenerateMsixAppInstaller
        {
            BuildEngine = engine,
            ManifestPath = manifestPath,
            OutputPath = outputPath,
            AppInstallerUri = "https://releases.contoso.example/app/App.appinstaller",
            PackageFileName = "App.msixbundle",
            IsBundle = true,
            ShowPrompt = true,
            UpdateBlocksActivation = true,
            AutomaticBackgroundTask = true,
            ForceUpdateFromAnyVersion = true,
            OptionalPackages = [optPkg],
            RelatedPackages = [relBundle],
            RepairUris = [new TaskItem("https://releases.contoso.example/app/Repair.msixbundle")],
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.Equal(GenerateMsixAppInstaller.AppInstallerNamespace2021, task.EffectiveNamespace);

        XDocument doc = XDocument.Load(outputPath);
        XNamespace ns = GenerateMsixAppInstaller.AppInstallerNamespace2021;
        Assert.NotNull(doc.Root!.Element(ns + "MainBundle"));
        Assert.NotNull(doc.Root.Element(ns + "OptionalPackages")?.Element(ns + "Package"));
        Assert.NotNull(doc.Root.Element(ns + "RelatedPackages")?.Element(ns + "Bundle"));

        XElement? update = doc.Root.Element(ns + "UpdateSettings");
        Assert.Equal("true", update?.Element(ns + "OnLaunch")?.Attribute("ShowPrompt")?.Value);
        Assert.Equal("true", update?.Element(ns + "OnLaunch")?.Attribute("UpdateBlocksActivation")?.Value);
        Assert.NotNull(update?.Element(ns + "AutomaticBackgroundTask"));
        Assert.Equal("true", update?.Element(ns + "ForceUpdateFromAnyVersion")?.Value);
        Assert.Equal("https://releases.contoso.example/app/Repair.msixbundle", doc.Root.Element(ns + "RepairUris")?.Element(ns + "RepairUri")?.Attribute("Uri")?.Value);
    }

    [Fact]
    public void Execute_UpdateBlocksActivationWithoutShowPrompt_FailsWithError()
    {
        string manifestPath = WriteSampleManifest();
        MockBuildEngine engine = new MockBuildEngine();

        GenerateMsixAppInstaller task = new GenerateMsixAppInstaller
        {
            BuildEngine = engine,
            ManifestPath = manifestPath,
            OutputPath = Path.Combine(tempDir, "App.appinstaller"),
            AppInstallerUri = "https://releases.contoso.example/app/App.appinstaller",
            ShowPrompt = false,
            UpdateBlocksActivation = true,
        };

        Assert.False(task.Execute());
        Assert.Single(engine.Errors);
    }

    private string WriteSampleManifest()
    {
        string path = Path.Combine(tempDir, "AppxManifest.xml");
        File.WriteAllText(path, """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="Contoso.Suite" Publisher="CN=Contoso" Version="2.3.4.0" ProcessorArchitecture="x64" />
            </Package>
            """);
        return path;
    }
}