// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Globalization;
using Microsoft.Build.Framework;
using SharpCompress.Writers.GZip;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.Compression;

/// <summary>
/// Creates a GZip archive from a single file.
/// </summary>
/// <seealso cref="MSBuildTask"/>
public sealed class ArchiveFile : MSBuildTask
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ArchiveFile"/> class.
    /// </summary>
    public ArchiveFile()
        : base(Strings.ResourceManager)
    {
    }

    /// <summary>
    /// Gets or sets an <see cref="ITaskItem"/> containing the full path to the destination file to create.
    /// </summary>
    [Required]
    public ITaskItem? DestinationFile { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the destination file should be overwritten if it already exists.
    /// </summary>
    public bool Overwrite { get; set; }

    /// <summary>
    /// Gets or sets an <see cref="ITaskItem"/> containing the full path to the source file to compress.
    /// </summary>
    [Required]
    public ITaskItem? SourceFile { get; set; }

    /// <summary>
    /// Gets or sets the compression level (named level such as <c>Default</c>, <c>BestSpeed</c>, <c>BestCompression</c>, <c>None</c>, or an integer from <c>0</c> to <c>9</c>).
    /// </summary>
    public string CompressionLevel { get; set; } = nameof(SharpCompress.Compressors.Deflate.CompressionLevel.Default);

    /// <inheritdoc />
    public override bool Execute()
    {
        if (DestinationFile is null || SourceFile is null)
        {
            return false;
        }

        if (!TryParseCompressionLevel(CompressionLevel, out int level))
        {
            Log.LogErrorWithCodeFromResources("ArchiveFile.InvalidCompressionLevel", CompressionLevel);
            return false;
        }

        FileInfo sourceFile = new FileInfo(SourceFile.ItemSpec);
        if (!sourceFile.Exists)
        {
            Log.LogErrorWithCodeFromResources("ArchiveFile.ErrorFileDoesNotExist", sourceFile.FullName);
            return false;
        }

        FileInfo destinationFile = new FileInfo(DestinationFile.ItemSpec);
        BuildEngine3?.Yield();

        try
        {
            if (destinationFile.Exists)
            {
                if (!Overwrite)
                {
                    Log.LogErrorWithCodeFromResources("ArchiveFile.ErrorFileExists", destinationFile.FullName);
                    return false;
                }

                try
                {
                    File.Delete(destinationFile.FullName);
                }
                catch (Exception e)
                {
                    Log.LogErrorWithCodeFromResources("ArchiveFile.ErrorFailed", sourceFile.FullName, destinationFile.FullName, e.Message);
                    return false;
                }
            }

            try
            {
                destinationFile.Directory?.Create();
                Log.LogMessageFromResources(MessageImportance.High, "ArchiveFile.Comment", sourceFile.FullName, destinationFile.FullName);

                using FileStream destinationStream = destinationFile.Create();
                using GZipWriter writer = new GZipWriter(
                    destinationStream,
                    new GZipWriterOptions
                    {
                        CompressionType = SharpCompress.Common.CompressionType.GZip,
                        LeaveStreamOpen = true,
                        CompressionLevel = level,
                    });
                using FileStream sourceStream = sourceFile.OpenRead();
                writer.Write(sourceFile.Name, sourceStream, sourceFile.LastWriteTimeUtc);
            }
            catch (Exception e)
            {
                Log.LogErrorWithCodeFromResources("ArchiveFile.ErrorFailed", sourceFile.FullName, destinationFile.FullName, e.Message);
            }
        }
        finally
        {
            BuildEngine3?.Reacquire();
        }

        return !Log.HasLoggedErrors;
    }

    private static bool TryParseCompressionLevel(string? value, out int level)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            level = (int)SharpCompress.Compressors.Deflate.CompressionLevel.Default;
            return true;
        }

        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numericLevel)
            && numericLevel >= 0
            && numericLevel <= 9)
        {
            level = numericLevel;
            return true;
        }

        if (Enum.TryParse(value, ignoreCase: true, out SharpCompress.Compressors.Deflate.CompressionLevel parsed)
            && Enum.IsDefined(parsed))
        {
            level = (int)parsed;
            return true;
        }

        level = 0;
        return false;
    }
}