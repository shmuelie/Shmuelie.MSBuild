// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Utilities;
using NuGet.Packaging;
using NuGet.Versioning;

namespace Shmuelie.MSBuild.Publish.Tests;

public sealed class NugetPublishTests : IDisposable
{
    private readonly string tempDir;

    public NugetPublishTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMSBuildPublish_" + Guid.NewGuid().ToString("N"));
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
    public void Execute_Fails_WhenPackagePathsIsEmpty()
    {
        MockBuildEngine engine = new MockBuildEngine();
        using NugetPublish task = new NugetPublish
        {
            BuildEngine = engine,
            PackagePaths = [],
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Code == "SHMP1001");
    }

    [Fact]
    public void Execute_ReturnsFalse_WhenCancelledBeforeExecution()
    {
        MockBuildEngine engine = new MockBuildEngine();
        using NugetPublish task = new NugetPublish
        {
            BuildEngine = engine,
            PackagePaths = [new TaskItem(Path.Combine(tempDir, "pkg.nupkg"))],
        };

        task.Cancel();

        Assert.False(task.Execute());
    }

    [Fact]
    public void Execute_LogsErrorAndReturnsFalse_WhenPackageFileDoesNotExist()
    {
        string feedDir = Path.Combine(tempDir, "feed");
        Directory.CreateDirectory(feedDir);

        MockBuildEngine engine = new MockBuildEngine();
        using NugetPublish task = new NugetPublish
        {
            BuildEngine = engine,
            PackagePaths = [new TaskItem(Path.Combine(tempDir, "nonexistent.1.0.0.nupkg"))],
            Source = new TaskItem(feedDir),
        };

        bool result = task.Execute();

        Assert.False(result);
        Assert.NotEmpty(engine.Errors);
    }

    [Fact]
    public void Execute_PushesPackageToLocalFolderSource()
    {
        string packagePath = Path.Combine(tempDir, "Sample.TestPkg.1.0.0.nupkg");
        string contentFile = Path.Combine(tempDir, "readme.txt");
        File.WriteAllText(contentFile, "hello");

        PackageBuilder builder = new PackageBuilder
        {
            Id = "Sample.TestPkg",
            Version = new NuGetVersion("1.0.0"),
            Description = "Test package for NugetPublish",
        };
        builder.Authors.Add("Test");
        builder.Files.Add(new PhysicalPackageFile
        {
            SourcePath = contentFile,
            TargetPath = "readme.txt",
        });

        using (FileStream fs = File.Create(packagePath))
        {
            builder.Save(fs);
        }

        string feedDir = Path.Combine(tempDir, "local-feed");
        Directory.CreateDirectory(feedDir);

        MockBuildEngine engine = new MockBuildEngine
        {
            ProjectFileOfTaskNode = Path.Combine(tempDir, "test.csproj"),
        };

        using NugetPublish task = new NugetPublish
        {
            BuildEngine = engine,
            PackagePaths = [new TaskItem(packagePath)],
            Source = new TaskItem(feedDir),
            NoSymbols = true,
        };

        bool result = task.Execute();

        Assert.True(result);
        Assert.Empty(engine.Errors);
        Assert.True(File.Exists(Path.Combine(feedDir, "Sample.TestPkg.1.0.0.nupkg")));
    }
}