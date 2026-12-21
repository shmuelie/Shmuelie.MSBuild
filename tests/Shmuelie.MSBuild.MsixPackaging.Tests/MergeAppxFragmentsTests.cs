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
                     xmlns:uap5="http://schemas.microsoft.com/appx/manifest/uap/windows10/5">
              <Identity Name="SamplePkg" Publisher="CN=Test" Version="1.0.0.0" ProcessorArchitecture="x64" />
              <Properties>
                <DisplayName>Sample</DisplayName>
                <Logo>Images\StoreLogo.png</Logo>
              </Properties>
              <Dependencies>
                <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
                <!-- APPX_DEPENDENCIES_INSERTED_HERE -->
              </Dependencies>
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
        File.WriteAllText(plainFrag, """<Application Id="PlainApp" Executable="Plain\Plain.exe" EntryPoint="Windows.FullTrustApplication" />""");
        File.WriteAllText(structuredFrag, """
            <AppxFragment>
              <Application Id="StructuredApp" Executable="Struct\Struct.exe" EntryPoint="Windows.FullTrustApplication" />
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
}