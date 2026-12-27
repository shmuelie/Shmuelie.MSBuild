// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Globalization;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using StbImageSharp;
using StbImageWriteSharp;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// Cross-platform MSBuild task that generates standard MSIX scaled visual PNG assets
/// (<c>StoreLogo</c>, <c>Square44x44Logo</c>, <c>Square150x150Logo</c>, <c>Wide310x150Logo</c>,
/// <c>SplashScreen</c>, and taskbar <c>targetsize</c> / unplated variants) from a single
/// high-resolution source image using pure managed <c>StbImageSharp</c> and <c>StbImageWriteSharp</c>.
/// </summary>
public sealed class GenerateMsixVisualAssets : MSBuildTask
{
    private static readonly (string Suffix, int Width, int Height, bool Minimal)[] AssetSpecs =
    [
        // StoreLogo
        ("StoreLogo.scale-100.png", 50, 50, true),
        ("StoreLogo.scale-125.png", 63, 63, false),
        ("StoreLogo.scale-150.png", 75, 75, false),
        ("StoreLogo.scale-200.png", 100, 100, true),
        ("StoreLogo.scale-400.png", 200, 200, false),

        // Square44x44Logo scales
        ("Square44x44Logo.scale-100.png", 44, 44, true),
        ("Square44x44Logo.scale-125.png", 55, 55, false),
        ("Square44x44Logo.scale-150.png", 66, 66, false),
        ("Square44x44Logo.scale-200.png", 88, 88, true),
        ("Square44x44Logo.scale-400.png", 176, 176, false),

        // Square44x44Logo targetsize + unplated taskbar/Shell icons
        ("Square44x44Logo.targetsize-16.png", 16, 16, false),
        ("Square44x44Logo.targetsize-24.png", 24, 24, true),
        ("Square44x44Logo.targetsize-32.png", 32, 32, false),
        ("Square44x44Logo.targetsize-48.png", 48, 48, true),
        ("Square44x44Logo.targetsize-256.png", 256, 256, false),
        ("Square44x44Logo.targetsize-16_altform-unplated.png", 16, 16, false),
        ("Square44x44Logo.targetsize-24_altform-unplated.png", 24, 24, true),
        ("Square44x44Logo.targetsize-32_altform-unplated.png", 32, 32, false),
        ("Square44x44Logo.targetsize-48_altform-unplated.png", 48, 48, true),
        ("Square44x44Logo.targetsize-256_altform-unplated.png", 256, 256, false),

        // Square150x150Logo
        ("Square150x150Logo.scale-100.png", 150, 150, true),
        ("Square150x150Logo.scale-125.png", 188, 188, false),
        ("Square150x150Logo.scale-150.png", 225, 225, false),
        ("Square150x150Logo.scale-200.png", 300, 300, true),
        ("Square150x150Logo.scale-400.png", 600, 600, false),

        // Wide310x150Logo
        ("Wide310x150Logo.scale-100.png", 310, 150, false),
        ("Wide310x150Logo.scale-125.png", 388, 188, false),
        ("Wide310x150Logo.scale-150.png", 465, 225, false),
        ("Wide310x150Logo.scale-200.png", 620, 300, false),
        ("Wide310x150Logo.scale-400.png", 1240, 600, false),

        // SplashScreen
        ("SplashScreen.scale-100.png", 620, 300, false),
        ("SplashScreen.scale-200.png", 1240, 600, false),
    ];

    /// <summary>
    /// Gets or sets the source image file path (PNG, JPEG, BMP, GIF, or TGA).
    /// </summary>
    [Required]
    public string SourceImagePath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the destination directory where generated PNG assets are written.
    /// </summary>
    [Required]
    public string OutputDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets an optional filename prefix (for example <c>MyApp.</c>) prepended to each generated asset filename.
    /// </summary>
    public string? AssetPrefix { get; set; }

    /// <summary>
    /// Gets or sets the generation profile: <c>standard</c> (all standard MSIX scales and targetsize variants) or <c>minimal</c> (100%/200% core set).
    /// </summary>
    public string AssetProfile { get; set; } = "standard";

    /// <summary>
    /// Gets or sets optional padding percentage (0–40) around the fitted source image inside each canvas.
    /// </summary>
    public int PaddingPercent { get; set; }

