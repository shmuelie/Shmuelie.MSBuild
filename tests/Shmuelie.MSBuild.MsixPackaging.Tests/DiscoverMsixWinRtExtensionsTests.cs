// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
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

    [Fact]
    public void Execute_AutoHarvestsWinmdClassesAndResolvesSiblingImplementationDll()
    {
        string layoutDir = Path.Combine(tempDir, "layout");
        string compDir = Path.Combine(layoutDir, "NativeComp");
        Directory.CreateDirectory(compDir);

        string manifestPath = Path.Combine(layoutDir, "AppxManifest.xml");
        File.WriteAllText(manifestPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Identity Name="HarvestPkg" Publisher="CN=Test" Version="1.0.0.0" ProcessorArchitecture="x64" />
            </Package>
            """);

        string winmdPath = Path.Combine(compDir, "Contoso.Runtime.winmd");
        string dllPath = Path.Combine(compDir, "Contoso.Runtime.dll");
        CreateSyntheticWinmd(winmdPath, "Contoso.Runtime", "SensorClient");
        File.WriteAllText(dllPath, "dll");

        MockBuildEngine engine = new MockBuildEngine();
        DiscoverMsixWinRtExtensions task = new DiscoverMsixWinRtExtensions
        {
            BuildEngine = engine,
            ManifestPath = manifestPath,
            LayoutDir = layoutDir,
            HarvestWinmdRegistration = true,
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.Equal(1, task.InjectedServerCount);
        Assert.Equal(1, task.HarvestedClassCount);

        string updated = File.ReadAllText(manifestPath);
        Assert.Contains("<Path>NativeComp\\Contoso.Runtime.dll</Path>", updated, StringComparison.Ordinal);
        Assert.Contains("ActivatableClassId=\"Contoso.Runtime.SensorClient\"", updated, StringComparison.Ordinal);
    }

    private static void CreateSyntheticWinmd(string path, string typeNamespace, string typeName)
    {
        MetadataBuilder metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString(Path.GetFileName(path)), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddAssembly(
            metadata.GetOrAddString(Path.GetFileNameWithoutExtension(path)),
            new Version(1, 0, 0, 0),
            default,
            default,
            AssemblyFlags.WindowsRuntime,
            AssemblyHashAlgorithm.Sha1);

        AssemblyReferenceHandle mscorlibRef = metadata.AddAssemblyReference(
            metadata.GetOrAddString("mscorlib"),
            new Version(4, 0, 0, 0),
            default,
            default,
            default,
            default);
        TypeReferenceHandle objectRef = metadata.AddTypeReference(
            mscorlibRef,
            metadata.GetOrAddString("System"),
            metadata.GetOrAddString("Object"));

        metadata.AddTypeDefinition(default, default, metadata.GetOrAddString("<Module>"), default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        metadata.AddTypeDefinition(
            TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed | TypeAttributes.WindowsRuntime,
            metadata.GetOrAddString(typeNamespace),
            metadata.GetOrAddString(typeName),
            objectRef,
            MetadataTokens.FieldDefinitionHandle(1),
            MetadataTokens.MethodDefinitionHandle(1));

        ManagedPEBuilder peBuilder = new ManagedPEBuilder(
            PEHeaderBuilder.CreateLibraryHeader(),
            new MetadataRootBuilder(metadata),
            new BlobBuilder());
        BlobBuilder peBlob = new BlobBuilder();
        peBuilder.Serialize(peBlob);
        using FileStream fs = File.Create(path);
        peBlob.WriteContentTo(fs);
    }
}