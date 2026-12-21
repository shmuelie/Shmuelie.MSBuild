// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Utilities;

namespace Shmuelie.MSBuild.Compression.Tests;

public sealed class ArchiveDirectoryTests : IDisposable
{
    private readonly string tempDir;

    public ArchiveDirectoryTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMSBuildComp_" + Guid.NewGuid().ToString("N"));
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
    public void Execute_CreatesZipArchive_AndCanBeExtracted()
    {
        string sourceDir = Path.Combine(tempDir, "src");
        Directory.CreateDirectory(Path.Combine(sourceDir, "nested"));
        File.WriteAllText(Path.Combine(sourceDir, "hello.txt"), "hello world");
        File.WriteAllText(Path.Combine(sourceDir, "nested", "data.txt"), "nested content");

        string zipPath = Path.Combine(tempDir, "out", "archive.zip");
        MockBuildEngine engine = new MockBuildEngine();
        ArchiveDirectory task = new ArchiveDirectory
        {
            BuildEngine = engine,
            SourceDirectory = new TaskItem(sourceDir),
            DestinationFile = new TaskItem(zipPath),
        };

        bool result = task.Execute();

        Assert.True(result);
        Assert.Empty(engine.Errors);
        Assert.True(File.Exists(zipPath));
        Assert.Equal(1, engine.YieldCount);
        Assert.Equal(1, engine.ReacquireCount);

        string extractDir = Path.Combine(tempDir, "extracted");
        using ExtractArchive extractTask = new ExtractArchive
        {
            BuildEngine = engine,
            SourceFiles = [new TaskItem(zipPath)],
            DestinationFolder = new TaskItem(extractDir),
        };

        Assert.True(extractTask.Execute());
        Assert.Equal("hello world", File.ReadAllText(Path.Combine(extractDir, "hello.txt")));
        Assert.Equal("nested content", File.ReadAllText(Path.Combine(extractDir, "nested", "data.txt")));
    }

    [Fact]
    public void Execute_CreatesTarGZipArchive_CaseInsensitiveParameters()
    {
        string sourceDir = Path.Combine(tempDir, "src");
        Directory.CreateDirectory(sourceDir);
        File.WriteAllText(Path.Combine(sourceDir, "item.txt"), "tar gzip payload");

        string tarGzPath = Path.Combine(tempDir, "archive.tar.gz");
        MockBuildEngine engine = new MockBuildEngine();
        ArchiveDirectory task = new ArchiveDirectory
        {
            BuildEngine = engine,
            SourceDirectory = new TaskItem(sourceDir),
            DestinationFile = new TaskItem(tarGzPath),
            ArchiveFormat = "tar",
            CompressionFormat = "gzip",
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.True(File.Exists(tarGzPath));

        string extractDir = Path.Combine(tempDir, "extracted-tar");
        using ExtractArchive extractTask = new ExtractArchive
        {
            BuildEngine = engine,
            SourceFiles = [new TaskItem(tarGzPath)],
            DestinationFolder = new TaskItem(extractDir),
        };

        Assert.True(extractTask.Execute());
        Assert.Equal("tar gzip payload", File.ReadAllText(Path.Combine(extractDir, "item.txt")));
    }

    [Fact]
    public void Execute_Fails_WhenDestinationExistsAndOverwriteIsFalse()
    {
        string sourceDir = Path.Combine(tempDir, "src");
        Directory.CreateDirectory(sourceDir);
        File.WriteAllText(Path.Combine(sourceDir, "a.txt"), "a");

        string zipPath = Path.Combine(tempDir, "existing.zip");
        File.WriteAllText(zipPath, "existing");

        MockBuildEngine engine = new MockBuildEngine();
        ArchiveDirectory task = new ArchiveDirectory
        {
            BuildEngine = engine,
            SourceDirectory = new TaskItem(sourceDir),
            DestinationFile = new TaskItem(zipPath),
            Overwrite = false,
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Code == "SHMC1012");
    }

    [Fact]
    public void Execute_OverwritesDestination_WhenOverwriteIsTrue()
    {
        string sourceDir = Path.Combine(tempDir, "src");
        Directory.CreateDirectory(sourceDir);
        File.WriteAllText(Path.Combine(sourceDir, "a.txt"), "updated");

        string zipPath = Path.Combine(tempDir, "existing.zip");
        File.WriteAllText(zipPath, "stale");

        MockBuildEngine engine = new MockBuildEngine();
        ArchiveDirectory task = new ArchiveDirectory
        {
            BuildEngine = engine,
            SourceDirectory = new TaskItem(sourceDir),
            DestinationFile = new TaskItem(zipPath),
            Overwrite = true,
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
    }

    [Fact]
    public void Execute_Fails_WhenSourceDirectoryMissing()
    {
        MockBuildEngine engine = new MockBuildEngine();
        ArchiveDirectory task = new ArchiveDirectory
        {
            BuildEngine = engine,
            SourceDirectory = new TaskItem(Path.Combine(tempDir, "missing")),
            DestinationFile = new TaskItem(Path.Combine(tempDir, "out.zip")),
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Code == "SHMC1011");
    }

    [Theory]
    [InlineData("Rar", "Deflate", "SHMC1014")]
    [InlineData("Zip", "NotACompression", "SHMC1015")]
    [InlineData("Zip", "GZip", "SHMC1016")]
    [InlineData("Tar", "Deflate", "SHMC1016")]
    public void Execute_Fails_OnInvalidFormatOrCompression(string archiveFormat, string compressionFormat, string expectedCode)
    {
        string sourceDir = Path.Combine(tempDir, "src");
        Directory.CreateDirectory(sourceDir);

        MockBuildEngine engine = new MockBuildEngine();
        ArchiveDirectory task = new ArchiveDirectory
        {
            BuildEngine = engine,
            SourceDirectory = new TaskItem(sourceDir),
            DestinationFile = new TaskItem(Path.Combine(tempDir, "out.bin")),
            ArchiveFormat = archiveFormat,
            CompressionFormat = compressionFormat,
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Code == expectedCode);
    }
}