    /// <summary>
    /// Gets or sets an optional hex background color (for example <c>#0078D4</c> or <c>transparent</c>).
    /// </summary>
    public string BackgroundColor { get; set; } = "transparent";

    /// <summary>
    /// Gets the generated PNG asset file paths.
    /// </summary>
    [Output]
    public ITaskItem[] GeneratedAssets { get; private set; } = [];

    /// <inheritdoc />
    public override bool Execute()
    {
        if (string.IsNullOrWhiteSpace(SourceImagePath) || !File.Exists(SourceImagePath))
        {
            Log.LogError("Visual asset source image not found: '{0}'.", SourceImagePath);
            return false;
        }

        if (PaddingPercent is < 0 or > 40)
        {
            Log.LogError("PaddingPercent must be between 0 and 40 (got {0}).", PaddingPercent);
            return false;
        }

        if (!TryParseBackground(BackgroundColor, out byte bgR, out byte bgG, out byte bgB, out byte bgA))
        {
            Log.LogError("Invalid BackgroundColor '{0}'. Use 'transparent' or a hex color such as '#0078D4'.", BackgroundColor);
            return false;
        }

        bool minimal = string.Equals(AssetProfile?.Trim(), "minimal", StringComparison.OrdinalIgnoreCase);
        string prefix = AssetPrefix?.Trim() ?? string.Empty;
        Directory.CreateDirectory(OutputDirectory);

        DateTime sourceWriteTime = File.GetLastWriteTimeUtc(SourceImagePath);
        List<ITaskItem> generated = [];

        ImageResult source;
        using (FileStream fs = File.OpenRead(SourceImagePath))
        {
            source = ImageResult.FromStream(fs, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        }

        ImageWriter writer = new ImageWriter();
        int writtenCount = 0;

        foreach ((string suffix, int width, int height, bool isMinimal) in AssetSpecs)
        {
            if (minimal && !isMinimal)
            {
                continue;
            }

            string outPath = Path.Combine(OutputDirectory, prefix + suffix);
            generated.Add(new TaskItem(outPath));

            if (File.Exists(outPath) && File.GetLastWriteTimeUtc(outPath) >= sourceWriteTime)
            {
                continue;
            }

            double scaleFactor = (100.0 - (PaddingPercent * 2.0)) / 100.0;
            int maxW = Math.Max(1, (int)Math.Round(width * scaleFactor));
            int maxH = Math.Max(1, (int)Math.Round(height * scaleFactor));

            double ratio = Math.Min((double)maxW / source.Width, (double)maxH / source.Height);
            int fitW = Math.Max(1, (int)Math.Round(source.Width * ratio));
            int fitH = Math.Max(1, (int)Math.Round(source.Height * ratio));

            byte[] resized = ResizeRgbaBilinear(source.Data, source.Width, source.Height, fitW, fitH);
            byte[] canvas = CreateCanvas(width, height, bgR, bgG, bgB, bgA);
            CompositeCentered(canvas, width, height, resized, fitW, fitH);

            using (FileStream outStream = File.Create(outPath))
            {
                writer.WritePng(canvas, width, height, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, outStream);
            }

            writtenCount++;
        }

        GeneratedAssets = generated.ToArray();
        Log.LogMessage(MessageImportance.High, "  Generated {0} MSIX visual asset(s) ({1} up-to-date) in {2}", writtenCount, generated.Count - writtenCount, OutputDirectory);
        return true;
    }

    private static byte[] CreateCanvas(int width, int height, byte r, byte g, byte b, byte a)
    {
        byte[] buffer = new byte[width * height * 4];
        if (r == 0 && g == 0 && b == 0 && a == 0)
        {
            return buffer;
        }

        for (int i = 0; i < buffer.Length; i += 4)
        {
            buffer[i] = r;
            buffer[i + 1] = g;
            buffer[i + 2] = b;
            buffer[i + 3] = a;
        }

        return buffer;
    }

    private static byte[] ResizeRgbaBilinear(byte[] src, int srcW, int srcH, int dstW, int dstH)
    {
        byte[] dst = new byte[dstW * dstH * 4];
        double scaleX = (double)srcW / dstW;
        double scaleY = (double)srcH / dstH;

        for (int y = 0; y < dstH; y++)
        {
            double sy = ((y + 0.5) * scaleY) - 0.5;
            int y0 = Clamp((int)Math.Floor(sy), 0, srcH - 1);
            int y1 = Clamp(y0 + 1, 0, srcH - 1);
            double fy = Math.Max(0.0, Math.Min(1.0, sy - y0));

            for (int x = 0; x < dstW; x++)
            {
                double sx = ((x + 0.5) * scaleX) - 0.5;
                int x0 = Clamp((int)Math.Floor(sx), 0, srcW - 1);
                int x1 = Clamp(x0 + 1, 0, srcW - 1);
                double fx = Math.Max(0.0, Math.Min(1.0, sx - x0));

                int i00 = ((y0 * srcW) + x0) * 4;
                int i10 = ((y0 * srcW) + x1) * 4;
                int i01 = ((y1 * srcW) + x0) * 4;
                int i11 = ((y1 * srcW) + x1) * 4;

                double w00 = (1.0 - fx) * (1.0 - fy);
                double w10 = fx * (1.0 - fy);
                double w01 = (1.0 - fx) * fy;
                double w11 = fx * fy;

                int dstIdx = ((y * dstW) + x) * 4;
                for (int c = 0; c < 4; c++)
                {
                    double v = (src[i00 + c] * w00) + (src[i10 + c] * w10) + (src[i01 + c] * w01) + (src[i11 + c] * w11);
                    dst[dstIdx + c] = (byte)Clamp((int)Math.Round(v), 0, 255);
                }
            }
        }

        return dst;
    }

    private static void CompositeCentered(byte[] canvas, int canvasW, int canvasH, byte[] fg, int fgW, int fgH)
    {
        int offsetX = (canvasW - fgW) / 2;
        int offsetY = (canvasH - fgH) / 2;

        for (int y = 0; y < fgH; y++)
        {
            int cy = offsetY + y;
            if (cy < 0 || cy >= canvasH)
            {
                continue;
            }

            for (int x = 0; x < fgW; x++)
            {
                int cx = offsetX + x;
                if (cx < 0 || cx >= canvasW)
                {
                    continue;
                }

                int fIdx = ((y * fgW) + x) * 4;
                int cIdx = ((cy * canvasW) + cx) * 4;

                double fa = fg[fIdx + 3] / 255.0;
                double ba = canvas[cIdx + 3] / 255.0;
                double outA = fa + (ba * (1.0 - fa));

                if (outA <= 0.0)
                {
                    canvas[cIdx] = 0;
                    canvas[cIdx + 1] = 0;
                    canvas[cIdx + 2] = 0;
                    canvas[cIdx + 3] = 0;
                    continue;
                }

                for (int c = 0; c < 3; c++)
                {
                    double blended = ((fg[fIdx + c] * fa) + (canvas[cIdx + c] * ba * (1.0 - fa))) / outA;
                    canvas[cIdx + c] = (byte)Clamp((int)Math.Round(blended), 0, 255);
                }

                canvas[cIdx + 3] = (byte)Clamp((int)Math.Round(outA * 255.0), 0, 255);
            }
        }
    }

    private static int Clamp(int value, int min, int max)
    {
        return value < min ? min : (value > max ? max : value);
    }

    private static bool TryParseBackground(string? colorSpec, out byte r, out byte g, out byte b, out byte a)
    {
        r = g = b = a = 0;
        if (string.IsNullOrWhiteSpace(colorSpec)
            || string.Equals(colorSpec!.Trim(), "transparent", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string hex = colorSpec.Trim();
        if (hex.StartsWith("#", StringComparison.Ordinal))
        {
            hex = hex.Substring(1);
        }

        if (hex.Length == 6
            && byte.TryParse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)
            && byte.TryParse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)
            && byte.TryParse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b))
        {
            a = 255;
            return true;
        }

        if (hex.Length == 8
            && byte.TryParse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)
            && byte.TryParse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)
            && byte.TryParse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b)
            && byte.TryParse(hex.Substring(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out a))
        {
            return true;
        }

        return false;
    }
}