namespace Shmuelie.MSBuild.Compression.Tests;

public sealed class CompressionSmokeTests
{
    [Fact]
    public void Tasks_CanBeConstructed()
    {
        Assert.NotNull(new ArchiveDirectory());
        Assert.NotNull(new ArchiveFile());
        Assert.NotNull(new ExtractArchive());
    }
}
