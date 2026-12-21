// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.IO.Compression;
using Microsoft.Build.Utilities;

namespace Shmuelie.MSBuild.Compression.Tests;

public sealed class ArchiveFileTests : IDisposable
{
    private readonly string tempDir;

    public ArchiveFileTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMSBuildFile_" + Guid.NewGuid().ToString("N"));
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
    public void Execute_CreatesNewGZipFile_WhenDestinationDoesNotExist()
    {
        string sourcePath = Path.Combine(tempDir, "sample.txt");
        File.WriteAllText(sourcePath, "Hello GZip World!");

        string destinationPath = Path.Combine(tempDir, "sub", "sample.txt.gz");
        MockBuildEngine engine = new MockBuildEngine();
        ArchiveFile task = new ArchiveFile
        {
            BuildEngine = engine,
            SourceFile = new TaskItem(sourcePath),
            DestinationFile = new TaskItem(destinationPath),
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.True(File.Exists(destinationPath));

        using FileStream fs = File.OpenRead(destinationPath);
        using GZipStream gz = new GZipStream(fs, CompressionMode.Decompress);
        using StreamReader reader = new StreamReader(gz);
        Assert.Equal("Hello GZip World!", reader.ReadToEnd());
    }

    [Fact]
    public void Execute_Fails_WhenDestinationExistsAndOverwriteIsFalse()
    {
        string sourcePath = Path.Combine(tempDir, "sample.txt");
        string destinationPath = Path.Combine(tempDir, "sample.txt.gz");
        File.WriteAllText(sourcePath, "payload");
        File.WriteAllText(destinationPath, "existing");

        MockBuildEngine engine = new MockBuildEngine();
        ArchiveFile task = new ArchiveFile
        {
            BuildEngine = engine,
            SourceFile = new TaskItem(sourcePath),
            DestinationFile = new TaskItem(destinationPath),
            Overwrite = false,
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Code == "SHMC1022");
    }

    [Fact]
    public void Execute_OverwritesExistingGZipFile_WhenOverwriteIsTrue()
    {
        string sourcePath = Path.Combine(tempDir, "sample.txt");
        string destinationPath = Path.Combine(tempDir, "sample.txt.gz");
        File.WriteAllText(sourcePath, "fresh payload");
        File.WriteAllText(destinationPath, "old data");

        MockBuildEngine engine = new MockBuildEngine();
        ArchiveFile task = new ArchiveFile
        {
            BuildEngine = engine,
            SourceFile = new TaskItem(sourcePath),
            DestinationFile = new TaskItem(destinationPath),
            Overwrite = true,
            CompressionLevel = "BestCompression",
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);

        using FileStream fs = File.OpenRead(destinationPath);
        using GZipStream gz = new GZipStream(fs, CompressionMode.Decompress);
        using StreamReader reader = new StreamReader(gz);
        Assert.Equal("fresh payload", reader.ReadToEnd());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("9")]
    [InlineData("BestSpeed")]
    public void Execute_AcceptsValidCompressionLevels(string level)
    {
        string sourcePath = Path.Combine(tempDir, "sample.txt");
        string destinationPath = Path.Combine(tempDir, $"sample-{level}.gz");
        File.WriteAllText(sourcePath, "level test");

        MockBuildEngine engine = new MockBuildEngine();
        ArchiveFile task = new ArchiveFile
        {
            BuildEngine = engine,
            SourceFile = new TaskItem(sourcePath),
            DestinationFile = new TaskItem(destinationPath),
            CompressionLevel = level,
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
    }

    [Fact]
    public void Execute_Fails_OnInvalidCompressionLevel()
    {
        string sourcePath = Path.Combine(tempDir, "sample.txt");
        File.WriteAllText(sourcePath, "test");

        MockBuildEngine engine = new MockBuildEngine();
        ArchiveFile task = new ArchiveFile
        {
            BuildEngine = engine,
            SourceFile = new TaskItem(sourcePath),
            DestinationFile = new TaskItem(Path.Combine(tempDir, "out.gz")),
            CompressionLevel = "UltraMega",
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Code == "SHMC1024");
    }

    [Fact]
    public void Execute_Fails_WhenSourceFileDoesNotExist()
    {
        MockBuildEngine engine = new MockBuildEngine();
        ArchiveFile task = new ArchiveFile
        {
            BuildEngine = engine,
            SourceFile = new TaskItem(Path.Combine(tempDir, "missing.txt")),
            DestinationFile = new TaskItem(Path.Combine(tempDir, "out.gz")),
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Code == "SHMC1021");
    }
}