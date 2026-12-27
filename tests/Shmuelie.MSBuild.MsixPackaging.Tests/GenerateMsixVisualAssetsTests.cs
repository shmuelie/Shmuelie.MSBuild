// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Shmuelie.MSBuild.MsixPackaging.Tasks;
using StbImageSharp;
using StbImageWriteSharp;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class GenerateMsixVisualAssetsTests : IDisposable
{
    private readonly string tempDir;

    public GenerateMsixVisualAssetsTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixAssets_" + Guid.NewGuid().ToString("N"));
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
    public void Execute_MinimalProfile_GeneratesExactScaledPngDimensionsAndSkipsUnchanged()
    {
        string sourcePath = Path.Combine(tempDir, "source.png");
        WriteSolidPng(sourcePath, 128, 128, 15, 76, 129, 255);

        string outDir = Path.Combine(tempDir, "Images");
        MockBuildEngine engine = new MockBuildEngine();
        GenerateMsixVisualAssets task = new GenerateMsixVisualAssets
        {
            BuildEngine = engine,
            SourceImagePath = sourcePath,
            OutputDirectory = outDir,
            AssetPrefix = "Demo.",
            AssetProfile = "minimal",
            PaddingPercent = 10,
            BackgroundColor = "#102030",
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.Equal(10, task.GeneratedAssets.Length);

        string storeLogo200 = Path.Combine(outDir, "Demo.StoreLogo.scale-200.png");
        string square44Unplated = Path.Combine(outDir, "Demo.Square44x44Logo.targetsize-48_altform-unplated.png");
        Assert.True(File.Exists(storeLogo200));
        Assert.True(File.Exists(square44Unplated));

        ImageResult storeImg = ReadPng(storeLogo200);
        Assert.Equal(100, storeImg.Width);
        Assert.Equal(100, storeImg.Height);
        Assert.Equal(0x10, storeImg.Data[0]);
        Assert.Equal(0x20, storeImg.Data[1]);
        Assert.Equal(0x30, storeImg.Data[2]);
        Assert.Equal(0xFF, storeImg.Data[3]);

        ImageResult unplatedImg = ReadPng(square44Unplated);
        Assert.Equal(48, unplatedImg.Width);
        Assert.Equal(48, unplatedImg.Height);

        // Second run with unchanged source should skip regenerating files
        DateTime firstWrite = File.GetLastWriteTimeUtc(storeLogo200);
        GenerateMsixVisualAssets rerun = new GenerateMsixVisualAssets
        {
            BuildEngine = new MockBuildEngine(),
            SourceImagePath = sourcePath,
            OutputDirectory = outDir,
            AssetPrefix = "Demo.",
            AssetProfile = "minimal",
        };
        Assert.True(rerun.Execute());
        Assert.Equal(firstWrite, File.GetLastWriteTimeUtc(storeLogo200));
    }

    [Fact]
    public void Execute_StandardProfile_GeneratesWideAndSplashScreenAssets()
    {
        string sourcePath = Path.Combine(tempDir, "logo.png");
        WriteSolidPng(sourcePath, 128, 128, 255, 0, 0, 255);

        string outDir = Path.Combine(tempDir, "StdImages");
        MockBuildEngine engine = new MockBuildEngine();
        GenerateMsixVisualAssets task = new GenerateMsixVisualAssets
        {
            BuildEngine = engine,
            SourceImagePath = sourcePath,
            OutputDirectory = outDir,
            AssetProfile = "standard",
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.Equal(32, task.GeneratedAssets.Length);

        ImageResult wide = ReadPng(Path.Combine(outDir, "Wide310x150Logo.scale-100.png"));
        Assert.Equal(310, wide.Width);
        Assert.Equal(150, wide.Height);

        ImageResult splash = ReadPng(Path.Combine(outDir, "SplashScreen.scale-200.png"));
        Assert.Equal(1240, splash.Width);
        Assert.Equal(600, splash.Height);
    }

    private static void WriteSolidPng(string path, int width, int height, byte r, byte g, byte b, byte a)
    {
        byte[] data = new byte[width * height * 4];
        for (int i = 0; i < data.Length; i += 4)
        {
            data[i] = r;
            data[i + 1] = g;
            data[i + 2] = b;
            data[i + 3] = a;
        }

        ImageWriter writer = new ImageWriter();
        using FileStream fs = File.Create(path);
        writer.WritePng(data, width, height, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, fs);
    }

    private static ImageResult ReadPng(string path)
    {
        using FileStream fs = File.OpenRead(path);
        return ImageResult.FromStream(fs, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
    }
}