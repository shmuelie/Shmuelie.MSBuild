// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class ValidateAppxManifestTests : IDisposable
{
    private const string ValidManifest = """
        <?xml version="1.0" encoding="utf-8"?>
        <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                 xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
                 IgnorableNamespaces="uap">
          <Identity Name="TestApp" Publisher="CN=Test" Version="1.0.0.0" ProcessorArchitecture="x64" />
          <Properties>
            <DisplayName>Test App</DisplayName>
            <PublisherDisplayName>Test</PublisherDisplayName>
            <Logo>Images\StoreLogo.png</Logo>
          </Properties>
          <Dependencies>
            <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
          </Dependencies>
          <Resources><Resource Language="en-us" /></Resources>
          <Applications>
            <Application Id="App1" Executable="App1\App1.exe" EntryPoint="Windows.FullTrustApplication">
              <uap:VisualElements DisplayName="App 1" Description="Test App" Square150x150Logo="Images\Logo.png" Square44x44Logo="Images\Logo.png" BackgroundColor="transparent" />
            </Application>
          </Applications>
        </Package>
        """;

    private readonly string tempDir;

    public ValidateAppxManifestTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixVal_" + Guid.NewGuid().ToString("N"));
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
    public void ValidManifest_Passes()
    {
        string path = CreateTempManifest(ValidManifest);
        ValidateAppxManifest task = new ValidateAppxManifest
        {
            ManifestPath = path,
            BuildEngine = new MockBuildEngine(),
        };

        Assert.True(task.Execute());
    }

    [Fact]
    public void MissingIdentity_Fails()
    {
        string manifest = """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Properties>
                <DisplayName>Test</DisplayName>
                <Logo>Images\StoreLogo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
              </Dependencies>
              <Applications>
                <Application Id="App1" Executable="App1\App1.exe" EntryPoint="Windows.FullTrustApplication" />
              </Applications>
            </Package>
            """;

        string path = CreateTempManifest(manifest);
        MockBuildEngine engine = new MockBuildEngine();
        ValidateAppxManifest task = new ValidateAppxManifest
        {
            ManifestPath = path,
            TreatWarningsAsErrors = true,
            BuildEngine = engine,
        };

        Assert.False(task.Execute());
        Assert.NotEmpty(engine.Errors);
    }

    [Fact]
    public void DuplicateApplicationIds_Fails()
    {
        string manifest = """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="TestApp" Publisher="CN=Test" Version="1.0.0.0" />
              <Properties>
                <DisplayName>Test</DisplayName>
                <PublisherDisplayName>Test</PublisherDisplayName>
                <Logo>Images\StoreLogo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
              </Dependencies>
              <Applications>
                <Application Id="App1" Executable="App1\App1.exe" EntryPoint="Windows.FullTrustApplication" />
                <Application Id="App1" Executable="App2\App2.exe" EntryPoint="Windows.FullTrustApplication" />
              </Applications>
            </Package>
            """;

        string path = CreateTempManifest(manifest);
        MockBuildEngine engine = new MockBuildEngine();
        ValidateAppxManifest task = new ValidateAppxManifest
        {
            ManifestPath = path,
            TreatWarningsAsErrors = true,
            BuildEngine = engine,
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Message is not null && e.Message.Contains("Duplicate Application Id", StringComparison.Ordinal));
    }

    [Fact]
    public void MalformedXml_Fails()
    {
        string path = CreateTempManifest("<Package><not closed");
        MockBuildEngine engine = new MockBuildEngine();
        ValidateAppxManifest task = new ValidateAppxManifest
        {
            ManifestPath = path,
            BuildEngine = engine,
        };

        Assert.False(task.Execute());
        Assert.NotEmpty(engine.Errors);
    }

    [Fact]
    public void MissingFile_Fails()
    {
        MockBuildEngine engine = new MockBuildEngine();
        ValidateAppxManifest task = new ValidateAppxManifest
        {
            ManifestPath = Path.Combine(tempDir, "nonexistent-manifest.xml"),
            BuildEngine = engine,
        };

        Assert.False(task.Execute());
        Assert.NotEmpty(engine.Errors);
    }

    [Fact]
    public void InvalidVersion_Fails()
    {
        string manifest = """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="TestApp" Publisher="CN=Test" Version="1.0.0" />
              <Properties>
                <DisplayName>Test</DisplayName>
                <PublisherDisplayName>Test</PublisherDisplayName>
                <Logo>Images\StoreLogo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
              </Dependencies>
              <Applications>
                <Application Id="App1" Executable="App1\App1.exe" EntryPoint="Windows.FullTrustApplication" />
              </Applications>
            </Package>
            """;

        string path = CreateTempManifest(manifest);
        MockBuildEngine engine = new MockBuildEngine();
        ValidateAppxManifest task = new ValidateAppxManifest
        {
            ManifestPath = path,
            TreatWarningsAsErrors = true,
            ValidateSchema = "false",
            BuildEngine = engine,
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Code == "SHMX1005");
    }

    [Fact]
    public void InvalidPackageNamePublisherAndVersionBounds_FailWithStructuredCodes()
    {
        string manifest = """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="Bad Name!" Publisher="NotADistinguishedName" Version="1.0.0.0" />
              <Properties>
                <DisplayName>Test</DisplayName>
                <PublisherDisplayName>Test</PublisherDisplayName>
                <Logo>Images\StoreLogo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.26100.0" MaxVersionTested="10.0.17763.0" />
              </Dependencies>
              <Applications>
                <Application Id="App1" Executable="App1\App1.exe" EntryPoint="Windows.FullTrustApplication" />
              </Applications>
            </Package>
            """;

        string path = CreateTempManifest(manifest);
        MockBuildEngine engine = new MockBuildEngine();
        ValidateAppxManifest task = new ValidateAppxManifest
        {
            ManifestPath = path,
            TreatWarningsAsErrors = true,
            ValidateSchema = "false",
            BuildEngine = engine,
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Code == "SHMX1006" && e.LineNumber > 0);
        Assert.Contains(engine.Errors, e => e.Code == "SHMX1007" && e.LineNumber > 0);
        Assert.Contains(engine.Errors, e => e.Code == "SHMX1008" && e.LineNumber > 0);
    }

    [Fact]
    public void LayoutFileChecks_ValidateExecutablesAndMrtQualifiedLogos()
    {
        string layout = Path.Combine(tempDir, "layout");
        Directory.CreateDirectory(Path.Combine(layout, "App1"));
        Directory.CreateDirectory(Path.Combine(layout, "Images"));
        File.WriteAllText(Path.Combine(layout, "App1", "App1.exe"), "exe");
        File.WriteAllText(Path.Combine(layout, "Images", "StoreLogo.scale-200.png"), "png");

        string manifest = """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                     xmlns:uap3="http://schemas.microsoft.com/appx/manifest/uap/windows10/3"
                     IgnorableNamespaces="uap3">
              <Identity Name="TestApp" Publisher="CN=Test" Version="1.0.0.0" ProcessorArchitecture="x64" />
              <Properties>
                <DisplayName>Test App</DisplayName>
                <PublisherDisplayName>Test</PublisherDisplayName>
                <Logo>Images\StoreLogo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
              </Dependencies>
              <Resources><Resource Language="en-us" /></Resources>
              <Applications>
                <Application Id="App1" Executable="App1\App1.exe" EntryPoint="Windows.FullTrustApplication">
                  <uap3:VisualElements DisplayName="App 1" Description="Desc" Square44x44Logo="Images\Missing.png" BackgroundColor="transparent" />
                </Application>
              </Applications>
            </Package>
            """;

        string path = CreateTempManifest(manifest);
        MockBuildEngine engine = new MockBuildEngine();
        ValidateAppxManifest missingLogoTask = new ValidateAppxManifest
        {
            ManifestPath = path,
            LayoutDir = layout,
            TreatWarningsAsErrors = true,
            ValidateSchema = "false",
            BuildEngine = engine,
        };

        Assert.False(missingLogoTask.Execute());
        Assert.Contains(engine.Errors, e => e.Code == "SHMX1011");

        File.WriteAllText(Path.Combine(layout, "Images", "Missing.targetsize-24_altform-unplated.png"), "png");
        MockBuildEngine okEngine = new MockBuildEngine();
        ValidateAppxManifest okTask = new ValidateAppxManifest
        {
            ManifestPath = path,
            LayoutDir = layout,
            TreatWarningsAsErrors = true,
            ValidateSchema = "false",
            BuildEngine = okEngine,
        };

        Assert.True(okTask.Execute());
        Assert.Empty(okEngine.Errors);
    }

    [Fact]
    public void SchemaValidation_DetectsInvalidElement_WhenWindowsSdkSchemasAvailable()
    {
        string badManifest = ValidManifest.Replace(
            "<Resources><Resource Language=\"en-us\" /></Resources>",
            "<Resources><BogusElement /></Resources>",
            StringComparison.Ordinal);

        string path = CreateTempManifest(badManifest);
        MockBuildEngine engine = new MockBuildEngine();
        ValidateAppxManifest task = new ValidateAppxManifest
        {
            ManifestPath = path,
            TreatWarningsAsErrors = true,
            ValidateSchema = "auto",
            BuildEngine = engine,
        };

        bool result = task.Execute();
        if (OperatingSystem.IsWindows() && Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", "Include")))
        {
            Assert.False(result);
            Assert.Contains(engine.Errors, e => e.Code == "SHMX1020");
        }
        else
        {
            Assert.True(result);
        }
    }

    [Fact]
    public void StoreManifestValidation_AcceptsValidAndRejectsInvalidStoreManifest()
    {
        string manifestPath = CreateTempManifest(ValidManifest);

        string validStorePath = Path.Combine(tempDir, "StoreManifest.valid.xml");
        File.WriteAllText(validStorePath, """
            <?xml version="1.0" encoding="utf-8"?>
            <StoreManifest xmlns="http://schemas.microsoft.com/appx/2015/StoreManifest">
              <ProductFeatures>
                <DeviceCompanionApplication />
              </ProductFeatures>
              <Dependencies>
                <DeviceArchitecture>x64</DeviceArchitecture>
                <DirectXFeatureLevel>DX11</DirectXFeatureLevel>
                <MinimumSystemMemory>4096</MinimumSystemMemory>
              </Dependencies>
            </StoreManifest>
            """);

        MockBuildEngine okEngine = new MockBuildEngine();
        ValidateAppxManifest okTask = new ValidateAppxManifest
        {
            ManifestPath = manifestPath,
            StoreManifestPath = validStorePath,
            TreatWarningsAsErrors = true,
            ValidateSchema = "false",
            BuildEngine = okEngine,
        };
        Assert.True(okTask.Execute());
        Assert.Empty(okEngine.Errors);

        string badStorePath = Path.Combine(tempDir, "StoreManifest.invalid.xml");
        File.WriteAllText(badStorePath, """
            <?xml version="1.0" encoding="utf-8"?>
            <StoreManifest xmlns="http://schemas.microsoft.com/appx/2015/StoreManifest">
              <Dependencies>
                <DeviceArchitecture>mips64</DeviceArchitecture>
                <MinimumSystemMemory>-1</MinimumSystemMemory>
              </Dependencies>
            </StoreManifest>
            """);

        MockBuildEngine badEngine = new MockBuildEngine();
        ValidateAppxManifest badTask = new ValidateAppxManifest
        {
            ManifestPath = manifestPath,
            StoreManifestPath = badStorePath,
            TreatWarningsAsErrors = true,
            ValidateSchema = "false",
            BuildEngine = badEngine,
        };
        Assert.False(badTask.Execute());
        Assert.Contains(badEngine.Errors, e => e.Code == "SHMX1021");
    }

    [Fact]
    public void SparsePackage_RequiresAllowExternalContent_AndResolvesExecutableInExternalLocation()
    {
        string layout = Path.Combine(tempDir, "sparse-layout");
        string externalDir = Path.Combine(tempDir, "external-bin");
        Directory.CreateDirectory(Path.Combine(layout, "Images"));
        Directory.CreateDirectory(externalDir);
        File.WriteAllText(Path.Combine(layout, "Images", "StoreLogo.png"), "png");
        File.WriteAllText(Path.Combine(layout, "Images", "Logo.png"), "png");
        File.WriteAllText(Path.Combine(externalDir, "ExternalApp.exe"), "exe");

        string missingFlagManifest = """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                     xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
                     xmlns:uap10="http://schemas.microsoft.com/appx/manifest/uap/windows10/10"
                     IgnorableNamespaces="uap uap10">
              <Identity Name="SparseApp" Publisher="CN=Test" Version="1.0.0.0" ProcessorArchitecture="x64" />
              <Properties>
                <DisplayName>Sparse App</DisplayName>
                <PublisherDisplayName>Test</PublisherDisplayName>
                <Logo>Images\StoreLogo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.19041.0" MaxVersionTested="10.0.26100.0" />
              </Dependencies>
              <Resources><Resource Language="en-us" /></Resources>
              <Applications>
                <Application Id="App1" Executable="ExternalApp.exe" EntryPoint="Windows.FullTrustApplication">
                  <uap:VisualElements DisplayName="App 1" Description="Sparse" Square150x150Logo="Images\Logo.png" Square44x44Logo="Images\Logo.png" BackgroundColor="transparent" />
                </Application>
              </Applications>
            </Package>
            """;

        string badPath = CreateTempManifest(missingFlagManifest);
        MockBuildEngine badEngine = new MockBuildEngine();
        ValidateAppxManifest badTask = new ValidateAppxManifest
        {
            ManifestPath = badPath,
            LayoutDir = layout,
            SparsePackageEnabled = true,
            ExternalLocation = externalDir,
            TreatWarningsAsErrors = true,
            ValidateSchema = "false",
            BuildEngine = badEngine,
        };
        Assert.False(badTask.Execute());
        Assert.Contains(badEngine.Errors, e => e.Code == "SHMX1012");

        string validSparseManifest = missingFlagManifest.Replace(
            "<Logo>Images\\StoreLogo.png</Logo>",
            "<Logo>Images\\StoreLogo.png</Logo><uap10:AllowExternalContent>true</uap10:AllowExternalContent>",
            StringComparison.Ordinal);
        string okPath = CreateTempManifest(validSparseManifest);
        MockBuildEngine okEngine = new MockBuildEngine();
        ValidateAppxManifest okTask = new ValidateAppxManifest
        {
            ManifestPath = okPath,
            LayoutDir = layout,
            SparsePackageEnabled = true,
            ExternalLocation = externalDir,
            TreatWarningsAsErrors = true,
            ValidateSchema = "false",
            BuildEngine = okEngine,
        };
        Assert.True(okTask.Execute());
        Assert.Empty(okEngine.Errors);
    }

    private string CreateTempManifest(string content)
    {
        string path = Path.Combine(tempDir, Path.GetRandomFileName() + ".xml");
        File.WriteAllText(path, content);
        return path;
    }
}