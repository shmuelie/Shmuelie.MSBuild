// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Framework;
using SharpCompress.Common;
using SharpCompress.Readers;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.Compression;

/// <summary>
/// Represents an MSBuild task that extracts one or more archives to a destination folder.
/// </summary>
/// <example>
///     <para>The following example extracts an archive and overwrites any read-only files:</para>
///     <code language="xml">
///     <![CDATA[
///     <Project>
///       <Target Name="UnzipArchive" BeforeTargets="Build">
///         <ExtractArchive
///             SourceFiles="MyArchive.zip"
///             DestinationFolder="$(OutputPath)\unzipped"
///             OverwriteReadOnlyFiles="true" />
///       </Target>
///     </Project>
///     ]]>
///     </code>
/// </example>
/// <seealso cref="MSBuildTask"/>
/// <seealso cref="ICancelableTask"/>
public sealed class ExtractArchive : MSBuildTask, ICancelableTask, IDisposable
{
    // Largest multiple of 4096 below the large object heap threshold (85 KB).
    private const int DefaultCopyBufferSize = 81920;

    private readonly CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtractArchive"/> class.
    /// </summary>
    public ExtractArchive()
        : base(Strings.ResourceManager)
    {
    }

    /// <summary>
    /// Gets or sets an <see cref="ITaskItem"/> with the destination folder path to extract files into.
    /// </summary>
    [Required]
    public ITaskItem? DestinationFolder { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether read-only destination files should be overwritten.
    /// </summary>
    public bool OverwriteReadOnlyFiles { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether files should be skipped if the destination size and timestamp match.
    /// </summary>
    public bool SkipUnchangedFiles { get; set; } = true;

    /// <summary>
    /// Gets or sets the archive files to extract.
    /// </summary>
    [Required]
    public ITaskItem[]? SourceFiles { get; set; }

    /// <inheritdoc />
    public void Cancel()
    {
        if (!disposed)
        {
            cancellationTokenSource.Cancel();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!disposed)
        {
            disposed = true;
            cancellationTokenSource.Dispose();
        }
    }

    /// <inheritdoc />
    public override bool Execute()
    {
        if (DestinationFolder is null || SourceFiles is null)
        {
            return false;
        }

        DirectoryInfo destinationDirectory;
        try
        {
            destinationDirectory = Directory.CreateDirectory(DestinationFolder.ItemSpec);
        }
        catch (Exception e)
        {
            Log.LogErrorWithCodeFromResources("Extract.ErrorCouldNotCreateDestinationDirectory", DestinationFolder.ItemSpec, e.Message);
            return false;
        }

        BuildEngine3?.Yield();

        try
        {
            foreach (string sourceFile in SourceFiles.TakeWhile(_ => !cancellationTokenSource.IsCancellationRequested).Select(taskItem => taskItem.ItemSpec))
            {
                if (!File.Exists(sourceFile))
                {
                    Log.LogErrorWithCodeFromResources("Extract.ErrorFileDoesNotExist", sourceFile);
                    continue;
                }

                try
                {
                    using FileStream stream = new FileStream(sourceFile, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 0x1000, useAsync: false);
                    using IReader reader = ReaderFactory.OpenReader(stream);

                    try
                    {
                        Extract(reader, destinationDirectory);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception e)
                    {
                        Log.LogErrorFromException(e, showStackTrace: true);
                        return false;
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception e)
                {
                    Log.LogErrorWithCodeFromResources("Extract.ErrorCouldNotOpenFile", sourceFile, e.Message);
                }
            }
        }
        finally
        {
            BuildEngine3?.Reacquire();
        }

        return !cancellationTokenSource.IsCancellationRequested && !Log.HasLoggedErrors;
    }

    private void Extract(IReader reader, DirectoryInfo destinationDirectory)
    {
        StringComparison pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        string normalizedDestinationRoot = destinationDirectory.FullName.EndsWith(Path.DirectorySeparatorChar)
            ? destinationDirectory.FullName
            : destinationDirectory.FullName + Path.DirectorySeparatorChar;

        while (reader.MoveToNextEntry() && !cancellationTokenSource.IsCancellationRequested)
        {
            IEntry entry = reader.Entry;
            if (string.IsNullOrEmpty(entry.Key))
            {
                continue;
            }

            string normalizedKey = entry.Key.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            string fullDestinationPath = Path.GetFullPath(Path.Combine(destinationDirectory.FullName, normalizedKey));

            bool isInsideDestination = fullDestinationPath.StartsWith(normalizedDestinationRoot, pathComparison)
                || string.Equals(fullDestinationPath, destinationDirectory.FullName, pathComparison);

            if (!isInsideDestination)
            {
                Log.LogErrorWithCodeFromResources("Extract.ErrorExtractingResultsInFilesOutsideDestination", fullDestinationPath, destinationDirectory.FullName);
                continue;
            }

            if (entry.IsDirectory || Path.GetFileName(fullDestinationPath).Length == 0)
            {
                Directory.CreateDirectory(fullDestinationPath);
                continue;
            }

            FileInfo destinationPath = new FileInfo(fullDestinationPath);
            DateTime? entryLastModifiedUtc = NormalizeToUtc(entry.LastModifiedTime);

            if (ShouldSkipEntry(entry, entryLastModifiedUtc, destinationPath))
            {
                Log.LogMessageFromResources(MessageImportance.Low, "Extract.DidNotExtractBecauseOfFileMatch", entry.Key, destinationPath.FullName, nameof(SkipUnchangedFiles), "true");
                continue;
            }

            try
            {
                destinationPath.Directory?.Create();
            }
            catch (Exception e)
            {
                Log.LogErrorWithCodeFromResources("Extract.ErrorCouldNotCreateDestinationDirectory", destinationPath.DirectoryName, e.Message);
                continue;
            }

            if (OverwriteReadOnlyFiles && destinationPath.Exists && destinationPath.IsReadOnly)
            {
                try
                {
                    destinationPath.IsReadOnly = false;
                }
                catch (Exception e)
                {
                    Log.LogErrorWithCodeFromResources("Extract.ErrorCouldNotMakeFileWriteable", entry.Key, destinationPath.FullName, e.Message);
                    continue;
                }
            }

            try
            {
                Log.LogMessageFromResources(MessageImportance.Normal, "Extract.FileComment", entry.Key, destinationPath.FullName);

                using (Stream destination = File.Open(destinationPath.FullName, FileMode.Create, FileAccess.Write, FileShare.None))
                using (Stream entryStream = reader.OpenEntryStream())
                {
                    entryStream.CopyToAsync(destination, DefaultCopyBufferSize, cancellationTokenSource.Token)
                        .ConfigureAwait(continueOnCapturedContext: false)
                        .GetAwaiter()
                        .GetResult();
                }

                if (entryLastModifiedUtc.HasValue)
                {
                    destinationPath.LastWriteTimeUtc = entryLastModifiedUtc.Value;
                }
            }
            catch (IOException e)
            {
                Log.LogErrorWithCodeFromResources("Extract.ErrorCouldNotExtractFile", entry.Key, destinationPath.FullName, e.Message);
            }
        }
    }

    private static DateTime? NormalizeToUtc(DateTime? timestamp)
    {
        if (!timestamp.HasValue)
        {
            return null;
        }

        DateTime value = timestamp.Value;
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        };
    }

    private bool ShouldSkipEntry(IEntry entry, DateTime? entryLastModifiedUtc, FileInfo fileInfo)
    {
        return SkipUnchangedFiles
            && fileInfo.Exists
            && entryLastModifiedUtc.HasValue
            && entryLastModifiedUtc.Value == fileInfo.LastWriteTimeUtc
            && entry.Size == fileInfo.Length;
    }
}