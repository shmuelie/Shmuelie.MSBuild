// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Utilities;
using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class ResolveMsixReferenceOutputsTests : IDisposable
{
    private readonly string tempDir;

    public ResolveMsixReferenceOutputsTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixRefOut_" + Guid.NewGuid().ToString("N"));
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
    public void Execute_ParsesUwpRecipeSkipsCollidingPriAndValidatesMinVersion()
    {
        string uwpDir = Path.Combine(tempDir, "UwpOut");
        Directory.CreateDirectory(uwpDir);
        string exeFile = Path.Combine(uwpDir, "UwpApp.exe");
        string priFile = Path.Combine(uwpDir, "resources.pri");
        string manifestFile = Path.Combine(uwpDir, "AppxManifest.xml");
        File.WriteAllText(exeFile, "exe");
        File.WriteAllText(priFile, "pri");
        File.WriteAllText(manifestFile, "<Package />");

        string recipePath = Path.Combine(uwpDir, "UwpApp.build.appxrecipe");
        File.WriteAllText(recipePath, """
            <?xml version="1.0" encoding="utf-8"?>
            <Project>
              <PropertyGroup>
                <TargetPlatformMinVersion>10.0.17763.0</TargetPlatformMinVersion>
              </PropertyGroup>
              <ItemGroup>
                <AppxManifest Include="AppxManifest.xml" />
                <AppxPackagedFile Include="UwpApp.exe">
                  <PackagePath>UwpApp\UwpApp.exe</PackagePath>
                </AppxPackagedFile>
                <AppxPackagedFile Include="resources.pri">
                  <PackagePath>resources.pri</PackagePath>
                </AppxPackagedFile>
              </ItemGroup>
            </Project>
            """);

        MockBuildEngine okEngine = new MockBuildEngine();
        ResolveMsixReferenceOutputs task = new ResolveMsixReferenceOutputs
        {
            BuildEngine = okEngine,
            AppxRecipeFiles = [new TaskItem(recipePath)],
            MainTargetPlatformMinVersion = "10.0.19041.0",
        };

        Assert.True(task.Execute());
        Assert.Empty(okEngine.Errors);
        Assert.Single(task.RecipePayloadFiles);
        Assert.Equal(@"UwpApp\UwpApp.exe", task.RecipePayloadFiles[0].GetMetadata("PackagePath"));
        Assert.Single(task.AdditionalManifests);

        // Higher referenced MinVersion than main MinVersion should fail
        MockBuildEngine badEngine = new MockBuildEngine();
        ResolveMsixReferenceOutputs badTask = new ResolveMsixReferenceOutputs
        {
            BuildEngine = badEngine,
            AppxRecipeFiles = [new TaskItem(recipePath)],
            MainTargetPlatformMinVersion = "10.0.15063.0",
        };
        Assert.False(badTask.Execute());
        Assert.Single(badEngine.Errors);
    }

    [Fact]
    public void Execute_DeduplicatesPayloadsAndSynthesizesEntryPointFragment()
    {
        string layout = Path.Combine(tempDir, "layout");
        Directory.CreateDirectory(Path.Combine(layout, "MainApp"));
        string exe = Path.Combine(layout, "MainApp", "MainApp.exe");
        File.WriteAllText(exe, "exe");

        string src1 = Path.Combine(tempDir, "a.txt");
        string src2 = Path.Combine(tempDir, "b.txt");
        File.WriteAllText(src1, "1");
        File.WriteAllText(src2, "2");

        TaskItem c1 = new TaskItem(src1);
        c1.SetMetadata("PackagePath", @"Data\config.txt");
        TaskItem c2 = new TaskItem(src2);
        c2.SetMetadata("PackagePath", @"Data/config.txt");

        string synthOut = Path.Combine(tempDir, "synth.xml");
        MockBuildEngine engine = new MockBuildEngine();
        ResolveMsixReferenceOutputs task = new ResolveMsixReferenceOutputs
        {
            BuildEngine = engine,
            CandidatePayloadFiles = [c1, c2],
            LayoutDir = layout,
            EntryPointProjectPath = @"..\MainApp\MainApp.csproj",
            EntryPointLayoutDir = "MainApp",
            EntryPointTrustLevel = "fullTrust",
            SynthesizedFragmentOutputPath = synthOut,
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.Single(task.DeduplicatedPayloadFiles);
        Assert.Contains(engine.Warnings, w => w.Code == "SHMX1022");
        Assert.Equal(synthOut, task.SynthesizedFragmentPath);

        string fragment = File.ReadAllText(synthOut);
        Assert.Contains("Id=\"MainApp\"", fragment, StringComparison.Ordinal);
        Assert.Contains("Executable=\"MainApp\\MainApp.exe\"", fragment, StringComparison.Ordinal);
        Assert.Contains("EntryPoint=\"Windows.FullTrustApplication\"", fragment, StringComparison.Ordinal);
    }
}