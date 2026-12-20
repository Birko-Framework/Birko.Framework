using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>TASK-095: the baseline folder and <see cref="ScreenshotBaseline.Names"/> agree, and the comparison fails
/// on a real change while passing an identical frame.</summary>
public class ScreenshotBaselineTests
{
    [Fact]
    public void The_baseline_folder_holds_exactly_the_listed_names()
    {
        var files = Directory.GetFiles(ScreenshotBaseline.Directory, "*.png")
            .Select(Path.GetFileName)
            .Where(n => !n!.EndsWith(".actual.png", StringComparison.Ordinal) && !n.EndsWith(".diff.png", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);
        files.Except(ScreenshotBaseline.Names).Should().BeEmpty("a baseline file nobody captures is stale, or its name is missing from ScreenshotBaseline.Names");
        ScreenshotBaseline.Names.Except(files!).Should().BeEmpty("a listed screenshot needs its baseline file (run with BIRKO_REBASELINE=1)");
    }

    [Fact]
    public void An_identical_frame_matches()
    {
        var png = File.ReadAllBytes(Path.Combine(ScreenshotBaseline.Directory, "chart.png"));
        ScreenshotBaseline.Compare(png, png, null).Should().BeNull();
    }

    // The perturbation proof (the AxamlParityTests way): one real baseline, changed the way a token change would
    // change it, must fail; scattered antialiasing-sized changes must not.
    [Fact]
    public void A_recoloured_region_fails_and_says_how_much_differs()
    {
        var png = File.ReadAllBytes(Path.Combine(ScreenshotBaseline.Directory, "chart.png"));
        var changed = Repaint(png, (bmp) =>
        {
            for (int y = 40; y < 60; y++)
            for (int x = 40; x < 140; x++)
                bmp.SetPixel(x, y, new SKColor(220, 38, 38));
        });
        var diff = Path.Combine(Path.GetTempPath(), $"birko-baseline-proof-{Guid.NewGuid():N}.diff.png");
        try
        {
            ScreenshotBaseline.Compare(png, changed, diff).Should().Contain("pixels").And.Contain("differ");
            File.Exists(diff).Should().BeTrue("a failure writes a diff image");
        }
        finally { if (File.Exists(diff)) File.Delete(diff); }
    }

    [Fact]
    public void A_changed_size_fails()
    {
        var png = File.ReadAllBytes(Path.Combine(ScreenshotBaseline.Directory, "chart.png"));
        using var src = SKBitmap.Decode(png);
        using var smaller = new SKBitmap(src.Width - 1, src.Height);
        using var data = smaller.Encode(SKEncodedImageFormat.Png, 100);
        ScreenshotBaseline.Compare(png, data.ToArray(), null).Should().StartWith("size");
    }

    [Fact]
    public void Edge_noise_within_tolerance_passes()
    {
        var png = File.ReadAllBytes(Path.Combine(ScreenshotBaseline.Directory, "chart.png"));
        // Every pixel moved by the tolerance on one channel, and a few pixels moved a lot: neither is a change.
        var changed = Repaint(png, (bmp) =>
        {
            for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++)
            {
                var c = bmp.GetPixel(x, y);
                bmp.SetPixel(x, y, c.WithRed((byte)Math.Max(0, c.Red - ScreenshotBaseline.ChannelTolerance)));
            }
            for (int i = 0; i < 20; i++) bmp.SetPixel(10 + i * 7, 15, new SKColor(0, 0, 0));
        });
        ScreenshotBaseline.Compare(png, changed, null).Should().BeNull();
    }

    private static byte[] Repaint(byte[] png, Action<SKBitmap> paint)
    {
        using var bmp = SKBitmap.Decode(png);
        paint(bmp);
        using var data = bmp.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
