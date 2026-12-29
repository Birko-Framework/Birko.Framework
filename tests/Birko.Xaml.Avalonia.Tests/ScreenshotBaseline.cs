using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>
/// TASK-095: the screenshot tests compare what they render against a committed baseline, so a rendering change fails
/// the suite instead of shipping green. Until then every test saved its frame and asserted only structure, so
/// 144/144 green said nothing about pixels — the gap that mattered for the Avalonia 12 bump (TASK-092), which changes
/// the rendering engine (SkiaSharp 2.88 → 3) and Fluent's own control themes underneath ours.
/// </summary>
/// <remarks>
/// <para><b>Where.</b> Baselines are <c>Baselines/&lt;name&gt;.png</c> beside this file. On a mismatch the frame is
/// written as <c>&lt;name&gt;.actual.png</c> and a diff as <c>&lt;name&gt;.diff.png</c> (differing pixels red over a
/// faded baseline) next to it; both are git-ignored. Every frame is also saved to <c>BIRKO_SHOTS</c> (default
/// <c>%TEMP%/birko-xaml-shots</c>), as the tests did before.</para>
/// <para><b>Re-baselining</b> is deliberate: <c>BIRKO_REBASELINE=1</c> writes the frames as the new baselines, and the
/// changed PNGs are reviewed in the commit like any other change. Nothing re-baselines by itself.</para>
/// <para><b>Windows only.</b> The baselines are Windows renders; Linux and macOS rasterize text with other fonts and
/// hinting, so off Windows the pixel comparison is skipped (the capture and the name checks still run) and
/// re-baselining is refused. CI runs on Linux, so this gate runs where the suite is run on Windows — which is where
/// TASK-092 is verified. The test app embeds no font: text and emoji are drawn with the machine's own fonts, so a
/// different Windows version (Segoe UI Emoji differs between Windows 10 and 11) can fail frames with no Birko change.
/// Then re-baseline on that machine and say so in the commit.</para>
/// <para><b>Complete by construction.</b> <see cref="Names"/> lists every baseline. A frame whose name is not listed
/// fails, a listed name with no baseline file fails, and <c>ScreenshotBaselineTests</c> fails when the folder holds a
/// file the list does not name — so a renamed or new screenshot cannot slip past without a baseline.</para>
/// </remarks>
public static class ScreenshotBaseline
{
    /// <summary>A pixel differs when any channel (RGBA) moves by more than this. Headless Skia renders a settled frame
    /// byte for byte on one machine (measured over repeated full runs), so this is not covering run-to-run noise; it
    /// absorbs antialiasing drift from SkiaSharp patches, which moves edge pixels by a few levels. It does not cover a
    /// different font (see the remarks). A token change moves a channel by far more (a primary blue to red is ~200).</summary>
    public const int ChannelTolerance = 24;

    /// <summary>A frame fails when more than this fraction of its pixels differ. 0.1% is ~190 pixels on a 560×340
    /// frame: less than one changed glyph or a 1-pixel border along one side of a small control, so a moved border, a
    /// recoloured control or re-laid-out text all fail, while scattered edge pixels do not.</summary>
    public const double MaxDifferingFraction = 0.001;

    /// <summary>Every baseline the suite captures. A new screenshot: run with <c>BIRKO_REBASELINE=1</c> (which writes
    /// it even before it is listed), then add its name here; remove a name together with its file.</summary>
    public static readonly IReadOnlySet<string> Names = new HashSet<string>(StringComparer.Ordinal)
    {
        "chart.png",
        "command-palette.png",
        "datetime-fields.png",
        "dialog-confirm-delete.png",
        "drawer.png",
        "expander-dark.png",
        "expander-light.png",
        "form-modal-page.png",
        "form-modal.png",
        "json-diff-dark.png",
        "json-diff-finstat.png",
        "json-diff-framed-dark.png",
        "json-diff-framed-light.png",
        "json-diff-light.png",
        "json-diff-neon.png",
        "json-diff-split-dark.png",
        "json-diff-split-light-xml.png",
        "json-diff-split-light.png",
        "kanban.png",
        "level-meter.png",
        "markdown-editor.png",
        "mobile-shell.png",
        "multiselect-tags-file.png",
        "object-tree.png",
        "rating-dark.png",
        "rating.png",
        "ribbon-collapsed.png",
        "ribbon-ctx-band-dark.png",
        "ribbon-ctx-band-finstat.png",
        "ribbon-ctx-band-light.png",
        "ribbon-ctx-band-neon.png",
        "ribbon-ctx-edge-dark.png",
        "ribbon-ctx-edge-finstat.png",
        "ribbon-ctx-edge-light.png",
        "ribbon-ctx-edge-neon.png",
        "ribbon-ctx-pill-dark.png",
        "ribbon-ctx-pill-finstat.png",
        "ribbon-ctx-pill-light.png",
        "ribbon-ctx-pill-neon.png",
        "ribbon-fields-above.png",
        "ribbon-fields-beside.png",
        "ribbon-fields-none.png",
        "ribbon-gallery-dropdown.png",
        "ribbon-gallery-framed.png",
        "ribbon-gallery-grid.png",
        "ribbon-gallery-open.png",
        "ribbon-keytips.png",
        "ribbon-launcher.png",
        "ribbon-layout-dark-1100.png",
        "ribbon-layout-dark-260.png",
        "ribbon-layout-dark-520.png",
        "ribbon-layout-initials.png",
        "ribbon-layout-light-1100.png",
        "ribbon-layout-light-260.png",
        "ribbon-layout-light-520.png",
        "ribbon-menus-large.png",
        "ribbon-menus-medium.png",
        "ribbon-qat.png",
        "ribbon-shell.png",
        "ribbon-toggles-dark.png",
        "ribbon-toggles-light.png",
        "ribbon.png",
        "shell.png",
        "slider-equalizer.png",
        "tag-input-dark.png",
        "tag-input-light.png",
        "task822-light.png",
        "text-box-dark.png",
        "text-box-light.png",
        "toast-action.png",
        "tree.png",
        "xml-viewer.png",
    };

