// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class GenerateMsixSideloadBundleTests : IDisposable
{
    private readonly string tempDir;

    public GenerateMsixSideloadBundleTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixSideload_" + Guid.NewGuid().ToString("N"));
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
    public void Execute_CreatesSideloadFolderWithPackageCertDepsInstallScriptAndIndexHtml()
    {
        string manifestPath = Path.Combine(tempDir, "AppxManifest.xml");
        File.WriteAllText(manifestPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="Contoso.Suite" Publisher="CN=Contoso" Version="2.0.1.0" ProcessorArchitecture="x64" />
              <Properties>
                <DisplayName>Contoso &amp; Co Suite</DisplayName>
                <PublisherDisplayName>Contoso Corp</PublisherDisplayName>
                <Logo>Images\StoreLogo.png</Logo>
              </Properties>
            </Package>
            """);

        string pkgPath = Path.Combine(tempDir, "Contoso.Suite.msixbundle");
        string cerPath = Path.Combine(tempDir, "Contoso.Suite.cer");
        string appInstallerPath = Path.Combine(tempDir, "Contoso.Suite.appinstaller");
        string depsDir = Path.Combine(tempDir, "Dependencies");
        Directory.CreateDirectory(Path.Combine(depsDir, "x64"));

        File.WriteAllText(pkgPath, "bundle");
        File.WriteAllText(cerPath, "cert");
        File.WriteAllText(appInstallerPath, "<AppInstaller />");
        File.WriteAllText(Path.Combine(depsDir, "x64", "VCLibs.appx"), "dep");

        string outDir = Path.Combine(tempDir, "Sideload");
        MockBuildEngine engine = new MockBuildEngine();
        GenerateMsixSideloadBundle task = new GenerateMsixSideloadBundle
        {
            BuildEngine = engine,
            PackagePath = pkgPath,
            ManifestPath = manifestPath,
            OutputDirectory = outDir,
            CertificatePath = cerPath,
            DependenciesDir = depsDir,
            AppInstallerPath = appInstallerPath,
            AppInstallerUri = "https://releases.contoso.example/Contoso.Suite.appinstaller",
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.True(File.Exists(Path.Combine(outDir, "Contoso.Suite.msixbundle")));
        Assert.True(File.Exists(Path.Combine(outDir, "Contoso.Suite.cer")));
        Assert.True(File.Exists(Path.Combine(outDir, "Contoso.Suite.appinstaller")));
        Assert.True(File.Exists(Path.Combine(outDir, "Dependencies", "x64", "VCLibs.appx")));

        string installPs1 = File.ReadAllText(Path.Combine(outDir, "Install.ps1"));
        Assert.Contains("Contoso.Suite.msixbundle", installPs1, StringComparison.Ordinal);
        Assert.Contains("Contoso.Suite.cer", installPs1, StringComparison.Ordinal);
        Assert.Contains("Add-AppxPackage", installPs1, StringComparison.Ordinal);

        string indexHtml = File.ReadAllText(Path.Combine(outDir, "index.html"));
        Assert.Contains("Contoso &amp; Co Suite", indexHtml, StringComparison.Ordinal);
        Assert.Contains("ms-appinstaller:?source=https%3A%2F%2Freleases.contoso.example%2FContoso.Suite.appinstaller", indexHtml, StringComparison.Ordinal);
        Assert.Contains("Contoso.Suite.cer", indexHtml, StringComparison.Ordinal);

        Assert.Equal("Contoso & Co Suite", task.DisplayName);
        Assert.Equal("Contoso Corp", task.PublisherDisplayName);
        Assert.Equal("2.0.1.0", task.Version);
        Assert.Equal("x64", task.Architecture);
        Assert.Equal("Images\\StoreLogo.png", task.LogoPath);
        Assert.Equal("Contoso.Suite.msixbundle", task.CopiedPackageFileName);
        Assert.Equal("Contoso.Suite.cer", task.CopiedCertificateFileName);
    }

    [Fact]
    public void Execute_WhenGenerateIndexHtmlFalse_SkipsFallbackHtmlAndExportsManifestMetadata()
    {
        string manifestPath = Path.Combine(tempDir, "AppxManifest.xml");
        File.WriteAllText(manifestPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="Contoso.App" Publisher="CN=Contoso" Version="3.1.0.0" ProcessorArchitecture="arm64" />
              <Properties>
                <DisplayName>Contoso App</DisplayName>
                <PublisherDisplayName>Contoso Corp</PublisherDisplayName>
                <Logo>Images\StoreLogo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.19041.0" MaxVersionTested="10.0.26100.0" />
              </Dependencies>
            </Package>
            """);

        string outDir = Path.Combine(tempDir, "SideloadNoHtml");
        MockBuildEngine engine = new MockBuildEngine();
        GenerateMsixSideloadBundle task = new GenerateMsixSideloadBundle
        {
            BuildEngine = engine,
            ManifestPath = manifestPath,
            OutputDirectory = outDir,
            AppInstallerUri = "https://releases.contoso.example/Contoso.App.appinstaller",
            GenerateIndexHtml = false,
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.False(File.Exists(Path.Combine(outDir, "index.html")));
        Assert.Equal("10.0.19041.0", task.RequiredOsVersion);
        Assert.Equal("arm64", task.Architecture);
    }
}