// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Utilities;
using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class DiscoverMsixWinRtExtensionsTests : IDisposable
{
    private readonly string tempDir;

    public DiscoverMsixWinRtExtensionsTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixWinRt_" + Guid.NewGuid().ToString("N"));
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
    public void Execute_InjectsInProcessAndOutOfProcessServersAndDeduplicatesClasses()
    {
        string manifestPath = Path.Combine(tempDir, "AppxManifest.xml");
        File.WriteAllText(manifestPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="WinRtPkg" Publisher="CN=Test" Version="1.0.0.0" ProcessorArchitecture="x64" />
            </Package>
            """);

        TaskItem inProc = new TaskItem("MyComponent");
        inProc.SetMetadata("ServerType", "InProcess");
        inProc.SetMetadata("Path", @"App\MyComponent.dll");
        inProc.SetMetadata("ActivatableClasses", "Contoso.Widget;Contoso.Gadget");
        inProc.SetMetadata("ThreadingModel", "both");

        TaskItem oop = new TaskItem("MyBackgroundServer");
        oop.SetMetadata("ServerType", "OutOfProcess");
        oop.SetMetadata("Path", @"Server\Server.exe");
        oop.SetMetadata("ActivatableClasses", "Contoso.BackgroundService;Contoso.Widget");
        oop.SetMetadata("Instancing", "singleInstance");

        MockBuildEngine engine = new MockBuildEngine();
        DiscoverMsixWinRtExtensions task = new DiscoverMsixWinRtExtensions
        {
            BuildEngine = engine,
            ManifestPath = manifestPath,
            WinRtServers = [inProc, oop],
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.Equal(2, task.InjectedServerCount);

        string updated = File.ReadAllText(manifestPath);
        Assert.Contains("windows.activatableClass.inProcessServer", updated, StringComparison.Ordinal);
        Assert.Contains("windows.activatableClass.outOfProcessServer", updated, StringComparison.Ordinal);
        Assert.Contains("ActivatableClassId=\"Contoso.Widget\"", updated, StringComparison.Ordinal);
        Assert.Contains("ActivatableClassId=\"Contoso.Gadget\"", updated, StringComparison.Ordinal);
        Assert.Contains("ActivatableClassId=\"Contoso.BackgroundService\"", updated, StringComparison.Ordinal);
        Assert.Equal(1, updated.Split("ActivatableClassId=\"Contoso.Widget\"").Length - 1);
    }
}