    public static string Directory => Path.Combine(SourceDirectory(), "Baselines");

    public static bool Rebaselining => Environment.GetEnvironmentVariable("BIRKO_REBASELINE") == "1";

    /// <summary>Compares <paramref name="frame"/> with the baseline <paramref name="name"/> (a file name ending .png);
    /// throws with the differing-pixel count and the paths of the actual and diff images on a mismatch.</summary>
    public static void Check(Bitmap? frame, string name)
    {
        if (frame is null) throw new InvalidOperationException($"Screenshot '{name}': the window rendered no frame.");
        if (!Names.Contains(name) && !Rebaselining)
            throw new InvalidOperationException($"Screenshot '{name}' is not in ScreenshotBaseline.Names. Add it, then run with BIRKO_REBASELINE=1 to create its baseline.");

        byte[] png;
        using (var ms = new MemoryStream())
        {
            frame.Save(ms, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            png = ms.ToArray();
        }
        var shots = Environment.GetEnvironmentVariable("BIRKO_SHOTS") ?? Path.Combine(Path.GetTempPath(), "birko-xaml-shots");
        System.IO.Directory.CreateDirectory(shots);
        File.WriteAllBytes(Path.Combine(shots, name), png);

        var expectedPath = Path.Combine(Directory, name);
        var actualPath = Path.ChangeExtension(expectedPath, ".actual.png");
        var diffPath = Path.ChangeExtension(expectedPath, ".diff.png");
        foreach (var stale in new[] { actualPath, diffPath })
            if (File.Exists(stale)) File.Delete(stale);

        if (Rebaselining)
        {
            if (!OperatingSystem.IsWindows())
                throw new InvalidOperationException("BIRKO_REBASELINE=1 is refused off Windows: the baselines are Windows renders, and this " +
                    "platform's would replace them, pass here (the comparison is skipped off Windows) and fail on every Windows run.");
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllBytes(expectedPath, png);
            return;
        }
        if (!File.Exists(expectedPath))
            throw new InvalidOperationException($"Screenshot '{name}' has no baseline at {expectedPath}. Run with BIRKO_REBASELINE=1 to create it, review it and commit it.");
        if (!OperatingSystem.IsWindows()) return;

        var result = Compare(File.ReadAllBytes(expectedPath), png, diffPath);
        if (result is null) return;
        File.WriteAllBytes(actualPath, png);
        throw new InvalidOperationException(
            $"Screenshot '{name}' differs from its baseline: {result}. Expected {expectedPath}, actual {actualPath}, diff {diffPath}. " +
            "If the change is intended, run with BIRKO_REBASELINE=1 and commit the new baseline with a note saying why.");
    }

    /// <summary>Null when the two images match within tolerance; otherwise what differs, and a diff image written to
    /// <paramref name="diffPath"/>.</summary>
    public static string? Compare(byte[] expectedPng, byte[] actualPng, string? diffPath)
    {
        using var expected = Decode(expectedPng);
        using var actual = Decode(actualPng);
        if (expected.Width != actual.Width || expected.Height != actual.Height)
            return $"size {actual.Width}×{actual.Height}, baseline {expected.Width}×{expected.Height}";

        int differing = 0;
        using var diff = new SKBitmap(expected.Width, expected.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        for (int y = 0; y < expected.Height; y++)
        for (int x = 0; x < expected.Width; x++)
        {
            var e = expected.GetPixel(x, y);
            var a = actual.GetPixel(x, y);
            bool differs = Math.Abs(e.Red - a.Red) > ChannelTolerance || Math.Abs(e.Green - a.Green) > ChannelTolerance
                || Math.Abs(e.Blue - a.Blue) > ChannelTolerance || Math.Abs(e.Alpha - a.Alpha) > ChannelTolerance;
            if (differs) differing++;
            byte grey = (byte)(255 - (255 - (e.Red + e.Green + e.Blue) / 3) / 4);
            diff.SetPixel(x, y, differs ? new SKColor(255, 0, 0) : new SKColor(grey, grey, grey));
        }

        int total = expected.Width * expected.Height;
        if (differing <= total * MaxDifferingFraction) return null;
        if (diffPath is not null)
        {
            using var data = diff.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(diffPath, data.ToArray());
        }
        return $"{differing} of {total} pixels ({100.0 * differing / total:0.###}%) differ by more than {ChannelTolerance} on a channel; at most {MaxDifferingFraction:0.###%} may";
    }

    // GetPixel answers an unpremultiplied colour whatever the decoded colour type, so no conversion is needed.
    private static SKBitmap Decode(byte[] png) => SKBitmap.Decode(png) ?? throw new InvalidOperationException("Not a decodable PNG.");

    private static string SourceDirectory([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
