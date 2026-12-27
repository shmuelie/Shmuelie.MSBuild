// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class ResolveMsixPublishItemsTests
{
    [Fact]
    public void Execute_AppliesDefaultsAndSkipsReferencesWithoutLayoutDir()
    {
        string layoutDir = Path.Combine(Path.GetTempPath(), "msix-layout-test");
        TaskItem appRef = new TaskItem(@"..\App1\App1.csproj");
        appRef.SetMetadata("LayoutDir", "App1");

        TaskItem libRef = new TaskItem(@"..\Lib\Lib.csproj");

        MockBuildEngine engine = new MockBuildEngine();
        ResolveMsixPublishItems task = new ResolveMsixPublishItems
        {
            BuildEngine = engine,
            LayoutDir = layoutDir,
            Configuration = "Release",
            ProjectReferences = [appRef, libRef],
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.Empty(task.BuildCopyItems);

        ITaskItem item = Assert.Single(task.PublishItems);
        Assert.Equal(appRef.ItemSpec, item.ItemSpec);
        Assert.Equal("Publish", item.GetMetadata("PublishTarget"));
        string expectedPublishDir = Path.GetFullPath(Path.Combine(layoutDir, "App1")) + Path.DirectorySeparatorChar;
        Assert.Equal(expectedPublishDir, item.GetMetadata("EffectivePublishDir"));

        string props = item.GetMetadata("EffectiveProperties");
        Assert.Contains("Configuration=Release", props, StringComparison.Ordinal);
        Assert.Contains($"PublishDir={expectedPublishDir}", props, StringComparison.Ordinal);
        Assert.Contains("SelfContained=false", props, StringComparison.Ordinal);
        Assert.Contains("PublishSingleFile=false", props, StringComparison.Ordinal);
        Assert.DoesNotContain("RuntimeIdentifier=", props, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_SupportsRootLayoutDirDot()
    {
        string layoutDir = Path.Combine(Path.GetTempPath(), "msix-root-test");
        TaskItem appRef = new TaskItem(@"..\Entry\Entry.csproj");
        appRef.SetMetadata("LayoutDir", ".");

        ResolveMsixPublishItems task = new ResolveMsixPublishItems
        {
            BuildEngine = new MockBuildEngine(),
            LayoutDir = layoutDir,
            Configuration = "Release",
            DefaultRuntimeIdentifier = "win-x64",
            ProjectReferences = [appRef],
        };

        Assert.True(task.Execute());
        ITaskItem item = Assert.Single(task.PublishItems);
        string expectedRoot = Path.GetFullPath(layoutDir) + Path.DirectorySeparatorChar;
        Assert.Equal(expectedRoot, item.GetMetadata("EffectivePublishDir"));
        Assert.Contains("RuntimeIdentifier=win-x64", item.GetMetadata("EffectiveProperties"), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_RespectsPerReferenceOverridesAndNativeAotSelfContained()
    {
        string layoutDir = Path.Combine(Path.GetTempPath(), "msix-overrides-test");
        TaskItem aotRef = new TaskItem(@"..\Cli\Cli.csproj");
        aotRef.SetMetadata("LayoutDir", "Cli");
        aotRef.SetMetadata("PublishAot", "true");
        aotRef.SetMetadata("RuntimeIdentifier", "win-arm64");
        aotRef.SetMetadata("TargetFramework", "net10.0");
        aotRef.SetMetadata("AdditionalProperties", "InvariantGlobalization=true;StripSymbols=true");

        TaskItem r2rRef = new TaskItem(@"..\Gui\Gui.csproj");
        r2rRef.SetMetadata("LayoutDir", "Gui");
        r2rRef.SetMetadata("SelfContained", "true");
        r2rRef.SetMetadata("PublishReadyToRun", "true");
        r2rRef.SetMetadata("PublishTrimmed", "true");
        r2rRef.SetMetadata("PublishSingleFile", "true");

        ResolveMsixPublishItems task = new ResolveMsixPublishItems
        {
            BuildEngine = new MockBuildEngine(),
            LayoutDir = layoutDir,
            Configuration = "Release",
            ProjectReferences = [aotRef, r2rRef],
        };

        Assert.True(task.Execute());
        Assert.Equal(2, task.PublishItems.Length);

        string aotProps = task.PublishItems[0].GetMetadata("EffectiveProperties");
        Assert.Contains("RuntimeIdentifier=win-arm64", aotProps, StringComparison.Ordinal);
        Assert.Contains("SelfContained=true", aotProps, StringComparison.Ordinal);
        Assert.Contains("PublishAot=true", aotProps, StringComparison.Ordinal);
        Assert.DoesNotContain("PublishSingleFile=", aotProps, StringComparison.Ordinal);
        Assert.Contains("TargetFramework=net10.0", aotProps, StringComparison.Ordinal);
        Assert.Contains("InvariantGlobalization=true;StripSymbols=true", aotProps, StringComparison.Ordinal);

        string r2rProps = task.PublishItems[1].GetMetadata("EffectiveProperties");
        Assert.Contains("SelfContained=true", r2rProps, StringComparison.Ordinal);
        Assert.Contains("PublishReadyToRun=true", r2rProps, StringComparison.Ordinal);
        Assert.Contains("PublishTrimmed=true", r2rProps, StringComparison.Ordinal);
        Assert.Contains("PublishSingleFile=true", r2rProps, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_BundleModeOverridesItemRidUnlessIgnored()
    {
        string layoutDir = Path.Combine(Path.GetTempPath(), "msix-bundle-rid");
        TaskItem normalRef = new TaskItem(@"..\App\App.csproj");
        normalRef.SetMetadata("LayoutDir", "App");
        normalRef.SetMetadata("RuntimeIdentifier", "win-x64");

        TaskItem pinnedRef = new TaskItem(@"..\Pinned\Pinned.csproj");
        pinnedRef.SetMetadata("LayoutDir", "Pinned");
        pinnedRef.SetMetadata("RuntimeIdentifier", "win-x86");
        pinnedRef.SetMetadata("IgnoreBundleRuntimeIdentifier", "true");

        ResolveMsixPublishItems task = new ResolveMsixPublishItems
        {
            BuildEngine = new MockBuildEngine(),
            LayoutDir = layoutDir,
            Configuration = "Release",
            DefaultRuntimeIdentifier = "win-arm64",
            ForceRuntimeIdentifier = true,
            ProjectReferences = [normalRef, pinnedRef],
        };

        Assert.True(task.Execute());
        Assert.Contains("RuntimeIdentifier=win-arm64", task.PublishItems[0].GetMetadata("EffectiveProperties"), StringComparison.Ordinal);
        Assert.Contains("RuntimeIdentifier=win-x86", task.PublishItems[1].GetMetadata("EffectiveProperties"), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_RoutesVcxprojAndExplicitBuildTargetToBuildCopyItems()
    {
        string layoutDir = Path.Combine(Path.GetTempPath(), "msix-native");
        TaskItem nativeRef = new TaskItem(@"..\Native\Native.vcxproj");
        nativeRef.SetMetadata("LayoutDir", "Native");
        nativeRef.SetMetadata("AdditionalProperties", "Platform=x64");

        TaskItem customBuildRef = new TaskItem(@"..\Helper\Helper.csproj");
        customBuildRef.SetMetadata("LayoutDir", "Helper");
        customBuildRef.SetMetadata("PublishTarget", "Build");

        TaskItem skippedRef = new TaskItem(@"..\Skipped\Skipped.csproj");
        skippedRef.SetMetadata("LayoutDir", "Skipped");
        skippedRef.SetMetadata("PublishTarget", "None");

        ResolveMsixPublishItems task = new ResolveMsixPublishItems
        {
            BuildEngine = new MockBuildEngine(),
            LayoutDir = layoutDir,
            Configuration = "Release",
            DefaultRuntimeIdentifier = "win-x64",
            ProjectReferences = [nativeRef, customBuildRef, skippedRef],
        };

        Assert.True(task.Execute());
        Assert.Empty(task.PublishItems);
        Assert.Equal(2, task.BuildCopyItems.Length);

        Assert.Equal("Build", task.BuildCopyItems[0].GetMetadata("PublishTarget"));
        Assert.Contains("Platform=x64", task.BuildCopyItems[0].GetMetadata("EffectiveProperties"), StringComparison.Ordinal);
        Assert.DoesNotContain("RuntimeIdentifier=", task.BuildCopyItems[0].GetMetadata("EffectiveProperties"), StringComparison.Ordinal);

        Assert.Equal("Build", task.BuildCopyItems[1].GetMetadata("PublishTarget"));
        Assert.Contains("RuntimeIdentifier=win-x64", task.BuildCopyItems[1].GetMetadata("EffectiveProperties"), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_RejectsLayoutDirOutsideLayoutRoot()
    {
        string layoutDir = Path.Combine(Path.GetTempPath(), "msix-escape");
        TaskItem badRef = new TaskItem(@"..\App\App.csproj");
        badRef.SetMetadata("LayoutDir", @"..\escaped");

        MockBuildEngine engine = new MockBuildEngine();
        ResolveMsixPublishItems task = new ResolveMsixPublishItems
        {
            BuildEngine = engine,
            LayoutDir = layoutDir,
            ProjectReferences = [badRef],
        };

        Assert.False(task.Execute());
        Assert.NotEmpty(engine.Errors);
    }

    [Fact]
    public void Execute_SuppressesNeutralAndAnyCpuRuntimeIdentifiers()
    {
        string layoutDir = Path.Combine(Path.GetTempPath(), "msix-neutral");
        TaskItem appRef = new TaskItem(@"..\App\App.csproj");
        appRef.SetMetadata("LayoutDir", "App");

        ResolveMsixPublishItems task = new ResolveMsixPublishItems
        {
            BuildEngine = new MockBuildEngine(),
            LayoutDir = layoutDir,
            Configuration = "Release",
            DefaultRuntimeIdentifier = "win-neutral",
            ForceRuntimeIdentifier = true,
            ProjectReferences = [appRef],
        };

        Assert.True(task.Execute());
        Assert.Single(task.PublishItems);
        Assert.DoesNotContain("RuntimeIdentifier=", task.PublishItems[0].GetMetadata("EffectiveProperties"), StringComparison.Ordinal);
    }
}