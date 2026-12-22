using System;
using System.Linq;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Birko.Xaml.Avalonia.Controls;
using Birko.Xaml.Avalonia.Theming;
using FluentAssertions;
using Xunit;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>
/// TASK-672 (FEATURE-015 D18): <see cref="BLevelMeter"/>, the segmented level meter promoted from BardStudio, with
/// adjustable zones. The value mapping is asserted directly; what the zones do to the picture is asserted on pixels.
/// </summary>
public class BLevelMeterTests
{
    private static Color ColorOf(IBrush? b) => ((ISolidColorBrush)b!).Color;
    private static Color Token(string key, global::Avalonia.Styling.ThemeVariant? v = null) =>
        (Color)Application.Current!.FindResource(v ?? BirkoThemeVariants.Light, key)!;

    private static (Window w, BLevelMeter m) Show(BLevelMeter meter, double width = 60, double height = 200)
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light;
        meter.Width = width; meter.Height = height;
        var w = new Window { Content = new Border { Background = Brushes.White, Padding = new Thickness(10), Child = meter }, Width = width + 40, Height = height + 40 };
        w.Show();
        FocusRingTests.Settle();
        return (w, meter);
    }

    [Theory]
    [InlineData(0.62, 20, 12)]
    [InlineData(1.0, 20, 20)]
    [InlineData(0.0, 20, 0)]
    [InlineData(-0.5, 16, 0)]
    [InlineData(1.5, 16, 16)]
    [InlineData(0.5, 16, 8)]
    [InlineData(double.NaN, 16, 0)]
    public void The_level_lights_its_share_of_the_segments_clamped(double level, int segments, int lit) =>
        new BLevelMeter { Level = level, SegmentCount = segments }.LitSegments.Should().Be(lit);

    [Theory]
    [InlineData(0.0, 16, -1)]
    [InlineData(1.0, 16, 15)]
    [InlineData(0.5, 16, 7)]
    [InlineData(0.01, 16, 0)]
    [InlineData(2.0, 16, 15)]
    public void The_peak_marks_the_far_edge_of_its_segment(double peak, int segments, int expected) =>
        new BLevelMeter { PeakLevel = peak, SegmentCount = segments }.PeakSegment.Should().Be(expected);

    [Fact]
    public void A_segment_count_below_one_is_one() =>
        new BLevelMeter { SegmentCount = 0, Level = 1 }.LitSegments.Should().Be(1);

    [AvaloniaTheory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Without_zones_it_is_green_yellow_red_from_the_theme(string theme)
    {
        var (w, m) = Show(new BLevelMeter { SegmentCount = 20 });
        var v = theme == "Dark" ? BirkoThemeVariants.Dark : BirkoThemeVariants.Light;
        Application.Current!.RequestedThemeVariant = v;
        FocusRingTests.Settle();
        ColorOf(m.ZoneBrushFor(0)).Should().Be(Token("BColorSuccess", v));
        ColorOf(m.ZoneBrushFor(11)).Should().Be(Token("BColorSuccess", v), "below 0.6");
        ColorOf(m.ZoneBrushFor(12)).Should().Be(Token("BColorWarning", v), "0.6 reached");
        ColorOf(m.ZoneBrushFor(17)).Should().Be(Token("BColorDanger", v), "0.85 reached");
        ColorOf(m.ZoneBrushFor(19)).Should().Be(Token("BColorDanger", v));
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light;
        w.Close();
    }

    [Fact]
    public void Custom_zones_set_any_number_of_colours_at_any_position_in_any_order()
    {
        var m = new BLevelMeter { SegmentCount = 20 };
        // Reversed, "bad when low" (battery, free space), listed out of order on purpose.
        m.Zones.Add(new LevelZone { Start = 0.3, Brush = Brushes.Green });
        m.Zones.Add(new LevelZone { Start = 0, Brush = Brushes.Red });
        m.Zones.Add(new LevelZone { Start = 0.15, Brush = Brushes.Yellow });
        m.ZoneBrushFor(0).Should().BeSameAs(Brushes.Red);
        m.ZoneBrushFor(2).Should().BeSameAs(Brushes.Red);
        m.ZoneBrushFor(3).Should().BeSameAs(Brushes.Yellow, "0.15 reached");
        m.ZoneBrushFor(6).Should().BeSameAs(Brushes.Green, "0.3 reached");
        m.ZoneBrushFor(19).Should().BeSameAs(Brushes.Green);
    }

    [Fact]
    public void A_segment_below_every_zone_takes_the_lowest_one()
    {
        var m = new BLevelMeter { SegmentCount = 10 };
        m.Zones.Add(new LevelZone { Start = 0.5, Brush = Brushes.Orange });
        m.Zones.Add(new LevelZone { Start = 0.8, Brush = Brushes.Purple });
        m.ZoneBrushFor(0).Should().BeSameAs(Brushes.Orange, "a list starting above 0 still colours the bottom");
        m.ZoneBrushFor(8).Should().BeSameAs(Brushes.Purple);
    }

    /// <summary>Review finding: a reached zone with no brush (unset, or a resource not resolved yet) took the lowest zone's
    /// colour; its segments are left undrawn instead.</summary>
    [Fact]
    public void A_reached_zone_without_a_brush_leaves_its_segments_undrawn()
    {
        var m = new BLevelMeter { SegmentCount = 10 };
        m.Zones.Add(new LevelZone { Start = 0, Brush = Brushes.Green });
        m.Zones.Add(new LevelZone { Start = 0.5 });
        m.ZoneBrushFor(2).Should().BeSameAs(Brushes.Green);
        m.ZoneBrushFor(7).Should().BeNull("the reached zone has no brush, so not the lowest zone's");
    }

    /// <summary>Review finding: Clear() raised Reset with no OldItems, so the cleared zones stayed subscribed and a zone
    /// that outlived its meter kept the meter alive.</summary>
    [Fact]
    public void A_cleared_zone_no_longer_holds_its_meter()
    {
        var zone = new LevelZone { Start = 0, Brush = Brushes.Red };
        var weak = MeterUsing(zone);
        for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        weak.IsAlive.Should().BeFalse("the zone was cleared out of the meter, so it must not keep it alive");
        GC.KeepAlive(zone);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference MeterUsing(LevelZone zone)
    {
        var m = new BLevelMeter();
        m.Zones.Add(zone);
        m.Zones.Clear();
        return new WeakReference(m);
    }

    [AvaloniaFact]
    public void Changing_a_zone_redraws_the_meter()
    {
        var zone = new LevelZone { Start = 0, Brush = Brushes.Red };
        var meter = new BLevelMeter { Level = 1, SegmentCount = 8 };
        meter.Zones.Add(zone);
        var (w, m) = Show(meter);
        var rect = new Rect(m.TranslatePoint(default, w)!.Value, m.Bounds.Size);
        (int red, int blue) Count(SkiaSharp.SKBitmap f)
        {
            int r = 0, b = 0;
            for (int y = (int)rect.Top; y < (int)rect.Bottom; y++)
            for (int x = (int)rect.Left; x < (int)rect.Right; x++)
            {
                var p = f.GetPixel(x, y);
                if (p.Red > 200 && p.Blue < 60) r++;
                if (p.Blue > 200 && p.Red < 60) b++;
            }
            return (r, b);
        }
        var before = Count(FocusRingTests.Frame(w));
        before.red.Should().BeGreaterThan(1000, "precondition: the lit segments are red");
        before.blue.Should().Be(0);

        zone.Brush = Brushes.Blue;
        FocusRingTests.Settle();

        var after = Count(FocusRingTests.Frame(w));
        after.blue.Should().BeGreaterThan(1000, "a zone's brush change shows without anything else changing");
        after.red.Should().Be(0);
        w.Close();
    }

    [AvaloniaFact]
    public void Assistive_tech_reads_a_read_only_level()
    {
        var (w, m) = Show(new BLevelMeter { Level = 0.42 });
        var peer = ControlAutomationPeer.CreatePeerForElement(m);
        peer.GetAutomationControlType().Should().Be(AutomationControlType.ProgressBar);
        var range = (IRangeValueProvider)peer;
        range.IsReadOnly.Should().BeTrue();
        range.Value.Should().Be(42);
        range.Maximum.Should().Be(100);
        m.Level = 0.9;
        range.Value.Should().Be(90);
        w.Close();
    }

    [AvaloniaFact]
    public void Capture_level_meter_screenshot()
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light;
        var vertical = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        foreach (var (level, peak) in new[] { (0.35, 0.5), (0.7, 0.82), (0.95, 1.0) })
            vertical.Children.Add(new BLevelMeter { Level = level, PeakLevel = peak, Width = 18, Height = 150 });
        var quota = new BLevelMeter { Level = 0.91, PeakLevel = 0.91, Orientation = Orientation.Horizontal, SegmentCount = 20, Width = 240, Height = 14 };
        var battery = new BLevelMeter { Level = 0.12, Orientation = Orientation.Horizontal, SegmentCount = 20, Width = 240, Height = 14 };
        battery.Zones.Add(new LevelZone { Start = 0, Brush = (IBrush)Application.Current!.FindResource("BColorDangerBrush")! });
        battery.Zones.Add(new LevelZone { Start = 0.15, Brush = (IBrush)Application.Current!.FindResource("BColorWarningBrush")! });
        battery.Zones.Add(new LevelZone { Start = 0.3, Brush = (IBrush)Application.Current!.FindResource("BColorSuccessBrush")! });
        var panel = new StackPanel { Spacing = 12, Margin = new Thickness(16), Children = { vertical, quota, battery } };
        var window = new Window { Content = new Border { Background = Brushes.White, Child = panel }, Width = 300, Height = 260 };
        window.Show();
        FocusRingTests.Settle();
        ScreenshotBaseline.Check(window.CaptureRenderedFrame(), "level-meter.png");
        window.Close();
    }
}
