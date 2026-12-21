// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Framework;
using SharpCompress.Writers;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.Compression;

/// <summary>
/// Creates an archive from the contents of a directory.
/// </summary>
/// <example>
///     <para>The following example creates a <c>.zip</c> archive from the output directory after building a project:</para>
///     <code language="xml">
///     <![CDATA[
///     <Project>
///       <Target Name="ArchiveOutputPath" AfterTargets="Build">
///         <ArchiveDirectory
///             SourceDirectory="$(OutputPath)"
///             DestinationFile="$(MSBuildProjectDirectory)\output.zip"
///             ArchiveFormat="Zip"
///             CompressionFormat="Deflate"
///             Overwrite="true" />
///       </Target>
///     </Project>
///     ]]>
///     </code>
/// </example>
/// <seealso cref="MSBuildTask"/>
public sealed class ArchiveDirectory : MSBuildTask
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ArchiveDirectory"/> class.
    /// </summary>
    public ArchiveDirectory()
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
    /// Gets or sets an <see cref="ITaskItem"/> containing the full path to the source directory to archive.
    /// </summary>
    [Required]
    public ITaskItem? SourceDirectory { get; set; }

    /// <summary>
    /// Gets or sets the archive format to create (<see cref="ArchiveType"/>). Defaults to <c>Zip</c>.
    /// </summary>
    public string ArchiveFormat { get; set; } = nameof(ArchiveType.Zip);

    /// <summary>
    /// Gets or sets the compression format to use (<see cref="CompressionType"/>). Defaults to <c>Deflate</c>.
    /// </summary>
    public string CompressionFormat { get; set; } = nameof(CompressionType.Deflate);

    /// <inheritdoc />
    public override bool Execute()
    {
        if (SourceDirectory is null || DestinationFile is null)
        {
            return false;
        }

        if (!Enum.TryParse(ArchiveFormat, ignoreCase: true, out ArchiveType archiveType) || !Enum.IsDefined(archiveType))
        {
            Log.LogErrorWithCodeFromResources("ArchiveDirectory.InvalidArchiveFormat", ArchiveFormat);
            return false;
        }

        if (!Enum.TryParse(CompressionFormat, ignoreCase: true, out CompressionType compressionType) || !Enum.IsDefined(compressionType))
        {
            Log.LogErrorWithCodeFromResources("ArchiveDirectory.InvalidCompressionFormat", CompressionFormat);
            return false;
        }

        if (!VerifyArchiveCompression(archiveType, compressionType))
        {
            return false;
        }

        DirectoryInfo sourceDirectory = new DirectoryInfo(SourceDirectory.ItemSpec);
        if (!sourceDirectory.Exists)
        {
            Log.LogErrorWithCodeFromResources("ArchiveDirectory.ErrorDirectoryDoesNotExist", sourceDirectory.FullName);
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
                    Log.LogErrorWithCodeFromResources("ArchiveDirectory.ErrorFileExists", destinationFile.FullName);
                    return false;
                }

                try
                {
                    File.Delete(destinationFile.FullName);
                }
                catch (Exception e)
                {
                    Log.LogErrorWithCodeFromResources("ArchiveDirectory.ErrorFailed", sourceDirectory.FullName, destinationFile.FullName, e.Message);
                    return false;
                }
            }

            try
            {
                destinationFile.Directory?.Create();
                Log.LogMessageFromResources(MessageImportance.High, "ArchiveDirectory.Comment", sourceDirectory.FullName, destinationFile.FullName);

                using FileStream archiveStream = destinationFile.Create();
                using IWriter writer = WriterFactory.OpenWriter(
                    archiveStream,
                    (SharpCompress.Common.ArchiveType)archiveType,
                    new WriterOptions((SharpCompress.Common.CompressionType)compressionType) { LeaveStreamOpen = true });
                writer.WriteAll(sourceDirectory.FullName, "*", SearchOption.AllDirectories);
            }
            catch (Exception e)
            {
                Log.LogErrorWithCodeFromResources("ArchiveDirectory.ErrorFailed", sourceDirectory.FullName, destinationFile.FullName, e.Message);
            }
        }
        finally
        {
            BuildEngine3?.Reacquire();
        }

        return !Log.HasLoggedErrors;
    }

    private bool VerifyArchiveCompression(ArchiveType archiveType, CompressionType compressionType)
    {
        bool valid = compressionType switch
        {
            CompressionType.None or CompressionType.BZip2 => true,
            CompressionType.GZip => archiveType == ArchiveType.Tar,
            CompressionType.Deflate or CompressionType.LZMA or CompressionType.PPMd => archiveType == ArchiveType.Zip,
            _ => false,
        };

        if (!valid)
        {
            Log.LogErrorWithCodeFromResources("ArchiveDirectory.InvalidArchiveCompression", archiveType, compressionType);
        }

        return valid;
    }
}