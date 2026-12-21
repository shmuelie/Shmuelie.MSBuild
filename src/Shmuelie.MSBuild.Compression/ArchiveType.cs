// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

namespace Shmuelie.MSBuild.Compression;

/// <summary>
/// Type of archive to create with <see cref="ArchiveDirectory"/>.
/// </summary>
public enum ArchiveType
{
    /// <summary>
    /// Zip archive.
    /// </summary>
    Zip = 1,

    /// <summary>
    /// Tar archive.
    /// </summary>
    Tar = 2,
}