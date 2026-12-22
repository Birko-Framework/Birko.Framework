using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Birko.Xaml.Avalonia.Controls;
using Birko.Xaml.Avalonia.Theming;
using Birko.Xaml.Core.Charts;
using FluentAssertions;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Avalonia;
using Xunit;

namespace Birko.Xaml.Avalonia.Tests;

/// <summary>STORY-035: the chart (b-chart) over LiveCharts2.</summary>
public class ChartTests
{
    private static BChart Show(BChart chart)
    {
        var window = new Window { Content = chart, Width = 500, Height = 300 };
        window.Show();
        window.Measure(new Size(500, 300));
        window.Arrange(new Rect(0, 0, 500, 300));
        Dispatcher.UIThread.RunJobs();
        return chart;
    }

    /// <summary>The window's frame once LiveCharts has drawn and stopped changing. LiveCharts draws its first frame on
    /// its own schedule, ~0.1–0.25 s after layout (measured in full suite runs), so a frame taken at once was sometimes
    /// blank (TASK-095's gate caught it). Frames are taken until two in a row match and are not blank, for at most 5 s.</summary>
    private static global::Avalonia.Media.Imaging.WriteableBitmap? Drawn(Window window)
    {
        byte[]? last = null;
        var until = System.DateTime.UtcNow.AddSeconds(5);
        while (true)
        {
            Dispatcher.UIThread.RunJobs();
            var frame = global::Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(window);
            if (frame is null) return null;
            using var ms = new System.IO.MemoryStream();
            frame.Save(ms, global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            var png = ms.ToArray();
            bool blank;
            using (var bmp = SkiaSharp.SKBitmap.Decode(png))
            {
                var pixels = bmp.Pixels;
                blank = pixels.All(p => p == pixels[0]);
            }
            if (!blank && last is not null && png.AsSpan().SequenceEqual(last)) return frame;
            if (System.DateTime.UtcNow > until) return frame;
            last = blank ? null : png;
            System.Threading.Thread.Sleep(50);
        }
    }

    private static CartesianChart Inner(BChart chart) =>
        chart.GetVisualDescendants().OfType<CartesianChart>().Single();

    [AvaloniaFact]
    public void Configures_a_series_per_model_entry()
    {
        var chart = Show(new BChart
        {
            Series = new[]
            {
                new ChartSeries { Name = "Sales", Values = new double[] { 1, 3, 2, 5 } },
                new ChartSeries { Name = "Costs", Values = new double[] { 2, 2, 1, 3 } },
            },
            Labels = new[] { "Q1", "Q2", "Q3", "Q4" },
        });

        Inner(chart).Series!.Count().Should().Be(2);
        Inner(chart).Series!.First().Should().BeOfType<LineSeries<double>>();
    }

    [AvaloniaFact]
    public void Column_kind_uses_column_series()
    {
        var chart = Show(new BChart
        {
            Kind = ChartKind.Column,
            Series = new[] { new ChartSeries { Name = "A", Values = new double[] { 1, 2, 3 } } },
        });
        Inner(chart).Series!.First().Should().BeOfType<ColumnSeries<double>>();
    }

    [AvaloniaFact]
    public void Capture_chart_screenshot()
    {
        Application.Current!.RequestedThemeVariant = BirkoThemeVariants.Light;

        var chart = new BChart
        {
            Margin = new Thickness(16),
            Kind = ChartKind.Line,
            Labels = new[] { "Jan", "Feb", "Mar", "Apr", "May" },
            Series = new[]
            {
                new ChartSeries { Name = "Revenue", Values = new double[] { 12, 18, 15, 24, 30 } },
                new ChartSeries { Name = "Costs", Values = new double[] { 8, 10, 9, 12, 14 } },
            },
        };
        var page = new Border { Background = new global::Avalonia.Media.SolidColorBrush(global::Avalonia.Media.Color.Parse("#FFFFFF")), Child = chart };
        var window = new Window { Content = page, Width = 560, Height = 340 };
        // LiveCharts animates series in on its own clock, so a frame taken at once caught the lines part-way up, at a
        // height that depended on how busy the machine was (TASK-095's gate found it). The picture is of the data,
        // not of the animation: switch it off before the window shows, so no animation starts.
        var inner = (CartesianChart)chart.Content!;
        inner.AnimationsSpeed = System.TimeSpan.Zero;
        inner.EasingFunction = null;
        window.Show();
        window.Measure(new Size(560, 340));
        window.Arrange(new Rect(0, 0, 560, 340));
        Dispatcher.UIThread.RunJobs();

        ScreenshotBaseline.Check(Drawn(window), "chart.png");
        Inner(chart).Series!.Count().Should().Be(2);
    }
}
