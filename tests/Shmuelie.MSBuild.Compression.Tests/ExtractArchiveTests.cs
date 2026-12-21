// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.IO.Compression;
using Microsoft.Build.Utilities;

namespace Shmuelie.MSBuild.Compression.Tests;

public sealed class ExtractArchiveTests : IDisposable
{
    private readonly string tempDir;

    public ExtractArchiveTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMSBuildExtract_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(tempDir))
        {
            foreach (string file in Directory.GetFiles(tempDir, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Execute_RejectsZipSlipTraversal_IncludingSiblingPrefix()
    {
        string zipPath = Path.Combine(tempDir, "malicious.zip");
        using (ZipArchive zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            ZipArchiveEntry traversal = zip.CreateEntry("../dest2/evil.txt");
            using StreamWriter writer = new StreamWriter(traversal.Open());
            writer.Write("evil");
        }

        string destDir = Path.Combine(tempDir, "dest");
        MockBuildEngine engine = new MockBuildEngine();
        using ExtractArchive task = new ExtractArchive
        {
            BuildEngine = engine,
            SourceFiles = [new TaskItem(zipPath)],
            DestinationFolder = new TaskItem(destDir),
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Code == "SHMC1004");
        Assert.False(File.Exists(Path.Combine(tempDir, "dest2", "evil.txt")));
    }

    [Fact]
    public void Execute_SkipsUnchangedFiles_WhenSkipUnchangedFilesIsTrue()
    {
        string zipPath = Path.Combine(tempDir, "sample.zip");
        using (ZipArchive zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            ZipArchiveEntry entry = zip.CreateEntry("file.txt");
            entry.LastWriteTime = new DateTimeOffset(2026, 1, 2, 3, 4, 6, TimeSpan.Zero);
            using StreamWriter writer = new StreamWriter(entry.Open());
            writer.Write("content");
        }

        string destDir = Path.Combine(tempDir, "out");
        MockBuildEngine firstEngine = new MockBuildEngine();
        using (ExtractArchive firstTask = new ExtractArchive
        {
            BuildEngine = firstEngine,
            SourceFiles = [new TaskItem(zipPath)],
            DestinationFolder = new TaskItem(destDir),
            SkipUnchangedFiles = true,
        })
        {
            Assert.True(firstTask.Execute());
        }

        MockBuildEngine secondEngine = new MockBuildEngine();
        using (ExtractArchive secondTask = new ExtractArchive
        {
            BuildEngine = secondEngine,
            SourceFiles = [new TaskItem(zipPath)],
            DestinationFolder = new TaskItem(destDir),
            SkipUnchangedFiles = true,
        })
        {
            Assert.True(secondTask.Execute());
            Assert.Contains(secondEngine.Messages, m => m.Message is not null && m.Message.Contains("Did not extract", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Execute_OverwritesReadOnlyFiles_WhenEnabled()
    {
        string zipPath = Path.Combine(tempDir, "sample.zip");
        using (ZipArchive zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            ZipArchiveEntry entry = zip.CreateEntry("readonly.txt");
            using StreamWriter writer = new StreamWriter(entry.Open());
            writer.Write("new text");
        }

        string destDir = Path.Combine(tempDir, "out");
        Directory.CreateDirectory(destDir);
        string destFile = Path.Combine(destDir, "readonly.txt");
        File.WriteAllText(destFile, "old");
        File.SetAttributes(destFile, FileAttributes.ReadOnly);

        MockBuildEngine engine = new MockBuildEngine();
        using ExtractArchive task = new ExtractArchive
        {
            BuildEngine = engine,
            SourceFiles = [new TaskItem(zipPath)],
            DestinationFolder = new TaskItem(destDir),
            OverwriteReadOnlyFiles = true,
            SkipUnchangedFiles = false,
        };

        Assert.True(task.Execute());
        Assert.Equal("new text", File.ReadAllText(destFile));
    }

    [Fact]
    public void Execute_LogsError_WhenSourceFileDoesNotExist()
    {
        MockBuildEngine engine = new MockBuildEngine();
        using ExtractArchive task = new ExtractArchive
        {
            BuildEngine = engine,
            SourceFiles = [new TaskItem(Path.Combine(tempDir, "missing.zip"))],
            DestinationFolder = new TaskItem(Path.Combine(tempDir, "out")),
        };

        Assert.False(task.Execute());
        Assert.Contains(engine.Errors, e => e.Code == "SHMC1002");
    }

    [Fact]
    public void Execute_ReturnsFalse_WhenCancelledBeforeExecution()
    {
        string zipPath = Path.Combine(tempDir, "sample.zip");
        using (ZipArchive zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            ZipArchiveEntry entry = zip.CreateEntry("a.txt");
            using StreamWriter writer = new StreamWriter(entry.Open());
            writer.Write("a");
        }

        MockBuildEngine engine = new MockBuildEngine();
        using ExtractArchive task = new ExtractArchive
        {
            BuildEngine = engine,
            SourceFiles = [new TaskItem(zipPath)],
            DestinationFolder = new TaskItem(Path.Combine(tempDir, "out")),
        };

        task.Cancel();

        Assert.False(task.Execute());
    }
}