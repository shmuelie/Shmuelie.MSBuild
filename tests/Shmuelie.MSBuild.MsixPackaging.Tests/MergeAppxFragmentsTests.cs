// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Text;
using Microsoft.Build.Utilities;
using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class MergeAppxFragmentsTests : IDisposable
{
    private readonly string tempDir;

    public MergeAppxFragmentsTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixMerge_" + Guid.NewGuid().ToString("N"));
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
    public void IsValidMsixVersion_ValidVersion_ReturnsTrue()
    {
        Assert.True(MergeAppxFragments.IsValidMsixVersion("1.0.0.0"));
        Assert.True(MergeAppxFragments.IsValidMsixVersion("10.20.30.40"));
        Assert.True(MergeAppxFragments.IsValidMsixVersion("65535.65535.65535.65535"));
    }

    [Fact]
    public void IsValidMsixVersion_InvalidVersion_ReturnsFalse()
    {
        Assert.False(MergeAppxFragments.IsValidMsixVersion("1.0.0"));
        Assert.False(MergeAppxFragments.IsValidMsixVersion("1.0.0.0.0"));
        Assert.False(MergeAppxFragments.IsValidMsixVersion("1.0.0.abc"));
        Assert.False(MergeAppxFragments.IsValidMsixVersion(string.Empty));
    }

    [Fact]
    public void IsStructuredFragment_WithAppxFragmentRoot_ReturnsTrue()
    {
        Assert.True(MergeAppxFragments.IsStructuredFragment("<AppxFragment><Application /></AppxFragment>"));
    }

    [Fact]
    public void IsStructuredFragment_WithPlainApplication_ReturnsFalse()
    {
        Assert.False(MergeAppxFragments.IsStructuredFragment("<Application Id=\"App1\" />"));
    }

    [Fact]
    public void PatchAttribute_PatchesVersionInIdentityElement()
    {
        string xml = "<Package><Identity Name=\"Test\" Version=\"1.0.0.0\" ProcessorArchitecture=\"x64\" /></Package>";
        string result = MergeAppxFragments.PatchAttribute(xml, "Version", "2.0.0.0");
        Assert.Contains("Version=\"2.0.0.0\"", result, StringComparison.Ordinal);
        Assert.DoesNotContain("Version=\"1.0.0.0\"", result, StringComparison.Ordinal);
    }

    [Fact]
    public void PatchAttribute_PatchesArchitectureInIdentityElement()
    {
        string xml = "<Package><Identity Name=\"Test\" Version=\"1.0.0.0\" ProcessorArchitecture=\"x64\" /></Package>";
        string result = MergeAppxFragments.PatchAttribute(xml, "ProcessorArchitecture", "arm64");
        Assert.Contains("ProcessorArchitecture=\"arm64\"", result, StringComparison.Ordinal);
        Assert.DoesNotContain("ProcessorArchitecture=\"x64\"", result, StringComparison.Ordinal);
    }

    [Fact]
    public void PatchAttribute_NoIdentityElement_ReturnsUnchanged()
    {
        string xml = "<Package><Properties><DisplayName>Test</DisplayName></Properties></Package>";
        string result = MergeAppxFragments.PatchAttribute(xml, "Version", "2.0.0.0");
        Assert.Equal(xml, result);
    }

    [Fact]
    public void AppendIndented_AppendsWithIndentation()
    {
        StringBuilder sb = new StringBuilder();
        MergeAppxFragments.AppendIndented(sb, "<Application Id=\"App1\" />");
        Assert.Contains("    <Application Id=\"App1\" />", sb.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_MergesPlainAndStructuredFragments_AndStampsIdentity()
    {
        string baseManifest = """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                     xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
                     xmlns:uap5="http://schemas.microsoft.com/appx/manifest/uap/windows10/5"
                     IgnorableNamespaces="uap uap5">
              <Identity Name="SamplePkg" Publisher="CN=Test" Version="1.0.0.0" ProcessorArchitecture="x64" />
              <Properties>
                <DisplayName>Sample</DisplayName>
                <PublisherDisplayName>Test</PublisherDisplayName>
                <Logo>Images\StoreLogo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
                <!-- APPX_DEPENDENCIES_INSERTED_HERE -->
              </Dependencies>
              <Resources>
                <Resource Language="en-us" />
              </Resources>
              <Applications>
                <!-- APPX_FRAGMENTS_INSERTED_HERE -->
              </Applications>
              <Extensions>
                <!-- APPX_EXTENSIONS_INSERTED_HERE -->
              </Extensions>
              <Capabilities>
                <!-- APPX_CAPABILITIES_INSERTED_HERE -->
              </Capabilities>
            </Package>
            """;

        string basePath = Path.Combine(tempDir, "Package.base.appxmanifest");
        string plainFrag = Path.Combine(tempDir, "a-plain.xml");
        string structuredFrag = Path.Combine(tempDir, "b-structured.xml");
        string outputPath = Path.Combine(tempDir, "out", "AppxManifest.xml");

        File.WriteAllText(basePath, baseManifest);
        File.WriteAllText(plainFrag, """
            <Application Id="PlainApp" Executable="Plain\Plain.exe" EntryPoint="Windows.FullTrustApplication">
              <uap:VisualElements DisplayName="Plain" Description="Plain" Square150x150Logo="Images\Logo.png" Square44x44Logo="Images\Logo.png" BackgroundColor="transparent" />
            </Application>
            """);
        File.WriteAllText(structuredFrag, """
            <AppxFragment>
              <Application Id="StructuredApp" Executable="Struct\Struct.exe" EntryPoint="Windows.FullTrustApplication">
                <uap:VisualElements DisplayName="Struct" Description="Struct" Square150x150Logo="Images\Logo.png" Square44x44Logo="Images\Logo.png" BackgroundColor="transparent" />
              </Application>
              <Capability Name="internetClient" />
              <uap5:Extension Category="windows.appExecutionAlias" />
            </AppxFragment>
            """);

        MockBuildEngine engine = new MockBuildEngine();
        MergeAppxFragments task = new MergeAppxFragments
        {
            BuildEngine = engine,
            BaseManifestPath = basePath,
            FragmentPaths = [new TaskItem(structuredFrag), new TaskItem(plainFrag)],
            OutputPath = outputPath,
            PackageVersion = "2.3.4.0",
            TargetArchitecture = "arm64",
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.True(File.Exists(outputPath));

        string merged = File.ReadAllText(outputPath);
        Assert.Contains("Version=\"2.3.4.0\"", merged, StringComparison.Ordinal);
        Assert.Contains("ProcessorArchitecture=\"arm64\"", merged, StringComparison.Ordinal);
        Assert.Contains("Id=\"PlainApp\"", merged, StringComparison.Ordinal);
        Assert.Contains("Id=\"StructuredApp\"", merged, StringComparison.Ordinal);
        Assert.Contains("Name=\"internetClient\"", merged, StringComparison.Ordinal);
        Assert.Contains("windows.appExecutionAlias", merged, StringComparison.Ordinal);

        ValidateAppxManifest validate = new ValidateAppxManifest
        {
            BuildEngine = engine,
            ManifestPath = outputPath,
            ValidateSchema = "false",
            TreatWarningsAsErrors = true,
        };
        Assert.True(validate.Execute());
    }

    [Fact]
    public void Execute_Fails_WhenBaseManifestMissingOrMarkerAbsentOrVersionInvalid()
    {
        MockBuildEngine engine = new MockBuildEngine();
        MergeAppxFragments missingTask = new MergeAppxFragments
        {
            BuildEngine = engine,
            BaseManifestPath = Path.Combine(tempDir, "missing.xml"),
            OutputPath = Path.Combine(tempDir, "out.xml"),
        };
        Assert.False(missingTask.Execute());

        string noMarkerPath = Path.Combine(tempDir, "nomarker.xml");
        File.WriteAllText(noMarkerPath, "<Package />");
        MergeAppxFragments noMarkerTask = new MergeAppxFragments
        {
            BuildEngine = engine,
            BaseManifestPath = noMarkerPath,
            OutputPath = Path.Combine(tempDir, "out.xml"),
        };
        Assert.False(noMarkerTask.Execute());

        string withMarkerPath = Path.Combine(tempDir, "withmarker.xml");
        File.WriteAllText(withMarkerPath, "<Package><!-- APPX_FRAGMENTS_INSERTED_HERE --></Package>");
        MergeAppxFragments invalidVersionTask = new MergeAppxFragments
        {
            BuildEngine = engine,
            BaseManifestPath = withMarkerPath,
            OutputPath = Path.Combine(tempDir, "out.xml"),
            PackageVersion = "1.2.3",
        };
        Assert.False(invalidVersionTask.Execute());
    }

    [Theory]
    [InlineData("1.2", "1.2.0.0")]
    [InlineData("1.2.3", "1.2.3.0")]
    [InlineData("1.2.3-preview.1", "1.2.3.0")]
    [InlineData("1.2.3+deadbeef", "1.2.3.0")]
    [InlineData("1.2.3.4", "1.2.3.4")]
    public void TryNormalizeToFourPartVersion_NormalizesValidInputs(string input, string expected)
    {
        Assert.True(MergeAppxFragments.TryNormalizeToFourPartVersion(input, out string actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1.2.3.4.5")]
    [InlineData("1.2.abc")]
    [InlineData("70000.0.0.0")]
    public void TryNormalizeToFourPartVersion_RejectsInvalidInputs(string input)
    {
        Assert.False(MergeAppxFragments.TryNormalizeToFourPartVersion(input, out _));
    }

    [Fact]
    public void Execute_AutoDerivesVersion_IncrementsRevision_AndSubstitutesTokens()
    {
        string basePath = Path.Combine(tempDir, "base.xml");
        string outputPath = Path.Combine(tempDir, "out.xml");
        string revisionFile = Path.Combine(tempDir, "rev.txt");
        File.WriteAllText(basePath, """
            <Package>
              <Identity Name="$(PkgName)" Publisher="CN=$Pub$" Version="0.0.0.0" />
              <Applications><!-- APPX_FRAGMENTS_INSERTED_HERE --></Applications>
            </Package>
            """);

        TaskItem nameToken = new TaskItem("PkgName");
        nameToken.SetMetadata("Value", "MyTokenApp");
        TaskItem pubToken = new TaskItem("Pub");
        pubToken.SetMetadata("Value", "TokenPublisher");

        MockBuildEngine engine = new MockBuildEngine();
        MergeAppxFragments first = new MergeAppxFragments
        {
            BuildEngine = engine,
            BaseManifestPath = basePath,
            OutputPath = outputPath,
            SourceVersion = "3.4.5-rc.1",
            AutoDeriveVersion = true,
            AutoIncrementRevision = true,
            RevisionFilePath = revisionFile,
            ManifestTokens = [nameToken, pubToken],
        };

        Assert.True(first.Execute());
        Assert.Equal("3.4.5.0", first.EffectivePackageVersion);
        string firstXml = File.ReadAllText(outputPath);
        Assert.Contains("Name=\"MyTokenApp\"", firstXml, StringComparison.Ordinal);
        Assert.Contains("Publisher=\"CN=TokenPublisher\"", firstXml, StringComparison.Ordinal);
        Assert.Contains("Version=\"3.4.5.0\"", firstXml, StringComparison.Ordinal);

        MergeAppxFragments second = new MergeAppxFragments
        {
            BuildEngine = engine,
            BaseManifestPath = basePath,
            OutputPath = outputPath,
            SourceVersion = "3.4.5",
            AutoDeriveVersion = true,
            AutoIncrementRevision = true,
            RevisionFilePath = revisionFile,
        };

        Assert.True(second.Execute());
        Assert.Equal("3.4.5.1", second.EffectivePackageVersion);
        Assert.Contains("Version=\"3.4.5.1\"", File.ReadAllText(outputPath), StringComparison.Ordinal);

        MergeAppxFragments disabled = new MergeAppxFragments
        {
            BuildEngine = engine,
            BaseManifestPath = basePath,
            OutputPath = outputPath,
            SourceVersion = "9.9.9",
            AutoDeriveVersion = false,
        };

        Assert.True(disabled.Execute());
        Assert.Null(disabled.EffectivePackageVersion);
        Assert.Contains("Version=\"0.0.0.0\"", File.ReadAllText(outputPath), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_AppliesStoreAssociationMetadata()
    {
        string basePath = Path.Combine(tempDir, "base-store.xml");
        string assocPath = Path.Combine(tempDir, "Package.StoreAssociation.xml");
        string outputPath = Path.Combine(tempDir, "out-store.xml");

        File.WriteAllText(basePath, """
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="LocalName" Publisher="CN=Local" Version="1.0.0.0" />
              <Properties>
                <DisplayName>Local Display</DisplayName>
                <PublisherDisplayName>Local Pub</PublisherDisplayName>
              </Properties>
              <Applications><!-- APPX_FRAGMENTS_INSERTED_HERE --></Applications>
            </Package>
            """);

        File.WriteAllText(assocPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <StoreAssociation xmlns="http://schemas.microsoft.com/appx/2010/storeassociation">
              <Publisher>CN=12345678-ABCD-1234-ABCD-1234567890AB</Publisher>
              <PublisherDisplayName>Partner Center Publisher</PublisherDisplayName>
              <ProductReservedInfo>
                <MainPackageIdentityName>12345Partner.MyStoreApp</MainPackageIdentityName>
                <ReservedNames>
                  <ReservedName>My Store App</ReservedName>
                </ReservedNames>
              </ProductReservedInfo>
            </StoreAssociation>
            """);

        MergeAppxFragments task = new MergeAppxFragments
        {
            BuildEngine = new MockBuildEngine(),
            BaseManifestPath = basePath,
            StoreAssociationPath = assocPath,
            OutputPath = outputPath,
        };

        Assert.True(task.Execute());
        string merged = File.ReadAllText(outputPath);
        Assert.Contains("Name=\"12345Partner.MyStoreApp\"", merged, StringComparison.Ordinal);
        Assert.Contains("Publisher=\"CN=12345678-ABCD-1234-ABCD-1234567890AB\"", merged, StringComparison.Ordinal);
        Assert.Contains("<PublisherDisplayName>Partner Center Publisher</PublisherDisplayName>", merged, StringComparison.Ordinal);
        Assert.Contains("<DisplayName>My Store App</DisplayName>", merged, StringComparison.Ordinal);
    }
}