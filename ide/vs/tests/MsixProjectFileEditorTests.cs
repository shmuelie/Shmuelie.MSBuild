// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Text.Json;
using Shmuelie.MSBuild.MsixPackaging.VisualStudio;
using Xunit;

namespace Shmuelie.MSBuild.MsixPackaging.VisualStudio.Tests;

public sealed class MsixProjectFileEditorTests
{
    [Fact]
    public void ReadAndWriteItems_RoundTripsProjectReferencesAndMsixContent()
    {
        string xml = """
            <Project Sdk="Shmuelie.MSBuild.MsixPackaging/1.1.0">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <MsixFileName>Demo</MsixFileName>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="..\AppA\AppA.csproj" LayoutDir="AppA" PublishAot="true" />
                <MsixContent Include="docs\LICENSE.txt" PackagePath="LICENSE.txt" />
              </ItemGroup>
            </Project>
            """;

        (IReadOnlyList<MsixProjectReferenceItem> refs, IReadOnlyList<MsixContentItem> contents) = MsixProjectFileEditor.ReadItems(xml);
        Assert.Single(refs);
        Assert.Equal("AppA", refs[0].LayoutDir);
        Assert.True(refs[0].PublishAot);
        Assert.Single(contents);
        Assert.Equal("LICENSE.txt", contents[0].PackagePath);

        string updated = MsixProjectFileEditor.WriteItems(
            xml,
            [
                refs[0],
                new MsixProjectReferenceItem(@"..\Helper\Helper.csproj", "Helper", publishTarget: "Build", selfContained: false),
            ],
            [
                contents[0],
                new MsixContentItem(@"assets\defaults.json", @"Config\defaults.json"),
            ]);

        (IReadOnlyList<MsixProjectReferenceItem> reloadedRefs, IReadOnlyList<MsixContentItem> reloadedContents) = MsixProjectFileEditor.ReadItems(updated);
        Assert.Equal(2, reloadedRefs.Count);
        Assert.Equal("Build", reloadedRefs[1].PublishTarget);
        Assert.False(reloadedRefs[1].SelfContained);
        Assert.Equal(2, reloadedContents.Count);
        Assert.Equal(@"Config\defaults.json", reloadedContents[1].PackagePath);
    }

    [Fact]
    public void GenerateLaunchSettingsJson_CreatesValidMultiAppMsixProfiles()
    {
        string json = MsixProjectFileEditor.GenerateLaunchSettingsJson(
            "SampleSuite",
            ["ConsoleApp", "WpfApp"],
            @"..\WpfApp\WpfApp.csproj");

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement profiles = doc.RootElement.GetProperty("profiles");
        Assert.Equal("MsixPackage", profiles.GetProperty("SampleSuite — ConsoleApp (Package)").GetProperty("commandName").GetString());
        Assert.Equal("WpfApp", profiles.GetProperty("SampleSuite — WpfApp (Package)").GetProperty("msixLaunchApplicationId").GetString());
    }

    [Fact]
    public void VisualStudioActions_CoverAllSixLifecycleCommands()
    {
        Assert.Equal(6, MsixVisualStudioActions.Commands.Count);
        MsixLifecycleCommandSpec bundle = Assert.Single(MsixVisualStudioActions.Commands, c => c.Target == "BundleMsix");
        string args = bundle.BuildArguments("Demo.msbuildproj", "Release");
        Assert.Contains("-t:BundleMsix", args);
        Assert.Contains("-p:MsixBundleEnabled=true", args);
    }
}