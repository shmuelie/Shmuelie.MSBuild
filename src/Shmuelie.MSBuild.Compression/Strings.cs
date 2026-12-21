// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Resources;

namespace Shmuelie.MSBuild.Compression;

internal static class Strings
{
    internal static ResourceManager ResourceManager { get; } = new ResourceManager(
        "Shmuelie.MSBuild.Compression.Strings",
        typeof(Strings).Assembly);
}